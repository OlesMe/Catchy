using System.Text.Json;
using PuppeteerSharp;

namespace Catchy.Sdk
{
    /// <summary>What a locator check read last: whether the expectation held, the value it had, and why there was none.</summary>
    public readonly record struct LocatorReading(bool Matches, JsonElement Received, bool Missing, string? Error);

    /// <summary>
    /// Locator checks run Playwright's own <c>expect</c> of its injected script (<see cref="PlaywrightInjected"/>). The browser
    /// resolves the selector again on every animation frame (<c>WaitForFunctionAsync</c>) until the expectation holds or the
    /// timeout passes. When no element matches, the rules are Playwright's: hidden and detached hold, a negated visible or
    /// attached does not, anything else waits for an element. Several elements for a single-element expectation end the
    /// check at once as Playwright's strict mode violation.
    /// </summary>
    public static class PuppeteerLocatorChecks
    {
        // (selector, options, probe): on a wait, truthy once the expectation gives the wanted answer; on a probe, the answer.
        private const string Expect = $$"""
            async (selector, options, probe) => {
              const injected = {{PlaywrightInjected.Instance}};
              const expression = options.expression;
              const isArray = expression === 'to.have.count' || expression.endsWith('.array');
              const parsed = injected.parseSelector(selector);
              let elements;
              if (isArray) {
                elements = injected.querySelectorAll(parsed, document);
              } else {
                const element = injected.querySelector(parsed, document, true);
                elements = element ? [element] : [];
              }
              let answer;
              if (!isArray && !elements.length) {
                if (!options.isNot && (expression === 'to.be.hidden' || expression === 'to.be.detached'))
                  answer = { matches: true, missing: true };
                else if (options.isNot && (expression === 'to.be.visible' || expression === 'to.be.attached'))
                  answer = { matches: false, missing: true };
                else
                  answer = { matches: options.isNot, missing: true };
              } else {
                const result = await injected.expect(elements[0], options, elements, true);
                answer = { matches: result.matches, received: result.received?.value, missing: false };
              }
              if (probe) return answer;
              return answer.matches !== options.isNot ? answer : false;
            }
            """;

        /// <summary>
        /// A check of <paramref name="expression"/> (<c>"to.be.visible"</c>, <c>"to.have.text"</c>, ...) with Playwright's
        /// expect options (<c>expectedText</c>, <c>expectedNumber</c>, <c>expectedValue</c>, <c>expressionArg</c>). On timeout
        /// the expectation runs once more for <paramref name="describe"/>.
        /// </summary>
        public static CheckOperation OnLocator(Func<PuppeteerLocator> locator, string expression, bool isNot,
            Func<IDictionary<string, object?>>? options, Func<LocatorReading, string> describe, AssertionPipeline pipeline, bool isSkipped)
        {
            LocatorReading last = default;
            var timeout = TimeSpan.Zero;
            return CheckOperation.Async(
                async () =>
                {
                    var target = locator();
                    timeout = PuppeteerChecks.GetTimeout(pipeline);
                    var spec = options?.Invoke() ?? new Dictionary<string, object?>();
                    spec["expression"] = expression;
                    spec["isNot"] = isNot;
                    await PlaywrightInjected.EnsureAsync(target.Page).ConfigureAwait(false);
                    try
                    {
                        await target.Page.MainFrame.WaitForFunctionAsync(Expect,
                            new WaitForFunctionOptions { Polling = WaitForFunctionPollingOption.Raf, Timeout = (int)timeout.TotalMilliseconds },
                            target.Selector, spec, false).ConfigureAwait(false);
                        return true;
                    }
                    catch (WaitTaskTimeoutException)
                    {
                        last = await ProbeAsync(target, spec).ConfigureAwait(false);
                        return false;
                    }
                    catch (PuppeteerException e) when (e is not TargetClosedException)
                    {
                        last = new LocatorReading(isNot, default, false, FirstLine(e.Message));
                        timeout = TimeSpan.Zero;
                        return false;
                    }
                },
                () => describe(last) + Polling.Within(timeout) + (last.Error is null ? "" : $": {last.Error}"),
                isSkipped);
        }

        /// <summary>A received value as text for a message: null for none, a string as it is, anything else as JSON.</summary>
        public static string? TextOf(JsonElement value) => value.ValueKind switch
        {
            JsonValueKind.Undefined or JsonValueKind.Null => null,
            JsonValueKind.String => value.GetString(),
            _ => value.GetRawText(),
        };

        private static async Task<LocatorReading> ProbeAsync(PuppeteerLocator target, IDictionary<string, object?> spec)
        {
            try
            {
                var answer = await target.Page.MainFrame.EvaluateFunctionAsync<JsonElement>(Expect, target.Selector, spec, true).ConfigureAwait(false);
                return new LocatorReading(
                    answer.GetProperty("matches").GetBoolean(),
                    answer.TryGetProperty("received", out var received) ? received.Clone() : default,
                    answer.TryGetProperty("missing", out var missing) && missing.GetBoolean(),
                    null);
            }
            catch (PuppeteerException e) when (e is not TargetClosedException)
            {
                return new LocatorReading(false, default, false, FirstLine(e.Message));
            }
        }

        private static string FirstLine(string message)
        {
            var end = message.IndexOfAny(['\r', '\n']);
            return end < 0 ? message : message.Substring(0, end);
        }
    }
}

# Catchy.Playwright

[![NuGet](https://img.shields.io/nuget/v/Catchy.Playwright.svg)](https://www.nuget.org/packages/Catchy.Playwright)
[![License: MIT](https://img.shields.io/badge/License-MIT-green.svg)](https://github.com/olesme/catchy/blob/main/LICENSE)

[Microsoft.Playwright](https://playwright.dev/dotnet/) integration for Catchy — fluent browser and page assertions with async hooks for screenshots and traces on failure.

```sh
dotnet add package Catchy
dotnet add package Catchy.Playwright
```

## Usage

```csharp
using System.Text.RegularExpressions;
using Catchy;
using Catchy.XUnit;
using Microsoft.Playwright;
using Xunit;
using static Catchy.AmbientAlias;  // Check: the ambient Assert, named so it doesn't clash with xUnit's Assert

public class LoginTests : AmbientTestBase
{
    [Fact]
    public async Task Login_page_loads()
    {
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync();
        var page = await browser.NewPageAsync();
        await page.GotoAsync("https://example.com/login");

        await Check.That(page).HasTitle("Login");
        await Check.Soft.That(page).HasUrl(new Regex("/login$"));
        await Check.Soft.That(page.Locator("h1")).HasText("Sign in");
    }
}
```

`HasTitle` and `HasUrl` take the whole value or a `Regex`; a relative URL is resolved against the context's `BaseURL`.

## Waiting

Checks wait the way Playwright's `Expect` does: the browser evaluates the condition, resolving the locator again on
every attempt, until it holds or the timeout passes (`WithTimeout`, else `Assertions.SetDefaultExpectTimeout`, 5
seconds). Text that is compared as it is (`InnerText`, `TextContent`, an input value) is read by a script in the browser
and compared there.

Element conditions `Expect` has no expression for (count comparisons, inner HTML, bounding box, width and height,
scrolled to bottom, computed style, opacity, the selected option, `Eval*`) run in Catchy's own script, given the elements
the locator resolves (`Locator.EvaluateAllAsync`). While one element is attached the browser waits for it on every
animation frame, one round trip for the whole wait, and the script returns the value it read for the message. When the
element is replaced, or there is none yet, the locator is resolved again after a pause (0, 20, 50, 100, 100, 500 ms, as
Playwright's). Several elements fail as Playwright's strict mode does. The page's Content-Security-Policy does not apply:
an `Eval*` expression becomes part of the script's text, it is not passed to `eval`. Text comparisons that ignore case
compare upper-cased text in the browser, whatever culture the comparison names.

Cookies, frames, pages of a context, storage, meta tags and JSON paths are read from the test side and polled with the
same pauses.

`Catchy.Sdk.PwExpect` gives your own assertions the same waiting, with the value the browser had instead of an
exception. It evaluates the expression through Playwright's public `Assertions.Expect`, and reads the value the browser
had with a script of its own, so no Playwright version needs anything from this package beyond the public API.

In a Playwright trace, the calls a check makes are listed in a group titled with the assertion chain, at the line that
wrote it (`Tracing.GroupAsync`). A context that is not tracing ignores the group.

## Assertion output in the Playwright trace

`Catchy.Tracing.TracingExtensions` adds `TraceSuccess`, `TraceError`, `TraceInfo`, and `TraceWarning`
to `IBrowserContext`. Wire them to `OnAssertion` so every assertion result appears as a labelled group
in the Playwright Trace Viewer:

```csharp
using Catchy;
using Catchy.Configuration;
using Catchy.Tracing;
using static Catchy.AmbientAlias; // Check: the ambient Assert, without clashing with the test runner's Assert

// In your [Before(Test)] / SetUp — after IBrowserContext is created:
await context.Tracing.StartAsync(new() { Screenshots = true, Snapshots = true });

var ctx = context; // capture in closure; each test has its own IBrowserContext
Check.Settings().OnAssertion.Add(async info =>
{
    var label = info.Chain;
    await (info.Status switch
    {
        AssertionStatus.Passed  => ctx.TraceSuccess(label),
        AssertionStatus.Failed  => ctx.TraceError($"{label}: {info.Exception?.Message}"),
        AssertionStatus.Skipped => ctx.TraceInfo($"{label} (skipped)"),
        _                       => Task.CompletedTask
    });
});

// In your [After(Test)] / TearDown:
await context.Tracing.StopAsync(new() { Path = "trace.zip" });
```

`OnAssertion` fires when the check finishes, soft failures included (before any flush), so it sees the browser state
at the moment of the failure. A chain with `.Within(...)` or `.WithRetry(...)` reports once, from its last attempt.

> **Why not a global hook?** A global `[BeforeEvery(Test)]` has no access to the `IBrowserContext`
> living in the test class instance — parallel tests would race on a shared reference.
> Capture `context` via closure inside the test's own `[Before(Test)]` method.

If you prefer an explicit asserter instead of the ambient one:

```csharp
var assert = Asserter.NewStateful(cfg =>
    cfg.OnAssertion.Add(async info =>
    {
        var label = info.Chain;
        await (info.Status switch
        {
            AssertionStatus.Passed  => ctx.TraceSuccess(label),
            AssertionStatus.Failed  => ctx.TraceError($"{label}: {info.Exception?.Message}"),
            AssertionStatus.Skipped => ctx.TraceInfo($"{label} (skipped)"),
            _                       => Task.CompletedTask
        });
    }));

await assert.That(page.Locator("h1")).HasText("Dashboard");
```

## Screenshot and trace on failure

`PwHooks` has two ready hooks for `OnAssertion`:

```csharp
var assert = Asserter.NewStateful(s => s.OnAssertion =
[
    PwHooks.ScreenshotOnFailure(page, "screenshots"),   // screenshots/<test method>-<time>.png
    PwHooks.FailureInTrace(context),                     // "❌ <chain>" in the trace, at the test's line
]);
```

`ScreenshotOnFailure` saves one screenshot per failed chain, hard or soft. `FailureInTrace` adds a group to the trace
of `context`, titled with the chain and holding the failure, at the line of the test that wrote the chain. Playwright
cannot attach a file to a trace: the page at that moment is in the trace when tracing records it
(`Tracing.StartAsync(new() { Screenshots = true, Snapshots = true })`).

> **Pre-1.0 — API will change.**
> [Full docs](https://github.com/olesme/catchy) · [Usage guide](https://github.com/olesme/catchy/blob/main/docs/USAGE_GUIDE.md)

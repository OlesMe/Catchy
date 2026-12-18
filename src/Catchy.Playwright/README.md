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
seconds). Conditions `Expect` has no expression for (count comparisons, element size, `Eval*`, regex matches against
`innerText` or an input value, cookies, storage) are polled from the test side.

`Catchy.Sdk.PwExpect` gives your own assertions the same waiting, with the value the browser had instead of an
exception. It uses Playwright's internal API, reached through `UnsafeAccessor`, which can name types the compiler does
not see only on .NET 10: the package targets `net10.0`. A Playwright version that changed the internal API fails with a
message naming the missing member.

In a Playwright trace, the calls a check makes are listed under the assertion chain, at the line that wrote it. This
uses Playwright's internal API zone (`ChannelOwner._connection`, `Connection.ApiZone`), which `UnsafeAccessor` cannot
reach: a field of an internal type and an `AsyncLocal` of a list of internal types. It is bound by reflection, once; a
Playwright version without the zone fails with a message naming the missing member.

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

`OnAssertion` fires per-assertion at accumulation time (before any soft-failure flush), so a
screenshot hook on `OnSoftFailure` captures the browser state at exactly the right moment.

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

## Observability on failure

Wire `OnSoftFailure` to capture a screenshot automatically when a soft assertion fails:

```csharp
var assert = Asserter.NewStateful(cfg =>
{
    cfg.OnSoftFailure = [async info => await page.ScreenshotAsync(
        new() { Path = $"failure-{info.Links[0]}.png" })];
});

await assert.Soft.That(page).HasTitle("Dashboard");
```

> **Pre-1.0 — API will change.**
> [Full docs](https://github.com/olesme/catchy) · [Usage guide](https://github.com/olesme/catchy/blob/main/docs/USAGE_GUIDE.md)

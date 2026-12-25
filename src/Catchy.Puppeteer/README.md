# Catchy.Puppeteer

[![NuGet](https://img.shields.io/nuget/v/Catchy.Puppeteer.svg)](https://www.nuget.org/packages/Catchy.Puppeteer)
[![License: MIT](https://img.shields.io/badge/License-MIT-green.svg)](https://github.com/olesme/catchy/blob/main/LICENSE)

Catchy assertions for [PuppeteerSharp](https://www.puppeteersharp.com/): the page (title, URL, elements) and element
handles (visibility, state, text, value, attributes).

```sh
dotnet add package Catchy
dotnet add package Catchy.Puppeteer
```

## Usage

```csharp
using Catchy;
using static Catchy.Stateless;

await Assert.That(page).HasTitle("Dashboard").And().HasUrl("https://app.example/dashboard");
await Assert.That(page).Element("#submit").IsVisible().And().IsEnabled().And().HasText("Pay");
await Assert.That(page).Element("::-p-text(Saved)").IsVisible();
await Assert.That(element).HasAttribute("aria-disabled", "false").And().HasClass("ready");
await Assert.ThatEachOf(await page.QuerySelectorAllAsync(".item")).IsVisible();
```

Checks wait inside the browser: the condition is evaluated on every animation frame (Puppeteer's `WaitForFunctionAsync`)
until it holds or the timeout passes, the asserter's `DefaultPollingTimeout` (5 seconds) unless the chain sets one:

```csharp
await Assert.That(page).WithTimeout(TimeSpan.FromSeconds(10)).Element("#toast").HasText("Saved");
```

- `Element(selector)` waits for the element (Puppeteer selectors, including `::-p-text(...)` and `::-p-aria(...)`) and
  fails the chain when none appears within the timeout.
- When a check times out, the message shows the value the browser had, read once more.
- Text comparisons run in the browser: they ignore case when the asserter's `DefaultStringComparison` does
  (`OrdinalIgnoreCase` and the culture variants), and compare exactly otherwise.
- `Url()`, `Title()`, `Elements(selector)`, `Text()` and `Attribute(name)` read the value once, when the checks run.

| On | Waiting checks | Read once |
| --- | --- | --- |
| `IPage` | `HasTitle`, `HasUrl`, `Element(selector)` | `Url()`, `Title()`, `Elements(selector)` |
| `IElementHandle` | `IsVisible`, `IsHidden`, `IsEnabled`, `IsDisabled`, `IsChecked`, `IsNotChecked`, `HasText`, `ContainsText`, `HasValue`, `HasAttribute`, `HasClass`, `HasTagName` | `Text()`, `Attribute(name)` |

## Playwright locators

`Locator(selector)` takes a Playwright selector (`role=button[name="Save"]`, `text=Saved`, CSS, `>>` chaining,
`nth=`) and checks it with Playwright's own `expect`: its rules for visible, enabled and checked, its text normalization
(white space collapsed, `textContent`) and its strict mode (several elements fail a single-element check at once). The
browser resolves the selector again on every animation frame, so an element that a re-render replaces is found:

```csharp
await Assert.That(page).Locator("role=button[name=\"Pay\"]").IsEnabled().And().HasText("Pay");
await Assert.That(page).Locator("li").HasCount(3);
```

| On | Waiting checks |
| --- | --- |
| `PuppeteerLocator` | `IsVisible`, `IsHidden`, `IsEnabled`, `IsDisabled`, `IsChecked`, `IsNotChecked`, `HasText`, `ContainsText`, `HasValue`, `HasAttribute`, `HasClass`, `HasCount` |

When no element matches, `IsHidden` holds and the other checks wait for one; the failure says that no element matched.

This runs Playwright's injected script (Apache 2.0; `LICENSE` and `NOTICE` under `licenses/playwright` in the
package), taken unchanged from the `playwright-core` package whose version `PlaywrightInjected.Version` gives. It is
installed once per page, into the current document and every document after it, before the page's scripts and whatever
its Content-Security-Policy says. It lives in the page's main world, under a symbol key on `globalThis`: Puppeteer's API
has no isolated world for such a script. Selectors that enter frames are not supported.

## Screenshot on failure

`PuppeteerHooks.ScreenshotOnFailure` is a hook for the asserter's `OnAssertion` and `OnSoftFailure`:

```csharp
var assert = Asserter.NewStateful(s =>
{
    s.OnAssertion = [PuppeteerHooks.ScreenshotOnFailure(page, "screenshots")];
    s.OnSoftFailure = [PuppeteerHooks.ScreenshotOnFailure(page, "screenshots")];
});
```

> **Pre-1.0 — API will change.**
> [Full docs](https://github.com/olesme/catchy) · [Integration tutorial](https://github.com/olesme/catchy/blob/main/docs/maintainers/integration-extension-tutorial.md)

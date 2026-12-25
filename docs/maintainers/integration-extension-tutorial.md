# Integration Package Tutorial (End-to-End)

This tutorial describes how to implement a new Catchy integration package with publish-ready quality and package behavior.

It applies to integrations such as Selenium, PuppeteerSharp, RestSharp, Playwright-style adapters, and other domain packages.

## Goal

Build an integration package that:

1. exposes focused assertion APIs for the integration domain,
2. composes with core Catchy pipeline semantics,
3. ships precompiled package internals,
4. supports consumer-side source generation through package delivery.

## Package blueprint

Example package: `Catchy.Selenium`

Recommended project structure:

- `src/Catchy.Selenium/Catchy.Selenium.csproj`
- `src/Catchy.Selenium/Assertions/*`
- `src/Catchy.Selenium/Checks/*` (when logic is reusable/complex)
- `tests/CatchySeleniumTests/*`

Project references in repo development:

- `ProjectReference` to `src/Catchy/Catchy.csproj`
- a `ProjectReference` to `src/Catchy.SourceGenerator` as a private analyzer (`OutputItemType="Analyzer"`,
  `ReferenceOutputAssembly="false"`, `PrivateAssets="all"`) when the package relies on what the generator emits for
  any project, as a user's project would (`Catchy.Playwright`: the quantified entries over `IFrame`); the package does
  not depend on `Catchy.SourceGenerator`

An integration is what a user could write for the same library: assertions on the SDK (`Link`, `Op`, `For`,
`Polling`) and the generator's existing attributes and conventions, without engines of its own for general concerns.
When the package needs something general that core lacks, it goes into core first, for the package and for users.
A mechanism of the library itself stays the library's: Playwright's `Expect` waits inside the browser and is used as
it is, while Selenium, where every read is a separate request, waits with `Polling`. Element conditions a browser
library has no waiting expression for run in one script, `src/BrowserScripts/element-checks.js`, which a browser
package embeds as a resource (`Catchy.Playwright` does): it reads and tests the elements it is given, waits in the
browser while one stays attached, and returns the value it read. `Catchy.Puppeteer` runs Playwright's injected script
for its locators; `scripts/sync-playwright.cs -- <version>` takes it unchanged from the `playwright-core` npm package
into `src/Catchy.Puppeteer/Vendor/Playwright` (with `LICENSE` and `NOTICE`), and the Puppeteer tests run the new copy.

NuGet consumer behavior should follow the explicit model:
`Catchy` for precompiled integration/core APIs,
and `Catchy.SourceGenerator` only when consumer-side generation is needed.

## Step-by-step implementation

### 1) Define scope and API surface

Decide what is in-scope for first package version:

- target objects/types (e.g., Selenium `IWebElement`, `IWebDriver`)
- core assertions (visibility, text, attributes, state)
- async/polling semantics expected by real tests

Keep first version narrow and stable.

### 2) Implement assertions as typed extensions

Add extension methods on `ValueAssertions<T>` in `Assertions/*`.

Use:

- `a.Link(...)` for chain rendering,
- `a.Op(...)` for operation registration,
- `CheckOperation.Sync/Async` depending on behavior.

When logic is shared across methods/types, move it to `Checks/*`.

### 3) Respect chain rendering and pipeline contracts

- visible chain must match user DSL call site,
- trailing modifiers must work as expected (`Because`, logger hooks, wrappers),
- failures should point to caller source location.

For composed assertions, use `DelegateTo(...)` to avoid leaking internal links.

### 4) Package and optional generator behavior

Integration packages should rely on core package delivery model:

- package internals are compiled into integration assembly,
- consumers use `Catchy` alone when no generation attributes are used,
- consumers add `Catchy.SourceGenerator` explicitly for `[AssertFor]`/`[Assertable]`/template generation,
- no manual analyzer project wiring is needed after adding `Catchy.SourceGenerator`.

Validate this through package-consumption smoke tests.

### 5) Add tests

At minimum:

- positive/negative assertion behavior tests,
- chain rendering expectations,
- trailing-modifier interactions,
- null/edge behavior,
- package-consumption smoke scenario where relevant.

### 6) Validate pack/consume path

For local validation:

1. pack required packages to local feed,
2. restore/build smoke consumer against that feed,
3. verify compilation + runtime behavior.

Use the same approach as `tests/NuGetPackageSmoke`.

## Definition of Done for integration package

A package is done when:

1. API surface is documented and tested.
2. Build/test pass on supported TFMs.
3. Package packs and restores cleanly.
4. NuGet consumption path is validated.
5. Canonical docs are updated in same change set.
6. Quality gates from [quality-gates.md](quality-gates.md) are satisfied.

## Planned integrations (candidate list)

Current high-value candidates:

- `Catchy.RestSharp`

Keep this list as implementation guidance only.

## Backlog management policy

Document candidates and acceptance criteria in docs; move backlog management to GitHub Issues/Projects, and keep docs focused on architecture, tutorials, and quality standards.

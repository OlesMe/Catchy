# Catchy.Assertions

![Cat Chy catching a bug](assets/branding/cat-chy-bug-catch-1.png)

Async-native fluent assertion library for .NET — real soft assertions,
observability hooks, and source-generator-powered typed surfaces.

[![NuGet](https://img.shields.io/nuget/v/Catchy.svg)](https://www.nuget.org/packages/Catchy)
[![CI](https://github.com/OlesMe/Catchy/actions/workflows/ci.yml/badge.svg)](https://github.com/OlesMe/Catchy/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-green.svg)](LICENSE)

```sh
dotnet add package Catchy
dotnet add package Catchy.XUnit   # or .XUnit2 (xUnit v2) / .NUnit / .MSTest / .TUnit / .ReqnrollPlugin
```

## Quick look

```csharp
using Catchy;
using static Catchy.Stateless;

await Assert.That(user.Name).IsNotNull();
await Assert.That(order.Total).IsGreaterThan(0m).Because("free orders go through promotions");
await Assert.That(tags).Contains("urgent").And().HasCount(3);
```

Every chain must be awaited; the analyzer in the package warns (CATCHY001) when one isn't.

Soft assertions — all failures collected, reported together:

```csharp
using Catchy;
using static Catchy.AmbientSoft;

await Verify.That(order.Id).IsGreaterThan(0);
await Verify.That(order.Total).IsGreaterThan(0m);
await Verify.That(order.Status).IsNotEmpty();
```

Hard and soft in one test:

```csharp
using Catchy;
using static Catchy.Ambient;

await Assert.That(order.Id).IsGreaterThan(0);           // hard: stops the test
await Assert.Soft.That(order.Total).IsGreaterThan(0m);  // soft: reported with the others after the test
await Assert.Soft.That(order.Status).IsNotEmpty();
```

The runner packages (`Catchy.XUnit`, `.XUnit2`, `.NUnit`, `.MSTest`, `.TUnit`, `.ReqnrollPlugin`) keep this asserter per test
and flush it. For full control without them, the [usage guide](docs/USAGE_GUIDE.md#2-entry-points) shows the
asserter as a property on a base test class.

## Why Catchy?

- **Async-native.** Every chain is `await`ed — attach logs, traces, or AI/spec-driven
  output via async hooks with no threading workarounds.
- **Real soft assertions.** Not scoped exception aggregation. Interleave soft and hard
  assertions; pass failure state across helpers and step definitions via ambient, DI,
  or explicit instance.
- **No IntelliSense pollution.** `Assert.That(value)` — not `.Should()` on every type.
- **Source-generator extensibility.** Add `[Assertable]` to your type, get a full
  typed assertion surface generated. No boilerplate.
- **Trailing modifiers.** `.Because("reason").IgnoringCase()` after the assertion —
  reads like a sentence.
- **Conflict-free aliases.** Built-in `Check` / `Verify` and support for custom ones.
- **MIT, permanently.**

## Status

Early-stage, pre-1.0. The API will change.
[Open a Discussion](https://github.com/OlesMe/Catchy/discussions) before writing code
so direction is agreed first. Issues and PRs are very welcome.

## Documentation

- [Project site](https://olesme.github.io/Catchy/)
- [Usage guide](docs/USAGE_GUIDE.md)
- [Extensibility guide](docs/extensibility-guide.md)
- [Samples](samples/README.md)
- [Benchmarks](tests/CatchyBenchmarks/README.md) against FluentAssertions, Shouldly, NUnit and xUnit
- [Contributing](CONTRIBUTING.md), with the architecture and maintainer docs in [docs/maintainers](docs/maintainers)

## Repository layout

- `src/` — production packages
- `tests/` — automated tests, NuGet smoke validation and benchmarks
- `samples/` — runnable example projects
- `docs/` — canonical documentation

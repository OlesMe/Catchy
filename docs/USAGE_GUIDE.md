# Catchy.Assertions — Usage Guide

This guide documents the current state of Catchy.Assertions and recommended usage patterns.

## Core Principles

### 1. Always Await

**Every assertion chain must be awaited.** The chain builds a lazy pipeline; `await` triggers execution.

```csharp
// ✅ Correct - awaited
await Assert.That(user.Age).IsAtLeast(18);

// ❌ Wrong - not awaited, assertion never runs
task = Assert.That(user.Age).IsAtLeast(18);
```

### 2. Entry Points

Whatever the setup, assertions read the same: `Assert.That(...)`, `Assert.Soft.That(...)`, `Verify.That(...)`. What
differs is where `Assert` comes from.

#### Hard assertions only: `using static`

```csharp
using Catchy;
using static Catchy.Stateless;

// Global singleton, thread-safe for read-only chains
await Assert.That(value).Is(expected);
```

#### Hard and soft: a property (recommended)

A stateful asserter (hard plus `Soft`) belongs to one test. The most predictable way to give each test its own is a
property, for example on a base test class when the runner creates a test class instance per test, with the soft
failures flushed in the runner's teardown. A few lines per project, and nothing happens behind the scenes:

```csharp
// xUnit (an instance per test)
public abstract class AssertingTest : IAsyncLifetime
{
    protected StatefulAsserter Assert { get; } = Asserter.NewStateful();

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;
    public async ValueTask DisposeAsync() => await Assert.Soft.SoftState.FlushIfNeeded();
}

public class OrderTests : AssertingTest
{
    [Fact]
    public async Task Order_is_valid()
    {
        await Assert.That(order.Id).IsGreaterThan(0);        // hard: stops the test
        await Assert.Soft.That(order.Total).IsGreaterThan(0); // soft: reported after the test
    }
}
```

The same with each runner's own hooks: MSTest `[TestCleanup]` and TUnit `[After(Test)]` (both create an instance per
test); NUnit reuses the fixture instance, so the asserter is created in `[SetUp]` and flushed in `[TearDown]`. In
Reqnroll, base step definitions take the scenario's `StatefulAsserter` from the container (`Catchy.ReqnrollPlugin`
registers one per scenario and flushes it as the last step):

```csharp
public abstract class StepsBase(StatefulAsserter assert)
{
    protected StatefulAsserter Assert { get; } = assert;
}
```

For soft assertions only, the property is a `SoftAsserter` named `Verify`. Runnable versions for every runner are in
`samples/Runner*Demo/PropertySamples.cs` and `samples/RunnerReqnrollDemo`.

#### Explicit instances

When an asserter is created explicitly where it is used (custom settings, detached work), name the instance after the
command it stands for, in lowercase:

```csharp
// Hard and soft, with custom settings
var assert = Asserter.NewStateful(s => s.OnAssertion = [myLogger]);
await assert.That(x).Is(1);
await assert.Soft.That(y).Is(2);
```

```csharp
// Soft only, with custom settings
var verify = Asserter.NewSoft(s =>
    s.OnSoftFailure = [async info => await CaptureScreenshot(info)]);
await verify.That(y).Is(2);
```

```csharp
// Soft only, catching only specific exception types
var verify = Asserter.NewSoft<AssertionException>();
```

#### Ambient integrations

If you'd rather not set this up, the runner packages (`Catchy.XUnit`, `Catchy.XUnit2`, `Catchy.NUnit`, `Catchy.MSTest`, `Catchy.TUnit`,
`Catchy.ReqnrollPlugin`) keep a stateful asserter per test for you, behind `using static` entry points, and flush it:

```csharp
using Catchy;
using static Catchy.Ambient;

await Assert.That(x).Is(1);        // hard
await Assert.Soft.That(y).Is(2);   // soft
```

```csharp
using Catchy;
using static Catchy.AmbientSoft;

await Verify.That(y).Is(2);        // soft only
```

They rely on the runner's test context, `AsyncLocal` or a container, depending on the runner (see
[Integration patterns](#integration-patterns-across-frameworks-stateful-usage-strategies)).

#### Other names

If `Assert` clashes with the test runner's own `Assert` class, use the built-in aliases:

```csharp
using Catchy;
using static Catchy.StatelessAlias;   // or Catchy.AmbientAlias for the ambient asserter

await Check.That(value).Is(expected);
```

For a name of your own, define an entry point once:

```csharp
using Catchy;
using static Catchy.Stateless;

public static class MyEntry
{
    public static StatelessAsserter Ensure => Assert;
}
```

```csharp
using static MyEntry;

await Ensure.That(total).IsGreaterThan(0);
```

#### Settings

An asserter takes a copy of its settings when it is created: of `AssertionSettings.Global`, of the settings passed in,
or of `Global` changed by the configure callback. Later changes to `Global` reach only asserters created afterwards,
and a change through `assert.Settings()` reaches only that asserter (and its `Soft`). Asserters are created per test,
so configure `Global` once at startup. The stateless `Assert` (`using static Catchy.Stateless`) is the exception: it
uses `Global` itself.

## Soft Assertions

### Models

1. **Ambient Model** (provider-managed state scope):

   ```csharp
   // Automatically managed by test framework integration package
   await Assert.Soft.That(x).Is(1);
   await Assert.Soft.That(y).Is(2);

   // Option A: explicit flush
   await Assert.Soft.SoftState.FlushIfNeeded();

   // Option B: assertion-style check
   await Assert.That(Assert.Soft).HasNoErrors();
   ```

   Provider details by framework package:

   - xUnit: `AsyncLocal` scope provider.
   - Reqnroll plugin default: `AsyncLocal` scenario provider.
   - MSTest: `TestContext.Properties` preferred, `AsyncLocal` fallback.
   - TUnit: per-test provider keyed on `TestContext`.

   Reqnroll also supports non-`AsyncLocal` usage patterns in step code:

   - DI step-constructor pattern: inject `StatefulAsserter` directly into `[Binding]` classes.
   - Base-steps pattern: derive step classes from a shared base that holds injected `StatefulAsserter`.
   - Scenario container/body-object pattern: register/reuse scenario-scoped stateful instance in container and consume from step classes.

   `AsyncLocal` is generally safe for normal awaited test flow in one scenario context.
   Prefer explicit/scenario-owned stateful instance for detached/parallel execution
   (`Task.Run`, `Parallel.*`, fire-and-forget).

1. **Instance Model** (recommended for parallel/detached contexts):

   ```csharp
   var verify = new SoftAsserter();
   await verify.That(x).Is(1);
   await verify.That(y).Is(2);

   // Checkpoint/revert support
   var cp = verify.Checkpoint();
   await verify.That(z).Is(3);
   verify.Revert(cp); // Revert to checkpoint

   // Flush explicitly
   if (verify.HasFailures)
       throw verify.SoftState.AggregateException!;
   ```

1. **Per-Chain Model**:

   ```csharp
   var state = new SoftState();
   await Assert.That(x).Is(1).With(state);
   await Assert.That(y).Is(2).With(state);

   // Flush
   await Assert.That(state).HasNoErrors();
   ```

### Failures within one chain

In soft mode a chain goes on after a failed check, so independent checks are all reported:

```csharp
await Verify.That(name).StartsWith("A").And().EndsWith("z");   // both failures reported
```

A failed precondition ends its chain instead: `IsNotNull`, `HasValue`, `IsNotNullOrEmpty`, `IsNotNullOrWhiteSpace`,
`IsInstanceOf`, a typed entry (`That<Order>(value)`) given a value of another type, and a value that can't be computed
(a throwing projection). The checks after it would only fail again for the same reason; hooks see them as `Skipped`.

```csharp
await Verify.That(name).IsNotNull().And().HasLength(3);   // one failure when name is null
```

### Hooks

```csharp
// OnSoftFailure - immediate callback when soft assertion fails
var verify = Asserter.NewSoft(s =>
    s.OnSoftFailure = [
        async info => await CaptureScreenshot(info),
        async info => await LogToTelemetry(info)
    ]);

// OnFlush - called on flush before throw/action
var state = new SoftState();
state.OnFlush = [
    ex =>
    {
        Telemetry.TrackErrors(ex.InnerExceptions.Count);
        return Task.CompletedTask;
    },
    ex =>
    {
        Logger.LogErrors(ex);
        return Task.CompletedTask;
    }
];
```

### Flush lifecycle: accumulation, auto/manual flush, and callbacks

Soft failures are always accumulated in `SoftState` (`Errors`, `ErrorCount`, `HasFailures`).

Manual flush options:

```csharp
// 1) Explicit flush by API (throws aggregate by default)
await verify.SoftState.FlushIfNeeded();

// 2) Assertion-based flush check
await Assert.That(verify.SoftState).HasNoErrors();

// 3) Manual throw from aggregate (when custom flow is needed)
if (verify.HasFailures)
    throw verify.SoftState.AggregateException!;
```

Flush behavior controls:

```csharp
var state = new SoftState
{
    FlushOnce = true, // default: first successful flush marks AlreadyFlushed
    FlushAction = async aggregate =>
    {
        // Custom sink instead of throw (e.g. test framework integration)
        await ReportAggregate(aggregate);
    }
};

// Callbacks triggered before FlushAction/throw
state.OnFlush = [
    async aggregate => await CaptureArtifacts(aggregate)
];
```

Checkpoint/revert for staged verification:

```csharp
var cp = verify.Checkpoint();
await verify.That(stepA).IsTrue();
await verify.That(stepB).IsTrue();

// Discard failures from this stage if needed
verify.Revert(cp);
```

Auto-flush patterns are typically provided by integration packages/hooks:

- xUnit: `AmbientTestBase.DisposeAsync()` flushes soft state.
- NUnit: `AmbientTestBase` tear-down, or `[assembly: AmbientAssertions]` without a base class, flushes soft state.
- MSTest: `AmbientTestBase` cleanup flushes soft state.
- TUnit: `AmbientHooks.After` flushes soft state.
- Reqnroll: a flush step generated after the last step of each scenario fails it with the aggregated soft failures.

## Stateful Asserter: hooks, wrappers, logging/reporting/screenshot flows

Use stateful asserter when you need per-test hooks and shared soft lifecycle:

```csharp
var assert = Asserter.NewStateful(cfg =>
{
    cfg.OnAssertion = [
        info =>
        {
            // Central assertion telemetry/logging hook
            return ValueTask.CompletedTask;
        }
    ];

    cfg.OnSoftFailure = [
        async info =>
        {
            // Called immediately when soft failure is captured
            await CaptureScreenshot(info);
            await AttachToReport(info);
        }
    ];

    cfg.OnExecution = [
        async (pipeline, next) =>
        {
            var started = DateTime.UtcNow;
            try
            {
                await next();
            }
            finally
            {
                var elapsed = DateTime.UtcNow - started;
                await TrackDuration(elapsed);
            }
        }
    ];
});

await assert.That(pageTitle).Contains("Dashboard");
await assert.Soft.That(userName).Is("admin");
```

Hook roles:

- `OnAssertion` — runs for assertion outcomes, hard and soft (logging/telemetry/reporting, screenshots). A chain with
  `.Within(...)` or `.WithRetry(...)` reports the outcome of its last attempt only, once.
- `OnSoftFailure` — runs when a soft failure is added to collection, after `OnAssertion` saw it.
- `OnInterimError` — runs for each attempt of a waiting chain that did not hold, with its exception.
- `OnExecution` — wrapper pipeline around execution (`next`) for cross-cutting behaviors.
- `OnHookError` — receives exceptions thrown by `OnAssertion` and `OnSoftFailure` hooks.

A hook that throws is not ignored. Every hook still runs; then, without `OnHookError` handlers, the errors are
thrown as a `HookException`, which also carries the assertion's own failure (`AssertionFailure`). With handlers,
they get each error and the assertion behaves as if the hook had not failed:

```csharp
var assert = Asserter.NewStateful(cfg =>
{
    cfg.OnAssertion = [SendToReport];
    cfg.OnHookError = [error => { Log($"{error.Hook} failed: {error.Exception}"); return ValueTask.CompletedTask; }];
});
```

An `OnFlush` callback that throws is reported the same way, after the flush: a `HookException` that carries the
soft failures.

A reporter or a tracer does not create the asserters it reports on, and an asserter with settings of its own does not
take the hooks of `AssertionSettings.Global`. For that there are observers of the whole process, in `Catchy.Sdk`:

```csharp
IDisposable subscription = AssertionObservers.Add(info => { trace.Write(info); return ValueTask.CompletedTask; });
```

An observer sees what `OnAssertion` sees, from every asserter, until the subscription is disposed. Observers run before the
hooks of the asserter, and an exception in one is treated like that of an `OnAssertion` hook.

Use wrappers for concerns like:

- timing/metrics,
- fail-evidence collection,
- temporary context slot injection,
- custom retry/short-circuit policies.

### Agentic and spec-driven usage (Copilot / Codex / Claude Code)

For agent-assisted and SDD workflows, treat assertion events as trace records.
`AssertionInfo` already gives core fields needed for reproducible diagnostics:

- `Source.File`, `Source.Line`, `Source.Member` (trace location),
- `Chain` (the assertion as written at the call site),
- `Actual`, `Expected` (the value under test, and the value compared against for equality and comparison checks),
- `Status` (passed/failed/skipped),
- `UserMessage` (`Because(...)` context from spec intent),
- `Exception` (failure payload),
- `Duration` (timing signal).

Recommended pattern:

- use `OnAssertion` for both success and failure traces,
- use `OnSoftFailure` for immediate failure artifacts (screenshots, dumps),
- enrich each record with spec/test metadata (`SpecId`, `CaseId`, `StepId`).

```csharp
var assert = Asserter.NewStateful(cfg =>
{
    cfg.OnAssertion = [async info =>
    {
        var trace = new
        {
            status = info.Status.ToString(),
            file = info.Source.File,
            line = info.Source.Line,
            member = info.Source.Member,
            chain = info.Chain,
            because = info.UserMessage,
            durationMs = info.Duration.TotalMilliseconds,
            error = info.Exception?.Message
        };

        await AgentTraceSink.WriteAsync(trace); // JSONL/OTel/etc.
    }];

    cfg.OnSoftFailure = [async info =>
    {
        await ScreenshotService.CaptureAsync(info.Source.File, info.Source.Line);
        await ArtifactSink.AttachAsync("assertion-failure", info.ToString());
    }];
});
```

Why log successful assertions too:

- agents can compare expected spec path vs actual executed chain,
- flaky behavior investigation benefits from timing and pass history,
- replayable traces improve automated remediation prompts.

Per-chain custom formatting is supported with `.With(...)`:

```csharp
await Assert.That(order.Total).IsGreaterThan(0)
    .Because("SPEC-ORD-014: order total must be positive")
    .With(info => SpecLogger.Log("SPEC-ORD-014", info));
```

## Trailing Modifiers

Trailing modifiers attach to the pipeline and are executed when awaited:

### `.Because(reason)`

```csharp
await Assert.That(user.Age).IsAtLeast(18)
    .Because("registration requires adulthood");
```

### `.With(...)` (per-chain hooks/config/context)

`With(...)` is the unified trailing extension family. Use overloads for the needed concern:

```csharp
// Assertion callback hook
await Assert.That(pageTitle).Contains("Home")
    .With(async info =>
    {
        await SendToMyService(info);
        await LogToFile(info);
    });

// Soft context injection for this chain
var state = new SoftState();
await Assert.That(x).Is(1).With(state);

// Soft asserter context injection (settings + soft state)
var verify = Asserter.NewSoft();
await Assert.That(y).Is(2).With(verify);

// Per-chain equals/deep-equality configuration
await Assert.That(actual).IsEquivalentTo(expected)
    .With((EqualsOptions o) => o.StringComparison = StringComparison.OrdinalIgnoreCase);
```

### `.Within(timeout, every)` (polling an async operation)

```csharp
// Runs the operation again until it succeeds or the timeout passes
await Assert.That(async () => await FetchData())
    .Succeeds().Within(TimeSpan.FromSeconds(2));
```

### `.WithRetry(times, every)`

```csharp
await Assert.That(async () => await FetchData())
    .Succeeds().WithRetry(5, every: TimeSpan.FromMilliseconds(100));
```

The failure of a polled or retried chain is its last attempt's, with a first line telling how the attempts went:
`Failed 12 attempts in 5003 ms, the last one:`.

In soft mode (`Assert.Soft.That(...)`) the attempts are repeated the same way; only the last failure is collected, once,
when the time or the attempts run out. Assert inside the repeated delegate with a hard asserter: a soft one would collect
a failure on every attempt.

### `.During(duration, every)`

The opposite of `.Within`: the chain runs again and again for the whole duration, and once more when it is up, and
fails at the first attempt that does not pass.

```csharp
// the service keeps answering for 2 s
await Assert.That(async () => await client.PingAsync()).Succeeds().During(TimeSpan.FromSeconds(2));
await Assert.Holds(() => queue.Count == 0).During(TimeSpan.FromSeconds(2), every: TimeSpan.FromMilliseconds(100));
```

The failure starts with how long the chain held: `Held for 1200 ms of 2000 ms, then attempt 7 failed:`, followed by
the failure of that attempt. It is the chain's outcome, so hooks see it once (`OnAssertion`) and `OnInterimError` sees
no attempt. `.During` exists where `.Within` repeats the chain: on functions and on `Holds`.

### Checks on a function's result: `.Returns(...)`

`Returns` checks the result of an async function. Each attempt of `.Within`, `.WithRetry` or `.During` calls the
function again and checks the new result:

```csharp
// a condition: the failure shows each part of it for the last result
await Assert.That(() => repo.GetOrderAsync(id)).Returns(o => o.Status == Status.Shipped).Within(TimeSpan.FromSeconds(5));

// any chain on the result
await Assert.That(() => queue.PeekAllAsync()).Returns(items => Check.That(items).HasCountOf(3)).Within(TimeSpan.FromSeconds(5));
```

The chain form runs the returned chain as part of the attempt, whatever asserter started it: a failure fails the
attempt, and only the outer chain's outcome reaches hooks and soft collection. The inner chain cannot be polled itself;
`Within`, `WithRetry` and `During` go on the outer one. When the function throws, the attempt fails with its exception.
For a synchronous function, poll a condition: `Assert.Holds(() => repo.GetOrder(id).Status == Status.Shipped).Within(...)`.

### `.When(condition)` / `.WhenNot(condition)`

```csharp
await Assert.That(value).Is(1).When(isEnabled);
await Assert.That(value).Is(1).WhenNot(isDisabled);
```

### String comparison: `.IgnoringCase()`, `.IgnoringLineEndings()`

The string comparisons of a chain are ordinal and see line endings as they are, unless the chain says otherwise:

```csharp
await Assert.That(report).Is(expectedReport).IgnoringLineEndings();               // \r\n, \r and \n are the same
await Assert.That(log).Contains("error: timeout").IgnoringCase();
await Assert.That(text).StartsWith("Total\n").IgnoringLineEndings().IgnoringCase();
```

`.UsingOrdinal()`, `.UsingCurrentCulture()` and `.UsingInvariantCulture()` choose the comparison; `.RespectingCase()` and
`.RespectingLineEndings()` undo a setting made for the asserter (`DefaultStringComparison`, `IgnoreLineEndings`).
`.IgnoringLineEndings()` applies to `Is`, `IsNot`, `IsOneOf`, `Contains`, `DoesNotContain`, `ContainsAll`,
`ContainsAny`, `StartsWith`, `DoesNotStartWith`, `EndsWith` and `DoesNotEndWith`; a failing `Is` names the mode and
points at the first difference that counts.

## Execution Wrappers (Advanced)

Wrappers provide cross-cutting concerns around assertion execution:

```csharp
var assert = Asserter.NewStateful(cfg =>
{
    // Telemetry wrapper
    cfg.OnExecution = [
        (pipeline, next) => ExecutionWrapperExamples.Telemetry("assertion", (name, dur, ok) =>
            Console.WriteLine($"{name} {dur.TotalMilliseconds}ms ok={ok}"))(pipeline, next)
    ];

    // Evidence-on-failure wrapper
    cfg.OnExecution = [.. cfg.OnExecution,
        (pipeline, next) => ExecutionWrapperExamples.EvidenceOnFailure(async pipeline =>
        {
            // Capture screenshot, DOM dump, etc.
            if (pipeline.Slots.TryGet<Playwright.IPage>(out var page))
                await page.ScreenshotAsync();
        })(pipeline, next)
    ];
});

await assert.That(x).Is(y);
```

## Provider-Backed Assertions

A value that is only available asynchronously (a page title, a response body) starts a chain with
`new ValueAssertions<T>(pipeline, provider)`. The provider is awaited once, when the first check that reads the value
runs, and every check then reads it as any other value; a provider that throws fails the chain like a failing check:

```csharp
public static ValueAssertions<string?> Title(this ValueAssertions<IPage> a)
{
    a.Link("Title");
    return new ValueAssertions<string?>(a.GetPipeline(), () => a.GetValue().TitleAsync());
}

await Assert.That(page).Title().StartsWith("Home").And().Contains("Shop");
```

A value read later in the chain is read after the checks before it, so a title read after a waiting check sees the page
that check waited for.

## Integration patterns across frameworks (stateful usage strategies)

This section summarizes practical ways to use stateful/soft flows across xUnit, NUnit, MSTest, TUnit, Reqnroll, and custom environments.

### 1) A property (recommended)

An `Assert` property (or `Verify` for soft only) on a base test class or base step definitions, created per test and
flushed in the runner's teardown, as in [Entry Points](#hard-and-soft-a-property-recommended). Ownership, lifetime
and flush are visible in your code; nothing depends on thread-locals or ambient context, so it also holds for detached
work started from the test.

Tradeoff: a few lines in a base class per project.

### 2) Explicit instances

```csharp
var assert = Asserter.NewStateful();

await assert.That(value).Is(expected);
await assert.Soft.That(other).Is(otherExpected);
await assert.Soft.SoftState.FlushIfNeeded();
```

For a local need: custom settings for a few checks, or detached work (`Task.Run`, `Parallel.*`) that should own its
asserter.

### 3) From a DI container

When the test host has a container, register a stateful asserter per test or scenario and inject it, then keep it in
a property as in 1). `Catchy.ReqnrollPlugin` does this for Reqnroll: one `StatefulAsserter` per scenario in the
scenario container, flushed as the scenario's last step.

### 4) Ambient integration packages

The runner packages keep the asserter for you behind `using static Catchy.Ambient` / `Catchy.AmbientSoft`:

- `Catchy.XUnit` and, for xUnit v2, `Catchy.XUnit2` (`AmbientTestBase`; the asserter lives in the test's async flow)
- `Catchy.NUnit` (provider + `AmbientTestBase`, or `[assembly: AmbientAssertions]` without a base class)
- `Catchy.MSTest` (provider + `AmbientTestBase`)
- `Catchy.TUnit` (provider + global hooks `AmbientHooks`)
- `Catchy.ReqnrollPlugin` (runtime + generator plugin: provider, the asserter in the scenario container, and the
  generated end-of-scenario flush step)

Nuances:

- Ambient is convenient for regular test flow.
- xUnit/Reqnroll ambient providers use `AsyncLocal`: good for normal awaited flow in one logical test context.
- MSTest provider prefers `TestContext.Properties` (with `AsyncLocal` fallback), reducing context-loss risk in MSTest lifecycle.
- TUnit provider keeps the asserter in the test's `TestContext`, so hooks, the test body and continuations on other threads share it.
- For detached async/parallel work (`Task.Run`, `Parallel.ForEach`, background fire-and-forget), prefer explicit `SoftAsserter` / `StatefulAsserter` ownership.
- Keep a single clear flush owner per test/scenario to avoid duplicate or missed flush.
- Each integration registers its ambient provider itself, and one test process takes one: a second integration's
  provider is rejected with an error naming both. Without any integration, the ambient asserter follows the async flow.

## Best Practices

### 1. Write assertions as commands

Hard only: `using static Catchy.Stateless`, then `Assert.That(...)`. Hard and soft: an `Assert` property per test
(`Assert.That`, `Assert.Soft.That`), or `Verify` for soft only; the ambient entry points when an integration package
manages it. Explicit instances are named `assert` and `verify`.

### 2. Configure where the asserter is created

```csharp
// In the base class, once per test
protected StatefulAsserter Assert { get; } = Asserter.NewStateful(s =>
{
    s.OnAssertion = [myLogger];
    s.OnSoftFailure = [screenshotCapture];
});
```

### 3. Trail Modifiers After Assertion Methods

```csharp
// ✅ Correct - trailing modifiers after assertion operation
await Assert.That(x).Is(1)
    .Because("reason")
    .With(info => Logger.Log(info.ToString()));

// ❌ Wrong - callback attached before assertion operation
await Assert.That(x)
    .With(info => Logger.Log(info.ToString()))
    .Is(1); // callback is not attached to the intended final operation flow
```

### 4. Use Hooks for Cross-Cutting Concerns

```csharp
// Soft failure hooks for screenshots, logging, telemetry
var verify = Asserter.NewSoft(s =>
    s.OnSoftFailure = [
        async info => await CaptureScreenshot(info),
        async info => await LogToTelemetry(info)
    ]);

// Execution wrappers for telemetry, evidence capture
var assert = Asserter.NewStateful(cfg =>
    cfg.OnExecution = [telemetryWrapper]);
```

### 5. Prefer Instance Model for Parallel/Detached Contexts

```csharp
// In Task.Run or parallel scenarios, use explicit instance
var verify = new SoftAsserter();
await Task.Run(async () =>
{
    await verify.That(x).Is(1);
});
```

## Examples

### Basic Assertions

```csharp
// Primitives
await Assert.That(a).Is(b);
await Assert.That(n).IsGreaterThan(0);
await Assert.That(text).Contains("hello");

// Numbers within a tolerance: absolute, or relative to the expected value
await Assert.That(ratio).IsCloseTo(0.5, 0.001);
await Assert.That(total).IsCloseTo(100.0, Tolerance.Relative(0.01));             // at most 1% of 100

// Collections
await Assert.That(collection).HasCount(5);
await Assert.That(collection).Contains(item);

// Exceptions (the delegate is async: Func<Task>)
await Assert.That(async () => await service.LoadAsync()).Throws<InvalidOperationException>();

// Tasks
await Assert.That(async () => await FetchData()).CompletesWithin(TimeSpan.FromSeconds(1));
await Assert.That(uploadTask).Throws<TimeoutException>();                         // Task<T>: Throws<T, TimeoutException>()
```

### Soft Assertions with Hooks

```csharp
var verify = Asserter.NewSoft(s =>
    s.OnSoftFailure = [
        async info => 
        {
            var ex = info.Exception as AssertionException;
            Console.WriteLine($"Soft failure: {ex?.Body}");
        }
    ]);

await verify.That(1).Is(2);
await verify.That("a").Is("b");

// Flush and verify
if (verify.HasFailures)
    throw verify.SoftState.AggregateException!;
```

### Async sequences

Catchy has no entry for `IAsyncEnumerable<T>`. Collection assertions take its items, read first with `ToListAsync`
(`System.Linq.AsyncEnumerable` in .NET 10, the `System.Linq.Async` package before it):

```csharp
await Assert.That(await repository.StreamOrdersAsync().ToListAsync()).HasCountOf(3).And().Contains(expected);
```

To assert on reading the sequence itself, wrap the read in an async function; it starts the function chain, so
`Throws`, `CompletesWithin` and `WithRetry` apply, and every attempt reads the sequence again:

```csharp
await Assert.That(async () => await repository.StreamOrdersAsync().ToListAsync()).Throws<List<Order>, TimeoutException>();
await Assert.That(async () => await repository.StreamOrdersAsync().ToListAsync()).CompletesWithin(TimeSpan.FromSeconds(2));
```

Passed as it is, `That(sequence)` starts the object chain over the sequence object. Analyzer CATCHY003 reports it;
its fix replaces the argument with `await sequence.ToListAsync()` where a `ToListAsync` is available and the code is
in an async function. A `That(IAsyncEnumerable<T>)` overload would make `That(x)` ambiguous for every type that is
also an `IEnumerable<T>`, such as an EF Core `DbSet<T>`.

A sequence that never ends must be bounded before it is read (`Take(n)`). Stopping at the first matching item and
timing single items are not covered.

### Quantified Assertions

```csharp
// All items satisfy condition
await Assert.ThatEachOf(users).Satisfies(u => u.Age >= 18);

// Any item satisfies condition
await Assert.ThatAnyOf(users).Satisfies(u => u.IsAdmin);

// None satisfy condition
await Assert.ThatNoneOf(users).Satisfies(u => u.IsDeleted);
```

### Inspecting items

```csharp
await Assert.That(orders).ContainsEquivalentOf(expected)
    .With((EqualsOptions o) => o.ExcludedProperties.Add("Id"));

await Assert.That(orders).SatisfyRespectively(
    async o => await Assert.That(o.Status).Is(Status.Paid),
    async o => await Assert.That(o.Lines).HasCountOf(2));

await Assert.That(orders).SatisfyInAnyOrder(
    async o => await Assert.That(o.Customer).Is("Ann"),
    async o => await Assert.That(o.Customer).Is("Bob"));
```

`ContainsEquivalentOf` compares as `IsEquivalentTo` does, with the chain's options and rules; its failure shows the item
with the fewest differences. `SatisfyRespectively` wants one item per inspector, each satisfying its own, in order.
`SatisfyInAnyOrder` pairs items with inspectors in whatever order works; it runs every inspector against every item.
An inspector fails by throwing, so a test framework's own assertions work there too. Await Catchy assertions in it with
a hard asserter: a soft one collects the failure instead of throwing. An inspector written as `x => Assert.That(x).Is(1)`
drops the chain without running it; CATCHY001 reports it.

### Chaining with Connectors

```csharp
await Assert.That(x)
    .IsGreaterThan(0).And()
    .IsLessThan(100).And()
    .IsEven();

await Assert.That(text)
    .IsNotNull().But()
    .IsNotEmpty();
```

### Exception details

```csharp
await Assert.That(async () => await service.LoadAsync())
    .Throws<InvalidOperationException>(e => e.Message.Contains("invalid"));
```

### Capturing an item

`HasSingleItem`, `HasFirst`, `HasLast`, `HasItemAt`, `HasElementAt` and `Contains(predicate, …)` capture the item they
find into an `AssertionResult<T>`, filled when the chain runs:

```csharp
await Assert.That(orders).HasSingleItem(out var order);
await Assert.That(order.Value.Total).IsGreaterThan(0);
```

`order.Value` throws until the chain has been awaited, and stays empty (`HasValue` is false) when the check failed in
soft mode or was skipped by `When(...)`. `Succeeds(out var result)` and `DoesNotThrow(out var result)` capture a result
the same way.

### Conditions: `Holds(() => condition)`

`Holds` asserts a boolean condition. When it is false, the failure shows the value of every part of it:

```csharp
await Assert.Holds(() => order.Total == expected.Total * 2);
```

```text
Expected order.Total == expected.Total * 2 to be true, but it was false
  order              = Order { Total = 10, Lines = [Line { … }] }
  order.Total        = 10
  expected           = Order { Total = 6, Lines = [] }
  expected.Total     = 6
  expected.Total * 2 = 12
```

The compiler passes the lambda as an expression tree, and Catchy evaluates it part by part, each part once, with the
C# semantics of every operator and cast. `&&`, `||`, `?:` and `??` skip what C# skips, and the parts they skip are not
listed. When a part throws, the failure names that part and the exception instead of letting the exception through.
A lambda passed to a method inside the condition (`lines.Any(l => l.Qty > 5)`) runs as a delegate, and its own parts
are not listed, and neither is the value of a delegate the condition calls.

`.Within(timeout, every)`, `.WithRetry(times, every)` and `.During(duration, every)` evaluate the condition again on
every attempt, and the failure shows the values of the last attempt:

```csharp
await Assert.Holds(() => queue.Count == 0).Within(TimeSpan.FromSeconds(5));
```

What a condition cannot contain is what the C# compiler refuses in an expression tree: assignments, `await`, local
functions, `ref struct` values. Under C# 14 an array's `Contains` binds to a span method; `Holds` evaluates it on the
array. The other span methods (`SequenceEqual`, `StartsWith`, ... on an array) fail with a message that names them:
call them outside the condition. `Holds` is not an overload of `That`: a lambda that throws, as in
`That(() => throw ...)`, fits any return type and would match both.

### Snapshots: `MatchesSnapshot()` and `MatchesInlineSnapshot(...)`

A snapshot assertion writes the value as text and compares it with the text accepted before. A string is written as
it is. Any other value is written as indented JSON of its public members, in declaration order: collections as arrays,
dictionaries as objects, enums by name.

```csharp
await Assert.That(order).MatchesSnapshot();
await Assert.That(invoice.ToHtml()).MatchesSnapshot("html"); // a name for each snapshot of one test
```

The snapshot is a file in the folder of the test's source file: `OrderTests.Totals.verified.json` for the test
`Totals` in `OrderTests.cs` (`.txt` for a string, the name after the test: `OrderTests.Totals.html.verified.txt`).
When the file is missing or the text differs, the assertion fails with a line diff and writes the received text
beside it (`OrderTests.Totals.received.json`). To accept it, rename the received file to `.verified`, or run the tests
with `CATCHY_ACCEPT_SNAPSHOTS=1`, which writes every received text as the snapshot and passes. Commit the `.verified`
files; keep `*.received.*` out of source control.

An inline snapshot keeps the expected text in the test:

```csharp
await Assert.That(line).MatchesInlineSnapshot("""
    {
      "Sku": "A-1",
      "Qty": 2
    }
    """);
```

Start one with no argument, `MatchesInlineSnapshot()`: the failure shows the text, and with `CATCHY_ACCEPT_SNAPSHOTS=1`
the received text is written into the source file as a raw string literal, at the line the compiler recorded for the
call. Run the accepting pass on the sources the tests were built from; after editing the file, build again.

The settings are in `AssertionSettings.Snapshots`, globally or per asserter:

- `ScrubGuids` and `ScrubDates` (on by default) write each `Guid`, `DateTime` and `DateTimeOffset` as `Guid_1`,
  `DateTime_1`, ..., numbered in order of first appearance, so the same value keeps its number.
- `Scrubbers` are replacements applied in order to the written text, for anything else that changes between runs.
- `Directory` replaces the folder of the test's source file, for tests run where their sources are not: the default
  comes from `[CallerFilePath]`, the path at build time.
- `Accept` is the setting `CATCHY_ACCEPT_SNAPSHOTS` turns on.

A test run once per case (`[Theory]`, `[Arguments]`) shares one snapshot name: the second case with other text fails
and asks for a name per case, such as `MatchesSnapshot($"qty-{qty}")`. A member that throws is written as
`threw <exception>: <message>`, and a reference back to an object being written as `cycle: <type>`. The items of an
unordered collection (a `HashSet<T>`, a dictionary) are written in the order it enumerates them.

### Sub-Chain Projection

```csharp
await Assert.That<User>(user)
    .ThatHas(u => u.Address).ThatHas(a => a.City)
    .Is("New York");
```

### Deep Equality with Rules

```csharp
var rule = DeepEqualRule.For<Order>()
    .Exclude(o => o.Timestamp);

await Assert.That<Order>(actualOrder).IsEquivalentTo(expectedOrder).With(rule);
```

A rule from `DeepEqualRule.For<TSource, TTarget>()` compares members of the same name. `Match` pairs members with
different names, or gives a pair a comparer of its own; the members a `Match` expression reads are compared only there,
so they are not reported as missing. A rule from `DeepEqualRule.Explicit<TSource, TTarget>()` compares only its
`Match` pairs.

```csharp
var byName = DeepEqualRule.For<Person, PersonDto>()
    .Match(p => p.FullName, d => d.Name)                       // alias; Id, Age and the rest by name
    .Match(p => p.Email, d => d.Email, StringComparer.OrdinalIgnoreCase);

var only = DeepEqualRule.Explicit<Person, PersonDto>()
    .Match(p => p.FullName, d => d.Name);                      // nothing else is compared
```

`.With(rule)` applies a rule to one chain. `rule.Register()` applies it to every chain, and so does a rule registered in
an asserter's settings (`settings.DeepEqualRules = new DeepEqualRuleContainer()`, then `.Add(rule)`). `.With((EqualsOptions o) => ...)`
sets the options of one chain:

| Option | Effect |
| --- | --- |
| `ExcludedProperties`, `PropertyFilter` | Members left out by name, at any depth, so in every item of a collection too |
| `IgnoreCollectionOrder` | Collections compare as multisets |
| `IgnoreMemberNameCase` | Members of two different types pair up ignoring case (`Id` with `ID`); an exact name comes first |
| `IgnoreExtraProperties` | A member of the actual value the expected one lacks is not a difference |
| `StringComparison`, `FloatTolerance` | How strings and `float`/`double` values compare |
| `IgnoreNullProperties`, `IgnoreCyclicReferences` | Members null on both sides are skipped; a cycle compares as equal |

A failed equivalence lists each difference with its path: members and collection items are followed down to the values
that differ, and an item a collection lacks or has in excess is named by its index (or listed as missing or extra
when `IgnoreCollectionOrder` is set):

```text
  Customer: "Ann" != "Anne"
  Lines[1].Qty: 2 != 5
  Lines[3]: missing, expected Line { Sku = "D", Qty = 1 }
```

When the options differ from the defaults, or the chain or the asserter has rules, the message ends with how the values
were compared:

```text
  compared with: collections in any order; excluding Id; rules for Person → PersonDto
```

Strings, numbers, enums and the other BCL values (`Guid`, `DateTime`, `Uri`, ...) compare with `Equals`; key-value
pairs and tuples are followed into their items.

Records, anonymous objects and types without their own `ToString` are shown by their members. Failure messages are
built in the invariant culture, so numbers and dates read the same on every machine.

## NativeAOT and trimming

`Catchy`, `Catchy.TUnit`, `Catchy.XUnit`, `Catchy.NUnit` and `Catchy.MSTest` are marked AOT-compatible: tests published
with `PublishAot` (TUnit, xUnit v3) run with no trimming warning from them. The browser, Cecil and Reqnroll packages are
not, as their dependencies are not.

Deep equality and failure messages read the public members of objects. Those members are registered at compile time
by a source generator the `Catchy` package carries: it sees the types of the values passed to `That(...)`,
`IsEquivalentTo`, `IsNotEquivalentTo`, `IsDeepCloneOf`, `ContainsEquivalentOf` and `DeepEqualRule.For`, and follows
their members, collection items, key-value pairs and tuples, anonymous types included. Under NativeAOT that is the only
source. A value whose type no call site names, such as a `Circle` in a member typed `Shape`, fails the chain with a
message naming the type; register it for the assembly:

```csharp
[assembly: ComparedByMembers(typeof(Circle))]
```

Private and protected nested types and file-local types cannot be registered. Under JIT a type the generator did not
see is read by reflection.

A condition passed to `Holds` is evaluated without generating code. Two forms inside it make the expression tree the
compiler builds warn in an AOT build: an array literal (`new[] { ... }`, `Expression.NewArrayInit`) and an object
initializer (`new Line { Qty = 2 }`, `Expression.Bind`). Create those values before the condition and use them in it.

Snapshots write values member by member from the same type shapes as deep equality: the generator sees the static type
of the value passed to `That`. A subtype or an interface implementation known only at run time needs
`[assembly: ComparedByMembers(typeof(X))]`, or the snapshot fails with a message naming the type.

Some APIs need reflection the trimmer cannot follow and carry `[RequiresUnreferencedCode]`, so an AOT build warns where
they are called:

- JSON checks that serialize a .NET value: `HasValue`, `DoesNotHaveValue`, `IsEquivalentTo` on a `JsonDocument`,
  `IsJsonSerializable<T>`. Under NativeAOT, compare with JSON text (`Is(json)`, `IsJsonEquivalentTo(json)`).
- Checks that read the members of a `Type` known at run time: `HasProperty`, `HasMethod` and their negations,
  `AreImmutable`, `AreMutable`, `HaveDependencyOn`, the assembly type selectors (`Types()`, `Classes()`, ...), and the
  member checks that take a member name as a string (`HasMember("Name")`).

The packages are strong-named, except `Catchy.Reqnroll`, whose plugin SDK dependency is not.

## Moving tests from FluentAssertions or Shouldly

Analyzer CATCHY004 (severity Info) marks FluentAssertions, AwesomeAssertions and Shouldly statements that map call for
call to Catchy. Its code fix rewrites the statement, awaits it, turns a `void` test method into `async Task` and adds
`using Catchy;` and `using static Catchy.StatelessAlias;` when they are missing. An entry already in scope (`Assert` or
`Check` from a Catchy `using static`) is kept. To apply it to a whole project from the command line:

```powershell
dotnet format analyzers --diagnostics CATCHY004 --severity info
```

```csharp
// before
[Fact]
public void Totals()
{
    order.Lines.Should().HaveCount(2).And.Contain(line);
    order.Total.ShouldBe(42.5, 0.01, "tax included");
    act.Should().Throw<InvalidOperationException>();
}

// after
[Fact]
public async Task Totals()
{
    await Check.That(order.Lines).HasCountOf(2).And().Contains(line);
    await Check.That(order.Total).IsCloseTo(42.5, 0.01).Because("tax included");
    await Check.That(() => { act(); return Task.CompletedTask; }).Throws<InvalidOperationException>();
}
```

| FluentAssertions / AwesomeAssertions | Shouldly | Catchy |
| --- | --- | --- |
| `Be`, `NotBe` | `ShouldBe`, `ShouldNotBe` | `Is`, `IsNot` (`IsSequenceEqualTo` for a sequence with `ShouldBe`) |
| `BeNull`, `NotBeNull` | `ShouldBeNull`, `ShouldNotBeNull` | `IsNull`, `IsNotNull` |
| `BeTrue`, `BeFalse` | `ShouldBeTrue`, `ShouldBeFalse` | `IsTrue`, `IsFalse` |
| `BeEquivalentTo`, `NotBeEquivalentTo` | `ShouldBeEquivalentTo` | `IsEquivalentTo`, `IsNotEquivalentTo` |
| `BeSameAs`, `NotBeSameAs` | `ShouldBeSameAs`, `ShouldNotBeSameAs` | `IsSameReferenceAs`, `IsNotSameReferenceAs` |
| `BeEmpty`, `NotBeEmpty`, `BeNullOrEmpty`, `BeNullOrWhiteSpace` and their negations | the `Should` forms | `IsEmpty`, `IsNotEmpty`, `IsNullOrEmpty`, `IsNullOrWhiteSpace` and their negations |
| `Contain`, `NotContain` | `ShouldContain`, `ShouldNotContain` | `Contains`, `DoesNotContain` (`ContainsAll` for `Contain(IEnumerable<T>)`) |
| `StartWith`, `EndWith` and their negations | the `Should` forms | `StartsWith`, `EndsWith`, `DoesNotStartWith`, `DoesNotEndWith` |
| `HaveLength`, `MatchRegex` | `ShouldMatch` | `HasLength`, `Matches` |
| `HaveCount`, `ContainSingle()` | `ShouldHaveSingleItem()` | `HasCountOf(n)`, `HasCountOf(1)` |
| `Equal(IEnumerable<T>)` | | `IsSequenceEqualTo` |
| `BeInAscendingOrder()`, `BeInDescendingOrder()`, `OnlyHaveUniqueItems()` | `ShouldBeInOrder()`, `ShouldBeUnique()` | `IsInAscendingOrder`, `IsInDescendingOrder`, `HasDistinctItems` |
| `BeGreaterThan`, `BeLessThan`, `BeGreaterThanOrEqualTo`, `BeLessThanOrEqualTo`, `BePositive`, `BeNegative` | the `Should` forms | `IsGreaterThan`, `IsLessThan`, `IsGreaterThanOrEqualTo`, `IsLessThanOrEqualTo`, `IsPositive`, `IsNegative` |
| `BeApproximately(expected, precision)` | `ShouldBe(expected, tolerance)` | `IsCloseTo(expected, tolerance)` |
| `Throw<T>()`, `ThrowAsync<T>()`, `NotThrow()`, `NotThrowAsync()` | `ShouldThrow<T>()`, `Should.Throw<T>(...)`, the async and `Not` forms | `Throws<T>()`, `DoesNotThrow()` |

What the rewrite does beyond renaming:

- `.And.` becomes `.And()`. A `because` or `customMessage` argument becomes a trailing `.Because(...)`.
- Shouldly's string `ShouldContain`, `ShouldStartWith` and `ShouldEndWith` ignore case by default, so the rewrite adds
  `.IgnoringCase()`.
- A synchronous `Action` or `Func<T>` becomes a `Func<Task>`, because Catchy's exception assertions take one. Over a
  `Func<Task<T>>` or a `Task<T>`, `Throw<TException>()` becomes `Throws<T, TException>()`.
- The `using` directives of the other library are left in place.

A statement is not reported when any part of it has no one-to-one counterpart: an options lambda
(`BeEquivalentTo(x, o => ...)`), `becauseArgs`, a comparer, an `OccurrenceConstraint`, Shouldly's `Case` or `ignoreOrder`
arguments, a message given as a `Func<string>`, a predicate (`ContainSingle(x => ...)`), `params` values
(`Equal(1, 2, 3)`), or a continuation such as `.Which`, `.Subject` or `.WithMessage(...)`. Statements in a method that
cannot become async (a property, a non-test `void` method, a synchronous lambda) are not reported either. When the
rewritten statement does not compile, for example because Catchy has no such assertion for that type, the fix leaves the
statement as it was.

## Practical Notes

- Use this guide as the canonical behavior reference for current source.
- Keep examples aligned with existing APIs in `src/` and integration packages.
- Keep primary docs current-state and remove migration/history sections.

## Related docs

- [readme.md](readme.md)
- [ARCHITECTURE.md](maintainers/ARCHITECTURE.md)
- [SourceGenerator_Architecture.md](maintainers/SourceGenerator_Architecture.md)
- [agentic-observability.md](agentic-observability.md)
- [repository-structure.md](maintainers/repository-structure.md)

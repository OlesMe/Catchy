# Catchy.Analyzers

Roslyn analyzers for Catchy. They ship inside the `Catchy` package and are active in every project that references it.

| ID | Severity | Description |
|----|----------|-------------|
| CATCHY001 | Warning | Assertion chain not awaited: the chain only builds a pipeline, so without `await` no assertion runs. Also reported for a chain that is the body of a lambda returning nothing, such as `items.ForEach(x => Assert.That(x).Is(1))`. Has a code fix that adds `await`, except in such a lambda. |
| CATCHY002 | Warning | Ambient soft assertion in detached async code (`Task.Run`, `Parallel.ForEach`): use an explicit soft asserter instance there. |
| CATCHY003 | Warning | An `IAsyncEnumerable<T>` passed to `That(...)` as it is starts the object chain over the sequence object. Has a code fix that reads the items first, `That(await sequence.ToListAsync())`, where a `ToListAsync` is available and the code is in an async function. |
| CATCHY004 | Info | A FluentAssertions, AwesomeAssertions or Shouldly statement that maps call for call to Catchy. Has a code fix (also for a whole document, project or solution) that rewrites it, awaits it and makes a `void` test method `async Task`; see "Moving tests from FluentAssertions or Shouldly" in the usage guide. |

The assembly also holds a source generator: it registers, at compile time, the members deep equality compares and
failure messages show, for the types of the values passed to `That(...)`, `IsEquivalentTo`, `ContainsEquivalentOf`,
`IsDeepCloneOf` and `DeepEqualRule.For` (see "NativeAOT and trimming" in the usage guide).

```csharp
// warning CATCHY001: no assertion runs
Assert.That(value).IsNotNull();

await Assert.That(value).IsNotNull();
```

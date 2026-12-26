# Catchy.Analyzers

Roslyn analyzers for Catchy. They ship inside the `Catchy` package and are active in every project that references it.

| ID | Severity | Description |
|----|----------|-------------|
| CATCHY001 | Warning | Assertion chain not awaited: the chain only builds a pipeline, so without `await` no assertion runs. Has a code fix that adds `await`. |
| CATCHY002 | Warning | Ambient soft assertion in detached async code (`Task.Run`, `Parallel.ForEach`): use an explicit soft asserter instance there. |
| CATCHY003 | Warning | An `IAsyncEnumerable<T>` passed to `That(...)` as it is starts the object chain over the sequence object. Has a code fix that passes a function, `That(() => sequence)`, which starts collection assertions over its items. |

```csharp
// warning CATCHY001: no assertion runs
Assert.That(value).IsNotNull();

await Assert.That(value).IsNotNull();
```

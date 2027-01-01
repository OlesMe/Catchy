# Contributing

Thank you for contributing to Catchy.Assertions.

## Start points

- Documentation entry: [docs/readme.md](docs/readme.md)
- Usage guide: [docs/USAGE_GUIDE.md](docs/USAGE_GUIDE.md)
- Architecture: [docs/maintainers/ARCHITECTURE.md](docs/maintainers/ARCHITECTURE.md)
- Source generation architecture: [docs/maintainers/SourceGenerator_Architecture.md](docs/maintainers/SourceGenerator_Architecture.md)
- Extensibility guide: [docs/extensibility-guide.md](docs/extensibility-guide.md)
- Integration package tutorial: [docs/maintainers/integration-extension-tutorial.md](docs/maintainers/integration-extension-tutorial.md)
- Quality gates: [docs/maintainers/quality-gates.md](docs/maintainers/quality-gates.md)
- Versioning policy: [docs/versioning-policy.md](docs/versioning-policy.md)
- AI instructions policy: [docs/maintainers/ai-instructions-policy.md](docs/maintainers/ai-instructions-policy.md)
- SonarLint adoption: [docs/maintainers/sonarlint-adoption.md](docs/maintainers/sonarlint-adoption.md)

## Contribution workflow

1. Open or pick an issue.
2. Implement minimal scoped change.
3. Update canonical docs when behavior changes.
4. Ensure quality gates pass.
5. Open PR with checklist completed.

## Issues

An issue starts from a form: **Bug**, **Feature** or **Integration Package Proposal**. The form is all that is
needed from outside; the rest is set by the owner.

| Field | Rule |
| --- | --- |
| Title | What will be true when it is done, or what is wrong. |
| Type | Always: `Bug`, `Feature` or `Task`. |
| Priority | Always one label: `priority: high`, `medium` or `low`. `critical` is for a published package that is broken. |
| Area | Always one label: `area: assertions`, `area: integrations`, `area: analyzers`, `area: build`, `area: docs`. |
| `decision` | A label on what waits for an answer of the owner. It goes away with the answer. |
| Milestone | The release it is planned for. None means: not planned. |
| Parent, blocked by | The relations of GitHub, and not only a number in the text. |
| Assignee | Set when the work starts. |
| Text | Why, then what is to be done as a list, then what is left open. |
| Closing | By `Closes #N` in the pull request. "Not planned" has its reason in a comment. |

Dates and estimates stay empty.

## Pull requests

Use `.github/pull_request_template.md` and complete relevant sections:

- build/tests,
- packaging,
- NuGet consumption path,
- documentation updates.

## Documentation policy

Canonical docs are current-state only.

When implementation behavior changes, update canonical docs in the same PR:

- `docs/readme.md`
- `docs/USAGE_GUIDE.md`
- `docs/maintainers/ARCHITECTURE.md`
- `docs/maintainers/SourceGenerator_Architecture.md`
- `docs/extensibility-guide.md`
- `docs/maintainers/integration-extension-tutorial.md`
- `docs/maintainers/quality-gates.md`

## Cat Chy QA mindset

![Cat Chy QA checklist](site/cat-chy-checklist-pass-1.png)

Cat Chy catches bugs, not mice: keep validation explicit, and preserve clear pass/fail expectations in tests and docs.

## Build and validation

Recommended minimum local validation:

1. `dotnet build CatchyAssertions.slnx`
2. relevant tests for touched areas
3. pack/build smoke path when package behavior changes

GitHub runs the build, the tests and the runner integrations only for a pull request that is ready for review, and when
the **CI** workflow is started by hand. A draft and a push to `main` run nothing; publishing tests everything again.

## Dependencies of the packages

The version of a dependency in a package is the lowest that its users can have: a project that references an older one gets
NU1605. So `src` is built with the minimums in `Directory.Build.props`. A minimum is the oldest version that

- the code compiles and works with,
- brings no package with a known vulnerability, also not through its own dependencies,
- works after an update: the assembly built with it runs with the newest release.

The newest version is where the work starts, and the minimum follows from the API that the code uses. There is one way
through the code, without a second one for older versions: when a newer API makes the code clearly simpler or gives users
something they notice, the minimum goes up, and those who stay on an older version keep the previous package. Without such
a gain it stays. Never add an upper limit such as `[4.0,5.0)`: it keeps users from a new major version that works.

Before a release with new features, read what the newer versions of the dependencies brought.

The tests run with the versions in the same file. `-p:CatchyDependencies=lowest` takes the minimums in their place and
`newest` the newest releases; the **Dependencies** workflow runs both every week.

## Releasing

Packages are published by the **Publish to NuGet** workflow (Actions → Run workflow), through NuGet Trusted Publishing.

- **What.** `scope` is a dropdown: `all`, `Catchy.ReqnrollPlugin only`, or `listed`, which takes the `packages` field: a
  comma-separated list of groups (the folders under `src/`, e.g. `Catchy.Reqnroll`) and package ids (e.g.
  `Catchy.ReqnrollPlugin`). An in-repo package a picked one depends on stays at its published
  version when its code has not changed since then (compared with the commit NuGet.org records in it; documentation
  does not count): the picked packages are built against that version and depend on it. One that changed, or was never
  published, is published with them.
- **Version.** All packages share one release number, read from NuGet.org only (no tags, no tools): leave `version`
  empty for the next one, the highest version of any package + 1. Packages left out keep their last version. A
  pre-release suffix such as `0.0.5-rev2` is not a way around this: NuGet sorts it *below* `0.0.5`.
- **Adding to a release.** Give an existing number to publish the picked packages that do not have it yet. Packages
  that already have it are skipped, and the run stops if their code differs from the commit that version was built
  from. A number below the current release is refused.
- **A failed run.** Nothing is pushed before the build, the gate tests and the NuGet smoke pass, so such a failure takes
  no number. If pushing fails half-way, run again with that version and the same packages.
- **GitHub Release.** After publishing, the run creates the GitHub Release `vX.Y.Z` with the packages it pushed and the
  changes since the previous release, or appends the packages when they join an existing release. It is a page for
  people; nothing reads it or its tag back. Creating a release by hand does not publish anything.

## Local quality hooks (Husky.NET)

Repository includes Husky.NET local hook tasks:

- `pre-commit`: markdown lint + fast solution build
- `pre-push`: targeted core and source-generator test suites

Useful commands:

1. `dotnet tool restore`
2. `dotnet husky install`
3. `dotnet husky run --group pre-commit`
4. `dotnet husky run --group pre-push`

Manual local gate runner (same core checks as hooks):

- `powershell -ExecutionPolicy Bypass -File ./scripts/quality-local.ps1`
- optional flags: `-SkipBuild`, `-SkipTests`, `-SkipMarkdown`

Runner integrations (xUnit v3, TUnit, NUnit, MSTest, Reqnroll), after a Release build; CI and publishing run the same:

- `pwsh ./scripts/test-integrations.ps1`

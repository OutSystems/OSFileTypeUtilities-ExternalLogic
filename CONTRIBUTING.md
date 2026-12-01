# Contributing to OSFileUtilities-ExternalLogic

This is an OutSystems Developer Cloud (ODC) external logic library. The code that ships is a single
small C# assembly; most of the repository is the three layers of tests that keep it honest. See
[README.md](./README.md) for what the library does and the platform constraints that shape it.

## Development Setup

Requires the **.NET 10 SDK**. Nothing else: no local ODC install, no container, no Chromium.

```bash
git clone https://github.com/OutSystems/OSFileUtilities-ExternalLogic.git
dotnet restore src/OSFileUtilities_ExternalLogic.sln
dotnet build src/OSFileUtilities_ExternalLogic.sln
```

The solution `src/OSFileUtilities_ExternalLogic.sln` holds five projects: the library, the shared
`Test.Helpers` fakes, and the `UnitTests`, `IntegrationTests` and `E2ETests` projects.

The library exposes its internals to the three test-facing assemblies through
`InternalsVisibleTo` entries in `OSFileUtilities_ExternalLogic.csproj`. Add an entry there if you
introduce a new test project, otherwise internal types will not be visible to it.

## Development Workflow

Work on a branch off `main`, prefixed with the kind of change (`feat/`, `fix/`, `chore/`,
`docs/`), and open a pull request against `main`. Write commit messages and PR titles in the
imperative mood, describing the change rather than the files touched.

Before opening a pull request, run the unit and integration tests locally. CI runs the same steps,
so a failure there is a round trip you can avoid.

## Building and Testing

| Command | Description |
|---|---|
| `dotnet build src/OSFileUtilities_ExternalLogic.sln` | Build every project |
| `dotnet test src/OSFileUtilities_ExternalLogic.UnitTests` | Fast tests against in-memory storage |
| `dotnet test src/OSFileUtilities_ExternalLogic.IntegrationTests` | 64 MB streaming tests against temp-file storage |
| `dotnet test src/OSFileUtilities_ExternalLogic.E2ETests` | Smoke tests against a live tenant; skip when unconfigured |
| `./generate_upload_package.ps1` | Produce `OSFileUtilities_ExternalLogic.zip` for upload to the ODC Portal |

`.github/workflows/build.yml` runs restore, Release build, unit tests, integration tests and
publish on every push and pull request to `main`. The E2E tests are deliberately excluded from pull
request validation because they need a live ODC tenant.

### The three test layers

Each layer exists for a specific reason; put a new test in the layer that matches its reason.

- **Unit tests** cover every action and helper against `InMemoryFileStorage`, with small content and
  Moq for interaction assertions (for example, that hashing never calls `ReadFileAsync`).
- **Integration tests** run the same actions against `TempFileFileStorage` with 64 MB of content.
  The fixture lives on disk rather than in memory so that an allocation assertion can distinguish
  the fake from the code under test. These tests are what prove streaming and bounded allocation.
- **E2E tests** are the only layer that touches real cloud storage. The S3 and SeaweedFS
  `IFileStorage` implementations are not published on NuGet, and `FileStorage.GetInstance()`
  resolves a loader that the External Library Worker generates during an ODC build, so real storage
  cannot be exercised locally at all. These tests call a published ODC app over REST and skip
  themselves when no tenant is configured.

### Configuring the E2E tests

Copy `src/OSFileUtilities_ExternalLogic.E2ETests/appsettings.template.json` to `appsettings.json`
and fill it in, or set the `Tenant__BaseUrl` and `Tenant__ApiKey` environment variables.

`appsettings.json`, `appsettings.Development.json` and `appsettings.local.json` are gitignored.
**Never commit real tenant credentials.** If you add another settings file, add it to `.gitignore`
in the same commit.

## Code Standards

There is no analyser config in the repository; these are the conventions the existing code follows.

- Four-space indentation. Opening brace on the same line as the declaration.
- Block-scoped namespaces in the library; file-scoped namespaces in the test projects.
- Nullable reference types are enabled in every project. Do not suppress warnings; fix the types.
- Only `IOSFileUtilities_ExternalLogic` and its implementation are `public`. Everything else is
  `internal`, including all helpers under `Hashing/`, `Conversion/` and `Utils/`.
- XML doc comments on public members and on non-obvious internal helpers. The library sets
  `GenerateDocumentationFile`, so a missing comment on a public member is a build warning.
- Comments explain *why*, not *what* — why storage is resolved lazily, why the timeout is 80 s and
  not 95 s, why the integration fixture is written to disk. Do not narrate the code.
- Validate arguments first (`ArgumentNullException.ThrowIfNull`), then enforce payload limits, and
  only then perform I/O. Throw exceptions whose message tells an OutSystems developer what to do
  differently.

### Test conventions

xUnit v3, with Moq in the unit tests. Test method names follow
`Method_Condition_ExpectedResult`. Every test is laid out with explicit `// Arrange`, `// Act` and
`// Assert` comments, collapsed to `// Arrange + Act` or `// Arrange + Act + Assert` when the
phases genuinely coincide. This layout is mandatory in this repository.

Integration tests use `[IntegrationFact]` and E2E tests use `[E2EFact]`; both set a 95 s timeout to
mirror the ODC execution limit.

## Adding a New Server Action

1. Add the method to `IOSFileUtilities_ExternalLogic` with `[OSAction]` and `[OSParameter]`
   attributes, including descriptions — they become the documentation shown in ODC Studio.
2. Implement it in `OSFileUtilities_ExternalLogic.cs`. Enforce payload limits with `PayloadLimits`
   before any I/O, and wrap the asynchronous work in `ExecutionLimits.Run` so it fails with a clear
   `TimeoutException` instead of being killed by the platform.
3. Add unit tests for the action, and integration tests wherever size or streaming behaviour
   matters.
4. Rebuild the ZIP with `./generate_upload_package.ps1` and upload it to a tenant to confirm the
   action surfaces correctly in ODC Studio.

The `[OSInterface]` `Name` is validated when the library is published, never at build time: letters,
numbers and underscores only (`OS-ELG-MODL-05021`), at most 50 characters (`05019`), no leading
number (`05020`) or underscore (`05022`). A spaced or hyphenated name compiles cleanly and is then
rejected on upload.

Renaming the `[OSInterface]` `Name`, or the name of any action, parameter or structure, is a
**breaking change** for consuming ODC apps: their references resolve by name. The SDK's
`OriginalName` properties exist so a rename need not break those references. On actions, parameters
and structures they take the previous bare name and are mandatory — use them instead of renaming in
place.

The library name is the one exception on record. It was renamed from `OutSystems_File_Type_Utilities`
to `OutSystemsFileTypeUtilities` with `OriginalName` deliberately unset: at `[OSInterface]` level the
SDK describes the value as the previous namespace plus the previous library name, nothing local can
verify that, and a wrong value fails silently at publish instead of failing the upload. Do not add
one without reading [Current Phase Constraints](./ARCHITECTURE.md#current-phase-constraints) first.

## Pull Request Process

Open the pull request against `main` and describe what changed and why. Note in the description
whether E2E tests were run against a tenant, since CI cannot run them. All CI steps must pass
before merge.

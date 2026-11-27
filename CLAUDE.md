# CLAUDE.md

An OutSystems Developer Cloud (ODC) **external logic library**: a C# class library on .NET 10, zipped
by `./generate_upload_package.ps1`, uploaded to the ODC Portal, and executed by ODC on AWS Lambda,
where its 7 public methods become OutSystems Server Actions.

See [ARCHITECTURE.md](./ARCHITECTURE.md) for the boundary diagram, the ODC File Storage SDK
integration and tenets T1–T5 (one public type, injected storage, limits before I/O, streamed content,
SDK types confined to the implementation class). See [CONTRIBUTING.md](./CONTRIBUTING.md) for setup,
the three test layers, code and test conventions, and the PR process. [README.md](./README.md) has
the action table and the repository structure.

## Command quick reference

| Command | Purpose |
|---|---|
| `dotnet build src/OSFileUtilities_ExternalLogic.sln` | Build all five projects |
| `dotnet test src/OSFileUtilities_ExternalLogic.UnitTests` | Fast tests, in-memory storage |
| `dotnet test src/OSFileUtilities_ExternalLogic.IntegrationTests` | 64 MB streaming and allocation tests |
| `./generate_upload_package.ps1` | Produce the ZIP for the ODC Portal |

E2E tests need a live tenant and skip otherwise — see [CONTRIBUTING.md](./CONTRIBUTING.md#configuring-the-e2e-tests).

## Terminology

- **File** — ODC data type whose content lives in cloud storage; a value is a reference (key +
  version + size + content type), never inline content.
- **External Library Worker** — ODC build-time component that reflects over the public surface to
  generate Server Actions, and generates the loader that `FileStorage.GetInstance()` resolves.

## Constraints on any code you add

- **Exactly one public interface and one public class.** `IOSFileUtilities_ExternalLogic`
  (`[OSInterface]`) and `OSFileUtilities_ExternalLogic`; everything else is `internal`. Adding a
  second public type breaks the ODC upload.
- **Storage is unreachable locally, by design.** `FileStorage.GetInstance()` resolves a loader
  generated at ODC build time and the concrete implementations (`...FileStorage.S3`,
  `...FileStorage.SeaweedFS`) are not on NuGet, so no local configuration can reach real storage.
  Storage is held in a `Lazy<IFileStorage>` and an `internal` constructor injects an `IFileStorage`
  for tests. Never make the public parameterless constructor touch storage eagerly —
  `ConstructionTests.Constructor_WithoutArguments_DoesNotResolveFileStorage` guards this.
- **Payload ceiling** (~5.5 MiB): check with `Utils/PayloadLimits.cs` *before* any I/O.
- **95 s platform timeout**, guarded at 80 s: wrap async work in `Utils/ExecutionLimits.Run`. The 15 s
  margin covers cold start, which the internal deadline cannot see; do not narrow it.
- **Action signatures cannot be `async`**: bridge with `Utils/ExecutionLimits.Run`, which starts the
  work on the thread pool and blocks. Never block the calling thread directly — that can deadlock.
- **A File may exceed available memory**: stream it (`Hashing/StreamHasher.cs`); never load it into a
  `byte[]`. `FileToBase64` is the one deliberate exception and is size capped twice.
- **A new test project needs its own `InternalsVisibleTo` entry** in
  `OSFileUtilities_ExternalLogic.csproj`, which names `Test.Helpers`, `UnitTests` and
  `IntegrationTests` explicitly. Do not widen visibility instead.
- **Renaming the interface, an action or a parameter is a breaking change** for consuming ODC apps,
  which resolve references by name. Use the SDK's `OriginalName` properties. Note that a parameter's
  ODC name comes from the C# parameter name — `OSParameterAttribute` exposes only `DataType`,
  `Description` and `OriginalName`.
- **Each action mirrors a Binary Data or Security library precedent** and must keep matching it:
  output names, default algorithm and encoding vocabulary are not free choices. See the alignment
  table in [README.md](./README.md). The two deliberate divergences (`FileSize` returning Long
  Integer, `TextToFile` defaulting to UTF-8) are documented in `<remarks>` on the interface — do not
  "fix" them.

## Naming constraint

- The ODC Portal display name is set via `[OSInterface(Name = ...)]` and the External Library Worker
  validates it: letters, numbers and underscores only (`OS-ELG-MODL-05021`), at most 50 characters
  (`05019`), no leading number (`05020`) or underscore (`05022`). A spaced name is rejected at
  publish time, not at build time, so the compiler will not catch a regression here.
- The name is `OutSystemsFileTypeUtilities`. Version 1.0.1 published as
  `OutSystems_File_Type_Utilities`, and the underscores carried into the Forge listing title, where
  they read as a defect; running the words together is the only underscore-free form the validator
  accepts.
- Renaming after apps consume the library requires `OriginalName` set to the previous value, or
  existing references break. It is deliberately **not** set here — at `[OSInterface]` level the SDK
  describes its value as the previous namespace plus the previous library name, nothing local can
  verify that, and a wrong value fails silently at publish. Apps consuming 1.0.1 must re-point.

## Unverified

- Nothing. The `net10.0` build and all tests are verified locally on SDK 10.0.401.

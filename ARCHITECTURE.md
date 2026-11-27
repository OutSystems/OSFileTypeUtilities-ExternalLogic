# OSFileUtilities-ExternalLogic Architecture

> **Repository:** OSFileUtilities-ExternalLogic
> **Runtime Environment:** AWS Lambda, inside ODC's managed infrastructure (published as an ODC external library)
> **Last Updated:** 2026-09-15

## Overview

A C# class library that hashes, compares and converts values of the ODC **File** data type. It is
packaged as `OSFileUtilities_ExternalLogic.zip`, uploaded to the ODC Portal, and executed by ODC as
an external library on AWS Lambda. It is not a service: it has no HTTP surface, no listener and no
configuration of its own — ODC apps invoke it as Server Actions.

For the action surface and platform constraints, see [README.md](./README.md). For build commands,
test layers and code standards, see [CONTRIBUTING.md](./CONTRIBUTING.md).

## Architecture Diagram

```mermaid
graph TB
    %% This repository
    Lib["OSFileUtilities_ExternalLogic<br/>Runs on: AWS Lambda (ODC managed)"]

    %% External boundaries
    App["ODC App / Server Action call<br/>EXTERNAL"]
    Storage["IFileStorage<br/>ODC File Storage SDK<br/>EXTERNAL"]
    S3[("S3 — ODC Cloud<br/>EXTERNAL")]
    Seaweed[("SeaweedFS — Self-Hosted<br/>EXTERNAL")]
    Worker["ODC External Library Worker<br/>build time<br/>EXTERNAL"]

    %% Flows
    App -->|"Server Action invocation<br/>Synchronous"| Lib
    Lib -->|"Read / create File by key+version<br/>Synchronous (async bridged)"| Storage
    Storage -->|"Object get / put<br/>Synchronous"| S3
    Storage -->|"Object get / put<br/>Synchronous"| Seaweed
    Worker -.->|"Generates the loader resolved by<br/>FileStorage.GetInstance()<br/>Build time, not runtime"| Lib

    %% Styling
    classDef thisRepo fill:#80cbc4,stroke:#00796b,stroke-width:3px,color:#000
    classDef external fill:#ef9a9a,stroke:#d32f2f,stroke-width:2px,stroke-dasharray: 5 5,color:#000
    classDef database fill:#ce93d8,stroke:#7b1fa2,stroke-width:2px,color:#000

    class Lib thisRepo
    class App,Storage,Worker external
    class S3,Seaweed database
```

## External Integrations

| External Service | Communication Type | Purpose |
|---|---|---|
| ODC App (Server Action caller) | Sync (in-process invocation by ODC) | The only inbound path; the 7 methods of `IOSFileUtilities_ExternalLogic` |
| ODC File Storage SDK (`IFileStorage`) | Sync (async API bridged by `Utils/ExecutionLimits.Run`) | All File I/O: `ReadFileAsStreamAsync`, `ReadFileAsync`, `CreateFileAsync` |
| S3 (ODC Cloud) | Sync, behind `IFileStorage` | Where File content actually lives on ODC Cloud tenants |
| SeaweedFS (Self-Hosted) | Sync, behind `IFileStorage` | Where File content actually lives on self-hosted tenants |
| ODC External Library Worker | Build time (code generation) | Generates the loader class that `FileStorage.GetInstance()` resolves |

The library has no other runtime dependency: `OSFileUtilities_ExternalLogic.csproj` references only
`OutSystems.ExternalLibraries.SDK` (1.7.0) and `OutSystems.ExternalLibraries.SDK.FileStorage`
(1.0.2). Everything else is the .NET base class library.

Behind `IFileStorage`, content is addressed by **key + version**. An `IOSFile` value is a reference
carrying that address plus size and content type — never inline content. That is why `FileSize`
performs no I/O and why `Compare` can answer without reading anything when both references share a
key and version.

## Architectural Tenets

### T1. Exactly one public type may cross the ODC boundary

`IOSFileUtilities_ExternalLogic` (decorated with `[OSInterface]`) is the contract, and
`OSFileUtilities_ExternalLogic` is the only public class implementing it. Every other type in the
library is `internal`. This matters because the External Library Worker reflects over the public
surface to generate Server Actions: anything accidentally made public becomes part of a contract that
consuming apps depend on and that cannot be changed without breaking them. Test projects reach the
internals through explicit `InternalsVisibleTo` entries rather than by widening visibility.

**Evidence:**
- `src/OSFileUtilities_ExternalLogic/IOSFileUtilities_ExternalLogic.cs` (in `IOSFileUtilities_ExternalLogic`) - `[OSInterface]`, `[OSAction]` and `[OSParameter]` describe the whole boundary
- `src/OSFileUtilities_ExternalLogic/Hashing/`, `Conversion/`, `Utils/` - every type declared `internal`
- `src/OSFileUtilities_ExternalLogic/OSFileUtilities_ExternalLogic.csproj` - three `InternalsVisibleToAttribute` entries instead of public helpers

### T2. File storage must be injected, never resolved eagerly

`FileStorage.GetInstance()` resolves a loader class that the ODC External Library Worker generates at
ODC build time, and the concrete implementations
(`OutSystems.ExternalLibraries.SDK.FileStorage.S3` and `.SeaweedFS`) are not published on NuGet.
Real storage therefore cannot be reached anywhere except inside ODC. Resolution is wrapped in
`Lazy<IFileStorage>` so the type can be constructed off-platform, and an `internal` constructor
accepts an injected `IFileStorage`. This one fact defines the whole test strategy: unit and
integration tests substitute fakes, and only the E2E layer — calling a published ODC app over REST —
touches real storage.

**Evidence:**
- `src/OSFileUtilities_ExternalLogic/OSFileUtilities_ExternalLogic.cs` (in the constructors and the `Storage` property) - `Lazy<IFileStorage>(FileStorage.GetInstance)` plus an `internal` injecting constructor
- `src/OSFileUtilities_ExternalLogic.UnitTests/ConstructionTests.cs` (in `Constructor_WithoutArguments_DoesNotResolveFileStorage`) - guards the laziness explicitly
- `src/OSFileUtilities_ExternalLogic.Test.Helpers/` (`InMemoryFileStorage`, `TempFileFileStorage`) - the substitutes that make off-platform testing possible
- `src/OSFileUtilities_ExternalLogic.E2ETests/FileUtilitiesE2ETests.cs` - reaches the actions over REST against a live tenant

### T3. Platform limits must be enforced before any storage I/O

ODC caps an external logic request or response payload at 5.5 MiB and kills a request at 95 seconds.
Both are checked up front: inbound Binary Data and Text values are size checked before a File is
created, `FileToBase64` rejects an oversized File from its reference metadata before reading, and all
asynchronous work runs under an 80 second deadline that surfaces a `TimeoutException` instead of a
generic platform kill. Failing before I/O keeps Lambda time and storage calls from being spent on
work that cannot possibly return.

The 15 second margin between the two deadlines is deliberate. The platform starts counting when the
app invokes the server action, while the internal deadline starts once the action body runs — after
the Lambda execution environment has booted, the assembly has been loaded and JIT compiled, and the
storage client has resolved. That gap is seconds on a cold start and is not observable from inside
the action, so a margin narrower than the worst cold start would let the platform kill the request
while the internal timer still believed it had time, producing exactly the generic error the deadline
exists to replace. The 15 seconds is a conservative estimate rather than a measurement; it should be
revisited once cold start has been measured on a tenant.

**Evidence:**
- `src/OSFileUtilities_ExternalLogic/Utils/PayloadLimits.cs` (in `EnsureWithinPayloadLimit`/`EnsureBase64Encodable`) - `MaxPayloadBytes` and the 4/3 base64 derivation
- `src/OSFileUtilities_ExternalLogic/OSFileUtilities_ExternalLogic.cs` (in `BinaryDataToFile`, `Base64ToFile`, `TextToFile`, `FileToBase64`) - limit checks precede every `Storage` call
- `src/OSFileUtilities_ExternalLogic/Utils/ExecutionLimits.cs` (in `Run`) - 80 s `CancellationTokenSource` wrapping every action, 15 s below the platform's 95 s
- `src/OSFileUtilities_ExternalLogic/OSFileUtilities_ExternalLogic.cs` (in `Compare`, `FileSize`) - key/version and size short-circuits answer without I/O

### T4. File content must be streamed, never materialised in memory

A File may be far larger than the memory available to the Lambda, so hashing and comparison consume
`ReadFileAsStreamAsync` in fixed 80 KB chunks using `IncrementalHash` and a pooled buffer. The only
action allowed to hold a whole File in a `byte[]` is `FileToBase64`, and only because its output must
fit in a response payload anyway — which is exactly why it is size capped twice (once from the
reference metadata, once from the content actually read).

Because streaming makes the read latency-bound rather than memory-bound, `Compare` hashes its two
files concurrently: a single deadline has to cover both, so reading them one after the other would
halve the file size the action can handle. `Task.WhenAll` joins them, which completes only once both
tasks have finished — faulted included — so neither read can outlive the cancellation token source it
was given.

**Evidence:**
- `src/OSFileUtilities_ExternalLogic/Hashing/StreamHasher.cs` (in `ComputeHashAsync`) - `IncrementalHash` plus `ArrayPool<byte>` with an 81920 byte buffer
- `src/OSFileUtilities_ExternalLogic/OSFileUtilities_ExternalLogic.cs` (in `HashAsync`) - the only read path for hashing is `ReadFileAsStreamAsync`
- `src/OSFileUtilities_ExternalLogic/OSFileUtilities_ExternalLogic.cs` (in `Compare`) - both hashes are started before either is awaited
- `src/OSFileUtilities_ExternalLogic.UnitTests/CompareTests.cs` (in `Compare_TwoFilesToRead_ReadsThemConcurrently`) - a fake storage that holds each read until a second one is in flight
- `src/OSFileUtilities_ExternalLogic.IntegrationTests/LargeFileIntegrationTests.cs` (in `ComputeFileHash_SixtyFourMegabyteFile_AllocatesFarLessThanTheFileSize`) - asserts allocations stay under 8 MB for 64 MB of content

### T5. Only the implementation class may depend on the ODC SDK

`Hashing/`, `Conversion/` and `Utils/` are pure collaborators: they operate on `Stream`, `byte[]`,
`string` and `long`, and none of them references `OutSystems.ExternalLibraries.SDK`. The
implementation class is the single place where `IOSFile` and `IFileStorage` appear, so it owns the
translation between platform types and plain .NET values. This keeps the helpers testable in
isolation and means an SDK change has one blast radius instead of four.

**Evidence:**
- `src/OSFileUtilities_ExternalLogic/` - `using OutSystems.ExternalLibraries.SDK` appears only in `IOSFileUtilities_ExternalLogic.cs` and `OSFileUtilities_ExternalLogic.cs`
- `src/OSFileUtilities_ExternalLogic/Hashing/StreamHasher.cs` (in `ComputeHashAsync`) - takes a `Stream`, not an `IOSFile`
- `src/OSFileUtilities_ExternalLogic/Conversion/TextEncodings.cs` (in `TextEncodingSpec`) - encoding decisions expressed entirely in BCL types
- `src/OSFileUtilities_ExternalLogic/Utils/FileNames.cs` (in `EnsureValid`) - an explicit invalid-character set rather than `Path.GetInvalidFileNameChars()`, so Windows development and the Linux ODC runtime behave identically

## Current Phase Constraints

These are deliberate decisions tied to the current state of the project rather than lasting
architecture.

**The `OriginalName` value is unverified.** The library was renamed from
`OutSystems_File_Type_Utilities` to `OutSystemsFileTypeUtilities`, because the underscores carried
into the public Forge listing title; a spaced name is not an option, since the External Library
Worker accepts only letters, numbers and underscores (`OS-ELG-MODL-05021`).

`OSInterfaceAttribute.OriginalName` would keep apps consuming 1.0.1 resolving after the rename, and
is deliberately not set. The SDK documents its value as the previous namespace followed by the
previous library name — unlike every other `OriginalName`, which takes a bare name — but that
reading is an inference from one sentence. The reference key is generated by the External Library
Worker at publish time, so no local build or test can confirm the format is right, and a wrong value
breaks every consuming app silently rather than failing the upload. A loud break was preferred:
apps consuming 1.0.1 must re-point their reference.

> **Expires when:** the renamed package has been published to a tenant and the External Library
> Worker is confirmed to accept `OutSystemsFileTypeUtilities`.

**The E2E test app is not in this repository.** `src/OSFileUtilities_ExternalLogic.E2ETests/` calls
REST endpoints (`/rest/FileUtilitiesTests/...`) on a published ODC app that wraps the Server Actions.
The app does not exist yet, so the tests skip when no tenant is configured and they are excluded from
pull request validation.

> **Expires when:** the ODC test app is published and its definition or deployment steps are tracked in this repository.

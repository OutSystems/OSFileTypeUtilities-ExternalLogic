# OSFileUtilities-ExternalLogic

An [OutSystems Developer Cloud (ODC)](https://www.outsystems.com/developer-cloud/) external logic
library that hashes, compares and converts values of the ODC **File** data type.

On the ODC Portal and in ODC Studio the library appears as **OutSystems_File_Type_Utilities**. The
underscores are not a style choice: ODC restricts an external library name to letters, numbers and
underscores, and rejects anything else when the library is published.

Tracked by [RDV-1862](https://outsystemsrd.atlassian.net/browse/RDV-1862).

## Why this exists

The *Binaries in Native Cloud Storage* initiative introduced the `File` data type: file content lives
in cloud storage and apps hold a reference to it, so a File never has to be loaded into memory to be
passed around. The File Storage SDK low level design states that OutSystems developers "will be
provided with the capabilities (e.g., Server Actions) to generate the checksum/signature/fingerprint
of a File" — this library provides those capabilities, plus the conversions between `File` and the
data types apps already use.

## Server actions

| Action | Inputs | Output | Notes |
|---|---|---|---|
| `ComputeFileHash` | File, Algorithm | `Hash`: Binary Data | MD5, SHA1, SHA256, SHA384, SHA512 (default). Streams the content, so memory use is constant. |
| `Compare` | File1, File2 | `Equal`: Boolean | Short-circuits on the same key and version, then on differing sizes, and only then hashes both — concurrently, so both fit in one deadline. |
| `BinaryDataToFile` | BinaryData, FileName, ContentType | `File` | Limited by the ODC request payload ceiling. |
| `FileToBase64` | File | `Base64`: Text | Rejects files above ~4.1 MB, because base64 inflates content by 4/3. |
| `Base64ToFile` | Base64, FileName, ContentType | `File` | A `data:...;base64,` prefix is accepted and ignored. |
| `TextToFile` | Text, FileName, ContentType, Encoding | `File` | `unicode`, `utf-8` (default), `utf-16`, `ascii` as in `TextToBinaryData`, plus UTF-8-BOM, UTF-16BE, UTF-32 and ISO-8859-1. |
| `FileSize` | File | `Size`: Long Integer | Reads the size carried by the File reference; performs no I/O. |

When `ContentType` is empty it is inferred from the file extension, falling back to
`application/octet-stream`.

### Alignment with the Binary Data library

Each action mirrors the `File` equivalent of an action apps already use, so the signatures follow
their precedents rather than inventing new conventions:

| This action | Precedent |
|---|---|
| `ComputeFileHash` | `Security.ComputeBinaryHash` — Binary Data output, SHA512 default |
| `Compare` | `BinaryData.Compare` — `Equal` output |
| `FileToBase64` | `BinaryData.BinaryToBase64` |
| `Base64ToFile` | `BinaryData.Base64ToBinary` |
| `TextToFile` | `BinaryData.TextToBinaryData` |
| `FileSize` | `BinaryData.BinaryDataSize` |
| `BinaryDataToFile` | none — new action |

`ComputeFileHash` therefore returns raw digest bytes, not a checksum string: pass the result through
`BinaryDataToHex` for a hex checksum or `BinaryToBase64` for a base64 digest, exactly as with
`ComputeBinaryHash`.

Two divergences are deliberate. `FileSize` returns a **Long Integer** where `BinaryDataSize` returns
an Integer, because an Integer stops at 2 GB and a File exists to carry more than that. And
`TextToFile` defaults to **UTF-8** where `TextToBinaryData` falls back to the system's ANSI code page,
which has no stable meaning on the Linux hosts this library runs on.

There is no `FileToText` or `FileToBinaryData`: both would have to return the whole file as a value
crossing the ODC boundary, so both would be capped at ~5.5 MB — the very limit the File type exists to
escape. `FileToBase64` is the one capped exception, kept for data-URI and third-party-API interop.

## Platform constraints that shape the design

| Constraint | Consequence |
|---|---|
| ~5.5 MB request/response payload | Binary Data and Text values crossing the boundary are size checked before any storage call. Base64 output is capped at 4,325,376 source bytes. |
| 95 s execution timeout | Every action runs under an 80 s deadline and fails with a clear `TimeoutException` instead of being killed by the platform. The 15 s margin covers the cold start that is already spent before the action body runs. |
| External logic actions cannot be `async` | Async storage calls are bridged by `Utils/AsyncUtils.StartAndWait`. |
| A File can be far larger than available memory | Hashing and comparison stream the content in 80 KB chunks; nothing loads a whole File into a `byte[]` except `FileToBase64`, which is size capped. |
| `FileStorage.GetInstance()` needs an ODC build | The storage instance is resolved lazily, so the library can be constructed and tested off-platform. |

## Repository structure

```
src/
├── OSFileUtilities_ExternalLogic.sln
├── OSFileUtilities_ExternalLogic/                  # the library uploaded to ODC
│   ├── IOSFileUtilities_ExternalLogic.cs           # public interface: the 7 server actions
│   ├── OSFileUtilities_ExternalLogic.cs            # implementation (the only public class)
│   ├── Hashing/                                    # algorithm resolution, streaming hasher
│   ├── Conversion/                                 # base64, text encodings, MIME types
│   └── Utils/                                      # async bridge, payload and execution limits
├── OSFileUtilities_ExternalLogic.Test.Helpers/     # IFileStorage fakes shared by the test projects
├── OSFileUtilities_ExternalLogic.UnitTests/        # in-memory storage, small content
├── OSFileUtilities_ExternalLogic.IntegrationTests/ # temp-file storage, 64 MB content
└── OSFileUtilities_ExternalLogic.E2ETests/         # smoke tests against a live ODC tenant
```

See [ARCHITECTURE.md](./ARCHITECTURE.md) for the boundary diagram, how the library reaches ODC file
storage, and the design tenets the code holds to.

## Build and test

Requires the **.NET 10 SDK**.

```bash
dotnet build src/OSFileUtilities_ExternalLogic.sln
```

```bash
dotnet test src/OSFileUtilities_ExternalLogic.UnitTests
```

```bash
dotnet test src/OSFileUtilities_ExternalLogic.IntegrationTests
```

Produce the ZIP to upload to the ODC Portal:

```bash
./generate_upload_package.ps1
```

Tests come in three layers — unit tests against an in-memory storage fake, integration tests over
64 MB of temp-file content, and E2E tests against a live ODC tenant, which are the only layer that
touches real cloud storage and skip when no tenant is configured. See
[CONTRIBUTING.md](./CONTRIBUTING.md) for what each layer covers, why real storage cannot be
exercised locally, and how to configure a tenant.

## Naming

| Layer | Name |
|---|---|
| GitHub repository | `OSFileUtilities-ExternalLogic` |
| Solution, project, assembly, ZIP | `OSFileUtilities_ExternalLogic` |
| ODC Portal / ODC Studio (`[OSInterface(Name = …)]`) | `OutSystems_File_Type_Utilities` |
| Root namespace | `OutSystems.OSFileUtilities_ExternalLogic` |

ODC constrains the last of these. An external library name may contain only letters, numbers and
underscores (`OS-ELG-MODL-05021`), may not exceed 50 characters (`05019`), and may not begin with a
number (`05020`) or an underscore (`05022`). The name is validated when the library is published, not
when the assembly is compiled, so a violation surfaces only on upload. Once apps consume the library,
use `OSInterfaceAttribute.OriginalName` to rename it without breaking their references.

## Known limitations

- `FileSize` cannot verify the size against storage: `IFileMetadata` exposes only user-defined
  metadata, never the size, so the action can only return what the File reference carries.
- `FileToBase64` is capped at roughly 4.1 MB of source content by the ODC response limit, which sits
  awkwardly against a data type whose purpose is large binaries.
- MD5 and SHA1 are offered for interoperability with systems that publish those checksums. They are
  not suitable for security purposes.

## Licence

BSD 3-Clause. See [LICENSE](./LICENSE).

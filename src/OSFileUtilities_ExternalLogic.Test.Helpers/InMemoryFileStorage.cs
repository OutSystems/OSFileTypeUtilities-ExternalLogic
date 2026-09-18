using OutSystems.ExternalLibraries.SDK;
using OutSystems.ExternalLibraries.SDK.FileStorage;

namespace OutSystems.OSFileUtilities_ExternalLogic.Test.Helpers;

/// <summary>
/// An <see cref="IFileStorage"/> that keeps content in memory.
/// </summary>
/// <remarks>
/// The real implementations (<c>...FileStorage.S3</c> and <c>...FileStorage.SeaweedFS</c>) are not
/// published on NuGet and <see cref="FileStorage.GetInstance"/> resolves a loader that only exists
/// after an ODC build, so this fake is the only way to exercise the actions off-platform. Use it for
/// small content; see <see cref="TempFileFileStorage"/> for anything large.
/// </remarks>
public sealed class InMemoryFileStorage : IFileStorage {

    private readonly Dictionary<string, byte[]> contentByKey = new(StringComparer.Ordinal);
    private readonly Dictionary<string, IDictionary<string, string>> userDataByKey = new(StringComparer.Ordinal);

    private int readCount;

    /// <summary>Number of times a read operation was served, so tests can assert on I/O avoidance.</summary>
    /// <remarks>
    /// Counted with <see cref="Interlocked"/> because <c>Compare</c> hashes its two files concurrently,
    /// so two reads can be served at the same time.
    /// </remarks>
    public int ReadCount => Volatile.Read(ref readCount);

    /// <summary>Adds content directly, without going through the create actions.</summary>
    public IOSFile Add(byte[] content, string fileName = "test.bin", string contentType = "application/octet-stream") {
        return Store(fileName, contentType, content, null);
    }

    public Task<IOSFile> CreateFileAsync(string fileName, string contentType, byte[] content,
            IDictionary<string, string>? additionalUserData = null, CancellationToken cancellationToken = default) {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(Store(fileName, contentType, content, additionalUserData));
    }

    public async Task<IOSFile> CreateFileFromStreamAsync(string fileName, string contentType, Stream contentStream,
            IDictionary<string, string>? additionalUserData = null, CancellationToken cancellationToken = default) {
        using var buffer = new MemoryStream();
        await contentStream.CopyToAsync(buffer, cancellationToken);
        return Store(fileName, contentType, buffer.ToArray(), additionalUserData);
    }

    public async Task<IOSFile> CreateFileFromWriterAsync(string fileName, string contentType,
            Func<Stream, CancellationToken, Task> writeAsync,
            IDictionary<string, string>? additionalUserData = null, CancellationToken cancellationToken = default) {
        using var buffer = new MemoryStream();
        await writeAsync(buffer, cancellationToken);
        return Store(fileName, contentType, buffer.ToArray(), additionalUserData);
    }

    public Task<byte[]> ReadFileAsync(IOSFile file, CancellationToken cancellationToken = default) {
        cancellationToken.ThrowIfCancellationRequested();
        Interlocked.Increment(ref readCount);
        return Task.FromResult(Find(file));
    }

    public Task<Stream> ReadFileAsStreamAsync(IOSFile file, CancellationToken cancellationToken = default) {
        cancellationToken.ThrowIfCancellationRequested();
        Interlocked.Increment(ref readCount);
        return Task.FromResult<Stream>(new MemoryStream(Find(file), writable: false));
    }

    public Task<Stream> ReadFileRangeAsync(IOSFile file, long startByte, long endByte,
            CancellationToken cancellationToken = default) {
        cancellationToken.ThrowIfCancellationRequested();
        Interlocked.Increment(ref readCount);

        var content = Find(file);
        var length = (int)Math.Min(endByte - startByte + 1, content.LongLength - startByte);
        return Task.FromResult<Stream>(new MemoryStream(content, (int)startByte, length, writable: false));
    }

    public Task<IFileMetadata> GetFileMetadataAsync(IOSFile file, CancellationToken cancellationToken = default) {
        cancellationToken.ThrowIfCancellationRequested();
        userDataByKey.TryGetValue(file.Key, out var userData);
        return Task.FromResult<IFileMetadata>(new FakeFileMetadata(userData));
    }

    private IOSFile Store(string fileName, string contentType, byte[] content,
            IDictionary<string, string>? additionalUserData) {
        var key = Guid.NewGuid().ToString();
        contentByKey[key] = content;

        var userData = additionalUserData is null
            ? new Dictionary<string, string>(StringComparer.Ordinal)
            : new Dictionary<string, string>(additionalUserData, StringComparer.Ordinal);
        userData[IFileMetadata.Keys.FileName] = fileName;
        userDataByKey[key] = userData;

        return new FakeOSFile {
            Key = key,
            Version = "1",
            ContentType = contentType,
            Size = content.LongLength,
        };
    }

    private byte[] Find(IOSFile file) {
        if (!contentByKey.TryGetValue(file.Key, out var content)) {
            throw new KeyNotFoundException($"No file was stored with the key '{file.Key}'.");
        }

        return content;
    }
}

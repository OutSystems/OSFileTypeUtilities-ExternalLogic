using OutSystems.ExternalLibraries.SDK;
using OutSystems.ExternalLibraries.SDK.FileStorage;

namespace OutSystems.OSFileUtilities_ExternalLogic.Test.Helpers;

/// <summary>
/// An <see cref="IFileStorage"/> that keeps content in temporary files on disk.
/// </summary>
/// <remarks>
/// Integration tests use this instead of <see cref="InMemoryFileStorage"/> so that a multi-megabyte
/// fixture does not sit in managed memory: that would make it impossible to tell whether an
/// allocation came from the fake or from the code under test.
/// </remarks>
public sealed class TempFileFileStorage : IFileStorage, IDisposable {

    private readonly string root = Path.Combine(Path.GetTempPath(), "osfileutilities-tests", Guid.NewGuid().ToString("N"));
    private readonly Dictionary<string, string> pathByKey = new(StringComparer.Ordinal);
    private readonly Dictionary<string, IDictionary<string, string>> userDataByKey = new(StringComparer.Ordinal);

    public TempFileFileStorage() {
        Directory.CreateDirectory(root);
    }

    /// <summary>Stores content produced by <paramref name="write"/>, keeping it out of managed memory.</summary>
    public IOSFile AddFromWriter(string fileName, string contentType, Action<Stream> write) {
        var key = Guid.NewGuid().ToString();
        var path = Path.Combine(root, key);

        using (var target = File.Create(path)) {
            write(target);
        }

        return Register(key, path, fileName, contentType, null);
    }

    public async Task<IOSFile> CreateFileAsync(string fileName, string contentType, byte[] content,
            IDictionary<string, string>? additionalUserData = null, CancellationToken cancellationToken = default) {
        var key = Guid.NewGuid().ToString();
        var path = Path.Combine(root, key);
        await File.WriteAllBytesAsync(path, content, cancellationToken);
        return Register(key, path, fileName, contentType, additionalUserData);
    }

    public async Task<IOSFile> CreateFileFromStreamAsync(string fileName, string contentType, Stream contentStream,
            IDictionary<string, string>? additionalUserData = null, CancellationToken cancellationToken = default) {
        var key = Guid.NewGuid().ToString();
        var path = Path.Combine(root, key);

        await using (var target = File.Create(path)) {
            await contentStream.CopyToAsync(target, cancellationToken);
        }

        return Register(key, path, fileName, contentType, additionalUserData);
    }

    public async Task<IOSFile> CreateFileFromWriterAsync(string fileName, string contentType,
            Func<Stream, CancellationToken, Task> writeAsync,
            IDictionary<string, string>? additionalUserData = null, CancellationToken cancellationToken = default) {
        var key = Guid.NewGuid().ToString();
        var path = Path.Combine(root, key);

        await using (var target = File.Create(path)) {
            await writeAsync(target, cancellationToken);
        }

        return Register(key, path, fileName, contentType, additionalUserData);
    }

    public Task<byte[]> ReadFileAsync(IOSFile file, CancellationToken cancellationToken = default) {
        return File.ReadAllBytesAsync(Find(file), cancellationToken);
    }

    public Task<Stream> ReadFileAsStreamAsync(IOSFile file, CancellationToken cancellationToken = default) {
        cancellationToken.ThrowIfCancellationRequested();
        Stream content = File.OpenRead(Find(file));
        return Task.FromResult(content);
    }

    public Task<Stream> ReadFileRangeAsync(IOSFile file, long startByte, long endByte,
            CancellationToken cancellationToken = default) {
        cancellationToken.ThrowIfCancellationRequested();

        var source = File.OpenRead(Find(file));
        source.Seek(startByte, SeekOrigin.Begin);
        return Task.FromResult<Stream>(source);
    }

    public Task<IFileMetadata> GetFileMetadataAsync(IOSFile file, CancellationToken cancellationToken = default) {
        cancellationToken.ThrowIfCancellationRequested();
        userDataByKey.TryGetValue(file.Key, out var userData);
        return Task.FromResult<IFileMetadata>(new FakeFileMetadata(userData));
    }

    public void Dispose() {
        if (Directory.Exists(root)) {
            Directory.Delete(root, recursive: true);
        }
    }

    private IOSFile Register(string key, string path, string fileName, string contentType,
            IDictionary<string, string>? additionalUserData) {
        pathByKey[key] = path;

        var userData = additionalUserData is null
            ? new Dictionary<string, string>(StringComparer.Ordinal)
            : new Dictionary<string, string>(additionalUserData, StringComparer.Ordinal);
        userData[IFileMetadata.Keys.FileName] = fileName;
        userDataByKey[key] = userData;

        return new FakeOSFile {
            Key = key,
            Version = "1",
            ContentType = contentType,
            Size = new FileInfo(path).Length,
        };
    }

    private string Find(IOSFile file) {
        if (!pathByKey.TryGetValue(file.Key, out var path)) {
            throw new KeyNotFoundException($"No file was stored with the key '{file.Key}'.");
        }

        return path;
    }
}

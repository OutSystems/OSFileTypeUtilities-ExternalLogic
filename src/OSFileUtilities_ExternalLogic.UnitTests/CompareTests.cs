using System.Text;
using Moq;
using OutSystems.ExternalLibraries.SDK;
using OutSystems.ExternalLibraries.SDK.FileStorage;
using OutSystems.OSFileUtilities_ExternalLogic.Test.Helpers;

namespace OutSystems.OSFileUtilities_ExternalLogic.UnitTests;

public class CompareTests {

    [Fact]
    public void Compare_SameContentStoredTwice_ReturnsTrue() {
        // Arrange
        var storage = new InMemoryFileStorage();
        var first = storage.Add(Encoding.ASCII.GetBytes("same content"));
        var second = storage.Add(Encoding.ASCII.GetBytes("same content"));
        var utilities = new OSFileUtilities_ExternalLogic(storage);

        // Act
        var result = utilities.Compare(first, second);

        // Assert
        Assert.True(result);
    }

    [Fact]
    public void Compare_DifferentContentOfEqualLength_ReturnsFalse() {
        // Arrange
        var storage = new InMemoryFileStorage();
        var first = storage.Add(Encoding.ASCII.GetBytes("content A"));
        var second = storage.Add(Encoding.ASCII.GetBytes("content B"));
        var utilities = new OSFileUtilities_ExternalLogic(storage);

        // Act
        var result = utilities.Compare(first, second);

        // Assert
        Assert.False(result);
    }

    [Fact]
    public void Compare_DifferentSizes_ReturnsFalseWithoutReadingEitherFile() {
        // Arrange
        var storage = new InMemoryFileStorage();
        var first = storage.Add(Encoding.ASCII.GetBytes("short"));
        var second = storage.Add(Encoding.ASCII.GetBytes("a much longer content"));
        var utilities = new OSFileUtilities_ExternalLogic(storage);

        // Act
        var result = utilities.Compare(first, second);

        // Assert
        Assert.False(result);
        Assert.Equal(0, storage.ReadCount);
    }

    [Fact]
    public void Compare_SameKeyAndVersion_ReturnsTrueWithoutReadingEitherFile() {
        // Arrange
        var storage = new InMemoryFileStorage();
        var file = storage.Add(Encoding.ASCII.GetBytes("content"));
        var utilities = new OSFileUtilities_ExternalLogic(storage);

        // Act
        var result = utilities.Compare(file, file);

        // Assert
        Assert.True(result);
        Assert.Equal(0, storage.ReadCount);
    }

    [Fact]
    public void Compare_SameKeyButDifferentVersion_ComparesTheContent() {
        // Arrange
        var storage = new InMemoryFileStorage();
        var stored = storage.Add(Encoding.ASCII.GetBytes("content"));
        var otherVersion = new FakeOSFile { Key = stored.Key, Version = "2", Size = stored.Size };
        var utilities = new OSFileUtilities_ExternalLogic(storage);

        // Act
        var result = utilities.Compare(stored, otherVersion);

        // Assert
        Assert.True(result);
        Assert.Equal(2, storage.ReadCount);
    }

    [Fact]
    public void Compare_FilesWithoutKeys_ComparesTheContentInsteadOfAssumingEquality() {
        // Arrange
        var first = new FakeOSFile { Key = string.Empty, Version = string.Empty, Size = 9 };
        var second = new FakeOSFile { Key = string.Empty, Version = string.Empty, Size = 9 };
        var storage = new Mock<IFileStorage>();
        storage
            .Setup(s => s.ReadFileAsStreamAsync(first, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => new MemoryStream(Encoding.ASCII.GetBytes("content A")));
        storage
            .Setup(s => s.ReadFileAsStreamAsync(second, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => new MemoryStream(Encoding.ASCII.GetBytes("content B")));
        var utilities = new OSFileUtilities_ExternalLogic(storage.Object);

        // Act
        var result = utilities.Compare(first, second);

        // Assert
        Assert.False(result);
    }

    [Fact]
    public void Compare_NullFile_Throws() {
        // Arrange
        var storage = new InMemoryFileStorage();
        var file = storage.Add(Encoding.ASCII.GetBytes("content"));
        var utilities = new OSFileUtilities_ExternalLogic(storage);

        // Act + Assert
        Assert.Throws<ArgumentNullException>(() => utilities.Compare(file, null!));
        Assert.Throws<ArgumentNullException>(() => utilities.Compare(null!, file));
    }

    /// <summary>
    /// One deadline has to cover both files, so reading them one after the other would halve the size
    /// this action can handle before it times out.
    /// </summary>
    [Fact]
    public void Compare_TwoFilesToRead_ReadsThemConcurrently() {
        // Arrange
        var inner = new InMemoryFileStorage();
        var first = inner.Add(Encoding.ASCII.GetBytes("same content"));
        var second = inner.Add(Encoding.ASCII.GetBytes("same content"));
        var storage = new OverlapDetectingFileStorage(inner);
        var utilities = new OSFileUtilities_ExternalLogic(storage);

        // Act
        var result = utilities.Compare(first, second);

        // Assert
        Assert.True(result);
        Assert.True(storage.ReadsOverlapped,
            "The second file's read only started after the first had finished, so the two reads now " +
            "share the deadline sequentially instead of running concurrently.");
    }

    /// <summary>
    /// Holds every read until a second one is in flight, so the reads can only complete if the caller
    /// started both before awaiting either. A sequential caller never gets past the first wait and
    /// leaves <see cref="ReadsOverlapped"/> false.
    /// </summary>
    private sealed class OverlapDetectingFileStorage : IFileStorage {

        /// <summary>How long to give a sibling read before concluding the caller is sequential.</summary>
        private static readonly TimeSpan SiblingReadTimeout = TimeSpan.FromSeconds(2);

        private readonly IFileStorage inner;
        private readonly TaskCompletionSource bothReadsInFlight = new(TaskCreationOptions.RunContinuationsAsynchronously);

        private int readsInFlight;

        public OverlapDetectingFileStorage(IFileStorage inner) {
            this.inner = inner;
        }

        /// <summary>True once two reads were observed inside this class at the same time.</summary>
        public bool ReadsOverlapped => bothReadsInFlight.Task.IsCompletedSuccessfully;

        public async Task<Stream> ReadFileAsStreamAsync(IOSFile file, CancellationToken cancellationToken = default) {
            if (Interlocked.Increment(ref readsInFlight) >= 2) {
                bothReadsInFlight.TrySetResult();
            }

            try {
                await bothReadsInFlight.Task.WaitAsync(SiblingReadTimeout, cancellationToken);
            } catch (TimeoutException) {
                // No sibling arrived. Let the read through so the assertion reports the missing overlap
                // instead of the test failing with an exception from this fake.
            } finally {
                Interlocked.Decrement(ref readsInFlight);
            }

            return await inner.ReadFileAsStreamAsync(file, cancellationToken);
        }

        public Task<IOSFile> CreateFileAsync(string fileName, string contentType, byte[] content,
                IDictionary<string, string>? additionalUserData = null, CancellationToken cancellationToken = default) {
            return inner.CreateFileAsync(fileName, contentType, content, additionalUserData, cancellationToken);
        }

        public Task<IOSFile> CreateFileFromStreamAsync(string fileName, string contentType, Stream contentStream,
                IDictionary<string, string>? additionalUserData = null, CancellationToken cancellationToken = default) {
            return inner.CreateFileFromStreamAsync(fileName, contentType, contentStream, additionalUserData, cancellationToken);
        }

        public Task<IOSFile> CreateFileFromWriterAsync(string fileName, string contentType,
                Func<Stream, CancellationToken, Task> writeAsync,
                IDictionary<string, string>? additionalUserData = null, CancellationToken cancellationToken = default) {
            return inner.CreateFileFromWriterAsync(fileName, contentType, writeAsync, additionalUserData, cancellationToken);
        }

        public Task<byte[]> ReadFileAsync(IOSFile file, CancellationToken cancellationToken = default) {
            return inner.ReadFileAsync(file, cancellationToken);
        }

        public Task<Stream> ReadFileRangeAsync(IOSFile file, long startByte, long endByte,
                CancellationToken cancellationToken = default) {
            return inner.ReadFileRangeAsync(file, startByte, endByte, cancellationToken);
        }

        public Task<IFileMetadata> GetFileMetadataAsync(IOSFile file, CancellationToken cancellationToken = default) {
            return inner.GetFileMetadataAsync(file, cancellationToken);
        }
    }
}

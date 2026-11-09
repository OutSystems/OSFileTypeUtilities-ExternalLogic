using System.Security.Cryptography;
using OutSystems.ExternalLibraries.SDK;
using OutSystems.OSFileUtilities_ExternalLogic.Test.Helpers;

namespace OutSystems.OSFileUtilities_ExternalLogic.IntegrationTests;

/// <summary>
/// Exercises the actions against disk backed storage with content far larger than an ODC payload.
/// These tests are what prove the streaming design: a File can legitimately be hundreds of megabytes,
/// and the external logic must never hold one in memory.
/// </summary>
public class LargeFileIntegrationTests : IDisposable {

    private const int ContentSizeInBytes = 64 * 1024 * 1024;
    private const int ChunkSize = 1024 * 1024;

    private readonly TempFileFileStorage storage = new();

    [IntegrationFact]
    public void ComputeFileHash_SixtyFourMegabyteFile_MatchesTheHashOfTheSameContent() {
        // Arrange
        var file = WriteRepeatingContent("large.bin");
        var expected = HashOnDiskContent(file);
        var utilities = new OSFileUtilities_ExternalLogic(storage);

        // Act
        var result = utilities.ComputeFileHash(file);

        // Assert
        Assert.Equal(expected, result);
    }

    [IntegrationFact]
    public void ComputeFileHash_SixtyFourMegabyteFile_AllocatesFarLessThanTheFileSize() {
        // Arrange
        var file = WriteRepeatingContent("large.bin");
        var utilities = new OSFileUtilities_ExternalLogic(storage);
        var before = GC.GetTotalAllocatedBytes(precise: true);

        // Act
        utilities.ComputeFileHash(file);

        // Assert
        var allocated = GC.GetTotalAllocatedBytes(precise: true) - before;
        Assert.True(allocated < 8 * 1024 * 1024,
            $"Hashing a {ContentSizeInBytes} byte file allocated {allocated} bytes, which suggests the " +
            "content is being buffered instead of streamed.");
    }

    [IntegrationFact]
    public void Compare_TwoCopiesOfASixtyFourMegabyteFile_ReturnsTrue() {
        // Arrange
        var first = WriteRepeatingContent("first.bin");
        var second = WriteRepeatingContent("second.bin");
        var utilities = new OSFileUtilities_ExternalLogic(storage);

        // Act
        var result = utilities.Compare(first, second);

        // Assert
        Assert.True(result);
    }

    [IntegrationFact]
    public void Compare_LargeFilesDifferingOnlyInTheLastByte_ReturnsFalse() {
        // Arrange
        var first = WriteRepeatingContent("first.bin");
        var second = storage.AddFromWriter("second.bin", "application/octet-stream", target => {
            WriteRepeatingContent(target);
            target.Seek(-1, SeekOrigin.End);
            target.WriteByte(0xFF);
        });
        var utilities = new OSFileUtilities_ExternalLogic(storage);

        // Act
        var result = utilities.Compare(first, second);

        // Assert
        Assert.False(result);
    }

    [IntegrationFact]
    public void FileToBase64_FileLargerThanAPayload_IsRejectedRatherThanTruncated() {
        // Arrange
        var file = WriteRepeatingContent("large.bin");
        var utilities = new OSFileUtilities_ExternalLogic(storage);

        // Act + Assert
        Assert.Throws<InvalidOperationException>(() => utilities.FileToBase64(file));
    }

    public void Dispose() {
        storage.Dispose();
        GC.SuppressFinalize(this);
    }

    private IOSFile WriteRepeatingContent(string fileName) {
        return storage.AddFromWriter(fileName, "application/octet-stream", WriteRepeatingContent);
    }

    /// <summary>Writes deterministic content one chunk at a time, so the fixture itself stays out of memory.</summary>
    private static void WriteRepeatingContent(Stream target) {
        var chunk = new byte[ChunkSize];
        for (var index = 0; index < chunk.Length; index++) {
            chunk[index] = (byte)(index % 251);
        }

        for (var written = 0; written < ContentSizeInBytes; written += ChunkSize) {
            target.Write(chunk, 0, ChunkSize);
        }
    }

    /// <summary>Hashes the stored content with the same algorithm the action defaults to.</summary>
    private byte[] HashOnDiskContent(IOSFile file) {
        using var content = storage.ReadFileAsStreamAsync(file, TestContext.Current.CancellationToken)
            .GetAwaiter().GetResult();
        return SHA512.HashData(content);
    }
}

using System.Text;
using Moq;
using OutSystems.ExternalLibraries.SDK;
using OutSystems.ExternalLibraries.SDK.FileStorage;
using OutSystems.OSFileUtilities_ExternalLogic.Test.Helpers;

namespace OutSystems.OSFileUtilities_ExternalLogic.UnitTests;

public class ComputeFileHashTests {

    [Fact]
    public void ComputeFileHash_NoAlgorithm_ReturnsSha512Bytes() {
        // Arrange
        var storage = new InMemoryFileStorage();
        var file = storage.Add(Encoding.ASCII.GetBytes("abc"));
        var utilities = new OSFileUtilities_ExternalLogic(storage);

        // Act
        var result = utilities.ComputeFileHash(file);

        // Assert
        Assert.Equal(
            Convert.FromHexString(
                "DDAF35A193617ABACC417349AE20413112E6FA4E89A97EA20A9EEEE64B55D39A" +
                "2192992A274FC1A836BA3C23A3FEEBBD454D4423643CE80E2A9AC94FA54CA49F"),
            result);
    }

    /// <summary>
    /// The action mirrors <c>Security.ComputeBinaryHash</c>, which hands back Binary Data rather than a
    /// hex string. A 64 byte SHA512 digest would be 128 characters if it were ever stringified, so the
    /// length alone tells the two apart.
    /// </summary>
    [Fact]
    public void ComputeFileHash_Always_ReturnsRawDigestBytesRatherThanHexText() {
        // Arrange
        var storage = new InMemoryFileStorage();
        var file = storage.Add(Encoding.ASCII.GetBytes("abc"));
        var utilities = new OSFileUtilities_ExternalLogic(storage);

        // Act
        var result = utilities.ComputeFileHash(file, "SHA512");

        // Assert
        Assert.Equal(64, result.Length);
    }

    [Fact]
    public void ComputeFileHash_ExplicitAlgorithm_UsesThatAlgorithm() {
        // Arrange
        var storage = new InMemoryFileStorage();
        var file = storage.Add(Encoding.ASCII.GetBytes("abc"));
        var utilities = new OSFileUtilities_ExternalLogic(storage);

        // Act
        var result = utilities.ComputeFileHash(file, "MD5");

        // Assert
        Assert.Equal(Convert.FromHexString("900150983CD24FB0D6963F7D28E17F72"), result);
    }

    [Fact]
    public void ComputeFileHash_UnsupportedAlgorithm_ThrowsWithoutReadingTheFile() {
        // Arrange
        var storage = new InMemoryFileStorage();
        var file = storage.Add(Encoding.ASCII.GetBytes("abc"));
        var utilities = new OSFileUtilities_ExternalLogic(storage);

        // Act
        Assert.Throws<ArgumentException>(() => utilities.ComputeFileHash(file, "CRC32"));

        // Assert
        Assert.Equal(0, storage.ReadCount);
    }

    [Fact]
    public void ComputeFileHash_NullFile_Throws() {
        // Arrange
        var utilities = new OSFileUtilities_ExternalLogic(new InMemoryFileStorage());

        // Act + Assert
        Assert.Throws<ArgumentNullException>(() => utilities.ComputeFileHash(null!));
    }

    [Fact]
    public void ComputeFileHash_StreamingStorage_DisposesTheContentStream() {
        // Arrange
        var content = new TrackingStream(Encoding.ASCII.GetBytes("abc"));
        var storage = new Mock<IFileStorage>();
        storage
            .Setup(s => s.ReadFileAsStreamAsync(It.IsAny<IOSFile>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(content);
        var utilities = new OSFileUtilities_ExternalLogic(storage.Object);

        // Act
        utilities.ComputeFileHash(new FakeOSFile { Size = 3 });

        // Assert
        Assert.True(content.WasDisposed);
    }

    [Fact]
    public void ComputeFileHash_Always_ReadsAsAStreamRatherThanIntoAByteArray() {
        // Arrange
        var storage = new Mock<IFileStorage>();
        storage
            .Setup(s => s.ReadFileAsStreamAsync(It.IsAny<IOSFile>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new MemoryStream(Encoding.ASCII.GetBytes("abc")));
        var utilities = new OSFileUtilities_ExternalLogic(storage.Object);

        // Act
        utilities.ComputeFileHash(new FakeOSFile { Size = 3 });

        // Assert
        storage.Verify(s => s.ReadFileAsync(It.IsAny<IOSFile>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    private sealed class TrackingStream(byte[] content) : MemoryStream(content) {

        public bool WasDisposed { get; private set; }

        protected override void Dispose(bool disposing) {
            WasDisposed = true;
            base.Dispose(disposing);
        }
    }
}

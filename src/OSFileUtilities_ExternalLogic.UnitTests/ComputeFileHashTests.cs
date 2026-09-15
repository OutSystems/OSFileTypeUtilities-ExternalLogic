using System.Text;
using Moq;
using OutSystems.ExternalLibraries.SDK;
using OutSystems.ExternalLibraries.SDK.FileStorage;
using OutSystems.OSFileUtilities_ExternalLogic.Test.Helpers;

namespace OutSystems.OSFileUtilities_ExternalLogic.UnitTests;

public class ComputeFileHashTests {

    [Fact]
    public void ComputeFileHash_NoAlgorithm_ReturnsUppercaseSha256Hex() {
        // Arrange
        var storage = new InMemoryFileStorage();
        var file = storage.Add(Encoding.ASCII.GetBytes("abc"));
        var utilities = new OSFileUtilities_ExternalLogic(storage);

        // Act
        var result = utilities.ComputeFileHash(file);

        // Assert
        Assert.Equal("BA7816BF8F01CFEA414140DE5DAE2223B00361A396177A9CB410FF61F20015AD", result);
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
        Assert.Equal("900150983CD24FB0D6963F7D28E17F72", result);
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

using System.Text;
using Moq;
using OutSystems.ExternalLibraries.SDK;
using OutSystems.ExternalLibraries.SDK.FileStorage;
using OutSystems.OSFileUtilities_ExternalLogic.Conversion;
using OutSystems.OSFileUtilities_ExternalLogic.Test.Helpers;
using OutSystems.OSFileUtilities_ExternalLogic.Utils;

namespace OutSystems.OSFileUtilities_ExternalLogic.UnitTests;

public class ConversionActionsTests {

    [Fact]
    public void BinaryDataToFile_ValidContent_StoresItAndReturnsAMatchingFile() {
        // Arrange
        var storage = new InMemoryFileStorage();
        var utilities = new OSFileUtilities_ExternalLogic(storage);
        var content = Encoding.UTF8.GetBytes("hello");

        // Act
        var file = utilities.BinaryDataToFile(content, "greeting.txt");

        // Assert
        Assert.Equal(content.LongLength, file.Size);
        Assert.Equal("text/plain", file.ContentType);
        Assert.Equal("hello", Encoding.UTF8.GetString(Read(storage, file)));
    }

    [Fact]
    public void BinaryDataToFile_ExplicitContentType_KeepsIt() {
        // Arrange
        var utilities = new OSFileUtilities_ExternalLogic(new InMemoryFileStorage());

        // Act
        var file = utilities.BinaryDataToFile([1, 2, 3], "payload.txt", "application/x-custom");

        // Assert
        Assert.Equal("application/x-custom", file.ContentType);
    }

    [Fact]
    public void BinaryDataToFile_EmptyContent_StoresAnEmptyFile() {
        // Arrange
        var utilities = new OSFileUtilities_ExternalLogic(new InMemoryFileStorage());

        // Act
        var file = utilities.BinaryDataToFile([], "empty.bin");

        // Assert
        Assert.Equal(0L, file.Size);
    }

    [Fact]
    public void BinaryDataToFile_ContentAboveThePayloadLimit_ThrowsWithoutStoringAnything() {
        // Arrange
        var storage = new Mock<IFileStorage>();
        var utilities = new OSFileUtilities_ExternalLogic(storage.Object);
        var content = new byte[PayloadLimits.MaxPayloadBytes + 1];

        // Act
        Assert.Throws<ArgumentOutOfRangeException>(() => utilities.BinaryDataToFile(content, "big.bin"));

        // Assert
        storage.VerifyNoOtherCalls();
    }

    [Fact]
    public void BinaryDataToFile_InvalidFileName_ThrowsWithoutStoringAnything() {
        // Arrange
        var storage = new Mock<IFileStorage>();
        var utilities = new OSFileUtilities_ExternalLogic(storage.Object);

        // Act
        Assert.Throws<ArgumentException>(() => utilities.BinaryDataToFile([1], "folder/name.bin"));

        // Assert
        storage.VerifyNoOtherCalls();
    }

    [Fact]
    public void FileToBase64_StoredFile_ReturnsItsBase64Representation() {
        // Arrange
        var storage = new InMemoryFileStorage();
        var file = storage.Add(Encoding.UTF8.GetBytes("hello"));
        var utilities = new OSFileUtilities_ExternalLogic(storage);

        // Act
        var result = utilities.FileToBase64(file);

        // Assert
        Assert.Equal(Convert.ToBase64String(Encoding.UTF8.GetBytes("hello")), result);
    }

    [Fact]
    public void FileToBase64_FileTooLargeToEncode_ThrowsWithoutReadingTheContent() {
        // Arrange
        var storage = new Mock<IFileStorage>();
        var utilities = new OSFileUtilities_ExternalLogic(storage.Object);
        var file = new FakeOSFile { Size = PayloadLimits.MaxBase64SourceBytes + 1 };

        // Act
        Assert.Throws<InvalidOperationException>(() => utilities.FileToBase64(file));

        // Assert
        storage.Verify(s => s.ReadFileAsync(It.IsAny<IOSFile>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void FileToBase64_SizeUnderreportsTheContent_StillRejectsTheOversizedResponse() {
        // Arrange
        var storage = new Mock<IFileStorage>();
        storage
            .Setup(s => s.ReadFileAsync(It.IsAny<IOSFile>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new byte[PayloadLimits.MaxBase64SourceBytes + 1]);
        var utilities = new OSFileUtilities_ExternalLogic(storage.Object);

        // Act + Assert
        Assert.Throws<InvalidOperationException>(() => utilities.FileToBase64(new FakeOSFile { Size = 1 }));
    }

    [Fact]
    public void Base64ToFile_ValidContent_RoundTripsThroughFileToBase64() {
        // Arrange
        var storage = new InMemoryFileStorage();
        var utilities = new OSFileUtilities_ExternalLogic(storage);
        var base64 = Convert.ToBase64String(Encoding.UTF8.GetBytes("round trip"));

        // Act
        var file = utilities.Base64ToFile(base64, "payload.bin");

        // Assert
        Assert.Equal(base64, utilities.FileToBase64(file));
    }

    [Fact]
    public void Base64ToFile_MalformedContent_Throws() {
        // Arrange
        var utilities = new OSFileUtilities_ExternalLogic(new InMemoryFileStorage());

        // Act + Assert
        Assert.Throws<ArgumentException>(() => utilities.Base64ToFile("not base64!!", "payload.bin"));
    }

    [Fact]
    public void TextToFile_DefaultEncoding_StoresUtf8WithoutAByteOrderMark() {
        // Arrange
        var storage = new InMemoryFileStorage();
        var utilities = new OSFileUtilities_ExternalLogic(storage);

        // Act
        var file = utilities.TextToFile("Olá", "note.txt");

        // Assert
        Assert.Equal(Encoding.UTF8.GetBytes("Olá"), Read(storage, file));
        Assert.Equal("text/plain", file.ContentType);
    }

    [Fact]
    public void TextToFile_Utf8BomEncoding_StoresTheByteOrderMark() {
        // Arrange
        var storage = new InMemoryFileStorage();
        var utilities = new OSFileUtilities_ExternalLogic(storage);

        // Act
        var file = utilities.TextToFile("A", "note.txt", encoding: "UTF-8-BOM");

        // Assert
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF, 0x41 }, Read(storage, file));
    }

    [Fact]
    public void TextToFile_EmptyText_StoresAnEmptyFile() {
        // Arrange
        var utilities = new OSFileUtilities_ExternalLogic(new InMemoryFileStorage());

        // Act
        var file = utilities.TextToFile(string.Empty, "note.txt");

        // Assert
        Assert.Equal(0L, file.Size);
    }

    [Fact]
    public void TextToFile_UnsupportedEncoding_ThrowsWithoutStoringAnything() {
        // Arrange
        var storage = new Mock<IFileStorage>();
        var utilities = new OSFileUtilities_ExternalLogic(storage.Object);

        // Act
        Assert.Throws<ArgumentException>(() => utilities.TextToFile("A", "note.txt", encoding: "EBCDIC"));

        // Assert
        storage.VerifyNoOtherCalls();
    }

    [Fact]
    public void TextToFile_TextThatInflatesPastThePayloadLimitWhenEncoded_Throws() {
        // Arrange
        var storage = new Mock<IFileStorage>();
        var utilities = new OSFileUtilities_ExternalLogic(storage.Object);

        // Every character takes 4 bytes in UTF-32, so this passes as text but not as bytes.
        var text = new string('A', (int)(PayloadLimits.MaxPayloadBytes / 2));

        // Act
        Assert.Throws<ArgumentOutOfRangeException>(() => utilities.TextToFile(text, "note.txt", encoding: "UTF-32"));

        // Assert
        storage.VerifyNoOtherCalls();
    }

    [Fact]
    public void TextToFile_NoContentType_InfersItFromTheFileExtension() {
        // Arrange
        var utilities = new OSFileUtilities_ExternalLogic(new InMemoryFileStorage());

        // Act
        var file = utilities.TextToFile("{}", "payload.json");

        // Assert
        Assert.Equal("application/json", file.ContentType);
    }

    [Fact]
    public void TextToFile_UnknownExtension_FallsBackToOctetStream() {
        // Arrange
        var utilities = new OSFileUtilities_ExternalLogic(new InMemoryFileStorage());

        // Act
        var file = utilities.TextToFile("data", "payload.weird");

        // Assert
        Assert.Equal(ContentTypes.Default, file.ContentType);
    }

    private static byte[] Read(InMemoryFileStorage storage, IOSFile file) {
        return storage.ReadFileAsync(file, TestContext.Current.CancellationToken).GetAwaiter().GetResult();
    }
}

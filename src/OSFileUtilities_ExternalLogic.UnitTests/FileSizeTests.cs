using Moq;
using OutSystems.ExternalLibraries.SDK;
using OutSystems.ExternalLibraries.SDK.FileStorage;
using OutSystems.OSFileUtilities_ExternalLogic.Test.Helpers;

namespace OutSystems.OSFileUtilities_ExternalLogic.UnitTests;

public class FileSizeTests {

    [Theory]
    [InlineData(0L)]
    [InlineData(1L)]
    [InlineData(9_223_372_036_854_775_807L)]
    public void FileSize_AnyFile_ReturnsTheSizeCarriedByTheReference(long size) {
        // Arrange
        var utilities = new OSFileUtilities_ExternalLogic(new InMemoryFileStorage());
        var file = new FakeOSFile { Size = size };

        // Act
        var result = utilities.FileSize(file);

        // Assert
        Assert.Equal(size, result);
    }

    [Fact]
    public void FileSize_AnyFile_DoesNotTouchStorage() {
        // Arrange
        var storage = new Mock<IFileStorage>(MockBehavior.Strict);
        var utilities = new OSFileUtilities_ExternalLogic(storage.Object);

        // Act
        utilities.FileSize(new FakeOSFile { Size = 42 });

        // Assert
        storage.VerifyNoOtherCalls();
    }

    [Fact]
    public void FileSize_NullFile_Throws() {
        // Arrange
        var utilities = new OSFileUtilities_ExternalLogic(new InMemoryFileStorage());

        // Act + Assert
        Assert.Throws<ArgumentNullException>(() => utilities.FileSize(null!));
    }
}

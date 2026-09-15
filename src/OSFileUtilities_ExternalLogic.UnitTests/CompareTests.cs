using System.Text;
using Moq;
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
}

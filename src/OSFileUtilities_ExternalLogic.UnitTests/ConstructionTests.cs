using Microsoft.Extensions.Logging.Abstractions;
using OutSystems.ExternalLibraries.SDK.FileStorage;

namespace OutSystems.OSFileUtilities_ExternalLogic.UnitTests;

public class ConstructionTests {

    /// <summary>
    /// The ODC platform instantiates the library through its parameterless constructor. Resolving the
    /// file storage there would throw off-platform, because the loader behind
    /// <c>FileStorage.GetInstance</c> is generated during an ODC build. Keeping the resolution lazy is
    /// what makes every other test in this project possible, so it is worth guarding.
    /// </summary>
    [Fact]
    public void Constructor_WithoutArguments_DoesNotResolveFileStorage() {
        // Arrange + Act
        var utilities = new OSFileUtilities_ExternalLogic();

        // Assert
        Assert.IsType<IOSFileUtilities_ExternalLogic>(utilities, exactMatch: false);
    }

    /// <summary>
    /// The platform injects an <see cref="Microsoft.Extensions.Logging.ILogger"/> into this constructor.
    /// Like the parameterless constructor it must not resolve storage eagerly, or the library becomes
    /// impossible to construct off-platform.
    /// </summary>
    [Fact]
    public void Constructor_WithALogger_DoesNotResolveFileStorage() {
        // Arrange + Act
        var utilities = new OSFileUtilities_ExternalLogic(NullLogger.Instance);

        // Assert
        Assert.IsType<IOSFileUtilities_ExternalLogic>(utilities, exactMatch: false);
    }

    [Fact]
    public void Constructor_WithNullLogger_Throws() {
        // Arrange + Act + Assert
        Assert.Throws<ArgumentNullException>(
            () => new OSFileUtilities_ExternalLogic((Microsoft.Extensions.Logging.ILogger)null!));
    }

    /// <summary>
    /// The cast is required, not stylistic: a bare <c>null</c> is ambiguous between the storage and
    /// logger constructors now that both exist.
    /// </summary>
    [Fact]
    public void Constructor_WithNullStorage_Throws() {
        // Arrange + Act + Assert
        Assert.Throws<ArgumentNullException>(() => new OSFileUtilities_ExternalLogic((IFileStorage)null!));
    }
}

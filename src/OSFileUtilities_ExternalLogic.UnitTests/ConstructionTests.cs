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

    [Fact]
    public void Constructor_WithNullStorage_Throws() {
        // Arrange + Act + Assert
        Assert.Throws<ArgumentNullException>(() => new OSFileUtilities_ExternalLogic(null!));
    }
}

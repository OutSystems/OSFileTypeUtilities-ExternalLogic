using OutSystems.OSFileUtilities_ExternalLogic.Conversion;

namespace OutSystems.OSFileUtilities_ExternalLogic.UnitTests;

public class ContentTypesTests {

    [Fact]
    public void ResolveOrInfer_ExplicitContentType_KeepsTheCallerValue() {
        // Arrange + Act
        var result = ContentTypes.ResolveOrInfer(" application/vnd.custom ", "report.pdf");

        // Assert
        Assert.Equal("application/vnd.custom", result);
    }

    [Theory]
    [InlineData("notes.txt", "text/plain")]
    [InlineData("data.CSV", "text/csv")]
    [InlineData("payload.json", "application/json")]
    [InlineData("page.htm", "text/html")]
    [InlineData("report.pdf", "application/pdf")]
    [InlineData("photo.JPEG", "image/jpeg")]
    public void ResolveOrInfer_NoContentType_InfersFromTheExtension(string fileName, string expected) {
        // Arrange + Act
        var result = ContentTypes.ResolveOrInfer("", fileName);

        // Assert
        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData("archive.unknown")]
    [InlineData("no-extension")]
    public void ResolveOrInfer_UnknownExtension_FallsBackToOctetStream(string fileName) {
        // Arrange + Act
        var result = ContentTypes.ResolveOrInfer(null, fileName);

        // Assert
        Assert.Equal(ContentTypes.Default, result);
    }
}

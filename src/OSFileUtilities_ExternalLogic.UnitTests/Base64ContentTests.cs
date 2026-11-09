using System.Text;
using OutSystems.OSFileUtilities_ExternalLogic.Conversion;

namespace OutSystems.OSFileUtilities_ExternalLogic.UnitTests;

public class Base64ContentTests {

    [Fact]
    public void Decode_PlainBase64_ReturnsTheOriginalBytes() {
        // Arrange
        var base64 = Convert.ToBase64String(Encoding.UTF8.GetBytes("hello"));

        // Act
        var result = Base64Content.Decode(base64);

        // Assert
        Assert.Equal("hello", Encoding.UTF8.GetString(result));
    }

    [Fact]
    public void Decode_DataUriPrefixedValue_IgnoresTheHeader() {
        // Arrange
        var base64 = "data:text/plain;base64," + Convert.ToBase64String(Encoding.UTF8.GetBytes("hello"));

        // Act
        var result = Base64Content.Decode(base64);

        // Assert
        Assert.Equal("hello", Encoding.UTF8.GetString(result));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Decode_MissingContent_Throws(string? base64) {
        // Arrange + Act + Assert
        Assert.Throws<ArgumentException>(() => Base64Content.Decode(base64));
    }

    [Fact]
    public void Decode_MalformedContent_ThrowsArgumentExceptionInsteadOfFormatException() {
        // Arrange + Act
        var exception = Assert.Throws<ArgumentException>(() => Base64Content.Decode("not base64!!"));

        // Assert
        Assert.IsType<FormatException>(exception.InnerException);
    }
}

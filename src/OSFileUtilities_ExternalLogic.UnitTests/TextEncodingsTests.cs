using System.Text;
using OutSystems.OSFileUtilities_ExternalLogic.Conversion;

namespace OutSystems.OSFileUtilities_ExternalLogic.UnitTests;

public class TextEncodingsTests {

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("UTF-8")]
    [InlineData("utf8")]
    public void Resolve_Utf8OrMissing_EncodesWithoutByteOrderMark(string? encoding) {
        // Arrange
        var spec = TextEncodings.Resolve(encoding);

        // Act
        var result = spec.GetBytes("A");

        // Assert
        Assert.Equal(new byte[] { 0x41 }, result);
    }

    [Fact]
    public void Resolve_Utf8Bom_PrefixesTheByteOrderMark() {
        // Arrange
        var spec = TextEncodings.Resolve("UTF-8-BOM");

        // Act
        var result = spec.GetBytes("A");

        // Assert
        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF, 0x41 }, result);
    }

    [Fact]
    public void Resolve_Utf16_EncodesLittleEndianWithByteOrderMark() {
        // Arrange
        var spec = TextEncodings.Resolve("UTF-16");

        // Act
        var result = spec.GetBytes("A");

        // Assert
        Assert.Equal(new byte[] { 0xFF, 0xFE, 0x41, 0x00 }, result);
    }

    [Fact]
    public void Resolve_Utf16BigEndian_EncodesBigEndianWithByteOrderMark() {
        // Arrange
        var spec = TextEncodings.Resolve("UTF-16BE");

        // Act
        var result = spec.GetBytes("A");

        // Assert
        Assert.Equal(new byte[] { 0xFE, 0xFF, 0x00, 0x41 }, result);
    }

    [Fact]
    public void Resolve_Latin1_EncodesAccentedCharacterAsSingleByte() {
        // Arrange
        var spec = TextEncodings.Resolve("ISO-8859-1");

        // Act
        var result = spec.GetBytes("é");

        // Assert
        Assert.Equal(new byte[] { 0xE9 }, result);
    }

    [Fact]
    public void Resolve_Ascii_ReplacesCharactersOutsideTheRange() {
        // Arrange
        var spec = TextEncodings.Resolve("ASCII");

        // Act
        var result = spec.GetBytes("é");

        // Assert
        Assert.Equal(Encoding.ASCII.GetBytes("é"), result);
    }

    /// <summary>
    /// A developer moving from <c>BinaryData.TextToBinaryData</c> brings that action's four encoding
    /// names with them, so every one of them has to resolve here rather than throw.
    /// </summary>
    [Theory]
    [InlineData("unicode")]
    [InlineData("utf-8")]
    [InlineData("utf-16")]
    [InlineData("ascii")]
    public void Resolve_NameAcceptedByTextToBinaryData_ResolvesWithoutThrowing(string encoding) {
        // Arrange + Act
        var spec = TextEncodings.Resolve(encoding);

        // Assert
        Assert.NotNull(spec.Encoding);
    }

    [Fact]
    public void Resolve_Unicode_MatchesUtf16() {
        // Arrange
        var unicode = TextEncodings.Resolve("unicode");
        var utf16 = TextEncodings.Resolve("UTF-16");

        // Act
        var result = unicode.GetBytes("A");

        // Assert
        Assert.Equal(utf16.GetBytes("A"), result);
    }

    [Fact]
    public void Resolve_Latin1Alias_EncodesTheSameAsIso88591() {
        // Arrange
        var spec = TextEncodings.Resolve("Latin1");

        // Act
        var result = spec.GetBytes("é");

        // Assert
        Assert.Equal(new byte[] { 0xE9 }, result);
    }

    [Fact]
    public void Resolve_UnknownEncoding_ThrowsListingSupportedValues() {
        // Arrange + Act
        var exception = Assert.Throws<ArgumentException>(() => TextEncodings.Resolve("EBCDIC"));

        // Assert
        Assert.Contains(TextEncodings.SupportedNames, exception.Message);
    }
}

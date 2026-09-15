using OutSystems.OSFileUtilities_ExternalLogic.Utils;

namespace OutSystems.OSFileUtilities_ExternalLogic.UnitTests;

public class FileNamesTests {

    [Fact]
    public void EnsureValid_NameWithSurroundingWhitespace_ReturnsTrimmedName() {
        // Arrange + Act
        var result = FileNames.EnsureValid("  report.pdf  ", "fileName");

        // Assert
        Assert.Equal("report.pdf", result);
    }

    [Fact]
    public void EnsureValid_NameWithAnInnerSpace_IsAccepted() {
        // Arrange + Act
        var result = FileNames.EnsureValid("monthly report.pdf", "fileName");

        // Assert
        Assert.Equal("monthly report.pdf", result);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("    ")]
    public void EnsureValid_MissingName_Throws(string? fileName) {
        // Arrange + Act + Assert
        Assert.Throws<ArgumentException>(() => FileNames.EnsureValid(fileName, "fileName"));
    }

    // The same names must be rejected on Windows and on the Linux ODC runtime.
    [Theory]
    [InlineData("folder/report.pdf")]
    [InlineData("folder\\report.pdf")]
    [InlineData("../report.pdf")]
    [InlineData("c:report.pdf")]
    [InlineData("re*port.pdf")]
    [InlineData("re?port.pdf")]
    [InlineData("re\"port.pdf")]
    [InlineData("re<port.pdf")]
    [InlineData("re>port.pdf")]
    [InlineData("re|port.pdf")]
    [InlineData("report\n.pdf")]
    [InlineData("report\t.pdf")]
    [InlineData(".")]
    [InlineData("..")]
    public void EnsureValid_UnsafeName_Throws(string fileName) {
        // Arrange + Act
        var exception = Assert.Throws<ArgumentException>(() => FileNames.EnsureValid(fileName, "fileName"));

        // Assert
        Assert.Equal("fileName", exception.ParamName);
    }
}

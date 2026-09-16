using System.Security.Cryptography;
using OutSystems.OSFileUtilities_ExternalLogic.Hashing;

namespace OutSystems.OSFileUtilities_ExternalLogic.UnitTests;

public class HashAlgorithmsTests {

    [Theory]
    [InlineData("MD5", "MD5")]
    [InlineData("sha1", "SHA1")]
    [InlineData("SHA-1", "SHA1")]
    [InlineData("SHA256", "SHA256")]
    [InlineData("sha-256", "SHA256")]
    [InlineData(" SHA384 ", "SHA384")]
    [InlineData("SHA512", "SHA512")]
    public void Resolve_KnownAlgorithm_ReturnsMatchingAlgorithmName(string algorithm, string expected) {
        // Arrange + Act
        var result = HashAlgorithms.Resolve(algorithm);

        // Assert
        Assert.Equal(expected, result.Name);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Resolve_MissingAlgorithm_DefaultsToSha512(string? algorithm) {
        // Arrange + Act
        var result = HashAlgorithms.Resolve(algorithm);

        // Assert
        Assert.Equal(HashAlgorithmName.SHA512, result);
    }

    /// <summary>
    /// The declared default is what ODC Studio shows as the parameter's default value, so it has to
    /// agree with what <see cref="HashAlgorithms.Resolve"/> actually picks for an empty input.
    /// </summary>
    [Fact]
    public void Resolve_DeclaredDefault_MatchesTheAlgorithmChosenForAnEmptyInput() {
        // Arrange + Act
        var declared = HashAlgorithms.Resolve(HashAlgorithms.Default);

        // Assert
        Assert.Equal(HashAlgorithms.Resolve(null), declared);
    }

    [Fact]
    public void Resolve_UnknownAlgorithm_ThrowsListingSupportedValues() {
        // Arrange + Act
        var exception = Assert.Throws<ArgumentException>(() => HashAlgorithms.Resolve("SHA3"));

        // Assert
        Assert.Contains(HashAlgorithms.SupportedNames, exception.Message);
    }
}

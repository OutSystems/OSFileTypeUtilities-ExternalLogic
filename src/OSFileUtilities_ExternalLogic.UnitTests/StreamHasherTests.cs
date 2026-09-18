using System.Security.Cryptography;
using System.Text;
using OutSystems.OSFileUtilities_ExternalLogic.Hashing;
using OutSystems.OSFileUtilities_ExternalLogic.Utils;

namespace OutSystems.OSFileUtilities_ExternalLogic.UnitTests;

public class StreamHasherTests {

    // Published test vectors for the input "abc".
    [Theory]
    [InlineData("MD5", "900150983CD24FB0D6963F7D28E17F72")]
    [InlineData("SHA1", "A9993E364706816ABA3E25717850C26C9CD0D89D")]
    [InlineData("SHA256", "BA7816BF8F01CFEA414140DE5DAE2223B00361A396177A9CB410FF61F20015AD")]
    [InlineData("SHA384", "CB00753F45A35E8BB5A03D699AC65007272C32AB0EDED1631A8B605A43FF5BED8086072BA1E7CC2358BAECA134C825A7")]
    [InlineData("SHA512", "DDAF35A193617ABACC417349AE20413112E6FA4E89A97EA20A9EEEE64B55D39A2192992A274FC1A836BA3C23A3FEEBBD454D4423643CE80E2A9AC94FA54CA49F")]
    public async Task ComputeHashAsync_KnownVector_ReturnsExpectedBytes(string algorithm, string expected) {
        // Arrange
        using var content = new MemoryStream(Encoding.ASCII.GetBytes("abc"));

        // Act
        var result = await StreamHasher.ComputeHashAsync(content, HashAlgorithms.Resolve(algorithm), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(Convert.FromHexString(expected), result);
    }

    [Fact]
    public async Task ComputeHashAsync_EmptyStream_ReturnsHashOfEmptyInput() {
        // Arrange
        using var content = new MemoryStream([]);

        // Act
        var result = await StreamHasher.ComputeHashAsync(content, HashAlgorithmName.SHA256, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(
            Convert.FromHexString("E3B0C44298FC1C149AFBF4C8996FB92427AE41E4649B934CA495991B7852B855"),
            result);
    }

    [Fact]
    public async Task ComputeHashAsync_ContentLargerThanTheReadBuffer_MatchesSingleShotHash() {
        // Arrange
        var content = new byte[81920 * 3 + 137];
        Random.Shared.NextBytes(content);
        var expected = SHA256.HashData(content);
        using var stream = new MemoryStream(content);

        // Act
        var result = await StreamHasher.ComputeHashAsync(stream, HashAlgorithmName.SHA256, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(expected, result);
    }

    /// <summary>
    /// The count has to be the total across every buffer, not the size of the last read, because it is
    /// what a timeout reports back to the calling app as the progress it made.
    /// </summary>
    [Fact]
    public async Task ComputeHashAsync_WithAProgressCounter_CountsEveryByteItRead() {
        // Arrange
        var content = new byte[(81920 * 2) + 17];
        using var stream = new MemoryStream(content);
        var progress = new ExecutionLimits.ByteCounter();

        // Act
        await StreamHasher.ComputeHashAsync(
            stream, HashAlgorithmName.SHA256, TestContext.Current.CancellationToken, progress);

        // Assert
        Assert.Equal(content.Length, progress.Bytes);
    }

    [Fact]
    public async Task ComputeHashAsync_CancelledToken_Throws() {
        // Arrange
        using var content = new MemoryStream(new byte[1024]);
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        // Act + Assert
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => StreamHasher.ComputeHashAsync(content, HashAlgorithmName.SHA256, cancelled.Token));
    }
}

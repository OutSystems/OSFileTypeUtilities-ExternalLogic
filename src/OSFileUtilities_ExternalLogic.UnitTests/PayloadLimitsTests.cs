using OutSystems.OSFileUtilities_ExternalLogic.Utils;

namespace OutSystems.OSFileUtilities_ExternalLogic.UnitTests;

public class PayloadLimitsTests {

    [Fact]
    public void EnsureWithinPayloadLimit_SizeAtTheLimit_DoesNotThrow() {
        // Arrange + Act + Assert
        PayloadLimits.EnsureWithinPayloadLimit(PayloadLimits.MaxPayloadBytes, "content");
    }

    [Fact]
    public void EnsureWithinPayloadLimit_SizeAboveTheLimit_ThrowsNamingTheParameter() {
        // Arrange + Act
        var exception = Assert.Throws<ArgumentOutOfRangeException>(
            () => PayloadLimits.EnsureWithinPayloadLimit(PayloadLimits.MaxPayloadBytes + 1, "content"));

        // Assert
        Assert.Equal("content", exception.ParamName);
    }

    [Fact]
    public void EnsureBase64Encodable_SizeAtTheLimit_DoesNotThrow() {
        // Arrange + Act + Assert
        PayloadLimits.EnsureBase64Encodable(PayloadLimits.MaxBase64SourceBytes);
    }

    [Fact]
    public void EnsureBase64Encodable_SizeAboveTheLimit_Throws() {
        // Arrange + Act + Assert
        Assert.Throws<InvalidOperationException>(
            () => PayloadLimits.EnsureBase64Encodable(PayloadLimits.MaxBase64SourceBytes + 1));
    }

    [Fact]
    public void MaxBase64SourceBytes_EncodedAtFourThirds_StaysWithinThePayloadLimit() {
        // Arrange + Act
        var encodedLength = (PayloadLimits.MaxBase64SourceBytes + 2) / 3 * 4;

        // Assert
        Assert.True(encodedLength <= PayloadLimits.MaxPayloadBytes,
            $"Base64 of {PayloadLimits.MaxBase64SourceBytes} bytes is {encodedLength} bytes, " +
            $"which exceeds the {PayloadLimits.MaxPayloadBytes} byte limit.");
    }
}

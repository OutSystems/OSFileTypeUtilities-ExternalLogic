using OutSystems.OSFileUtilities_ExternalLogic.Utils;

namespace OutSystems.OSFileUtilities_ExternalLogic.UnitTests;

public class ExecutionLimitsTests {

    /// <summary>
    /// The deadline has to leave room for the part of the platform's budget that is already spent by
    /// the time an action body runs: Lambda cold start, assembly load, JIT and storage client
    /// resolution. None of that is observable from inside the action, so the only protection is a
    /// margin wide enough to cover it.
    /// </summary>
    [Fact]
    public void OperationTimeout_LeavesEnoughOfThePlatformBudgetForAColdStart() {
        // Arrange
        var requiredMargin = TimeSpan.FromSeconds(15);

        // Act
        var margin = ExecutionLimits.PlatformTimeout - ExecutionLimits.OperationTimeout;

        // Assert
        Assert.True(margin >= requiredMargin,
            $"The deadline leaves only {margin.TotalSeconds:F0} seconds of the {ExecutionLimits.PlatformTimeout.TotalSeconds:F0} " +
            "second platform budget for cold start and routing, which this timer cannot observe. The " +
            "platform would kill the request before the TimeoutException could be raised.");
    }

    [Fact]
    public void Run_OperationCompletesWithinTheDeadline_ReturnsItsResult() {
        // Arrange
        var deadline = TimeSpan.FromSeconds(30);

        // Act
        var result = ExecutionLimits.Run(_ => Task.FromResult(42), deadline);

        // Assert
        Assert.Equal(42, result);
    }

    [Fact]
    public void Run_OperationExceedsTheDeadline_ThrowsTimeoutExceptionNamingTheDeadline() {
        // Arrange
        var deadline = TimeSpan.FromMilliseconds(50);

        // Act
        var exception = Assert.Throws<TimeoutException>(() => ExecutionLimits.Run(async cancellationToken => {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return 0;
        }, deadline));

        // Assert
        Assert.Contains("did not complete within", exception.Message);
        Assert.IsAssignableFrom<OperationCanceledException>(exception.InnerException);
    }

    /// <summary>
    /// The exception filter only converts a cancellation that the deadline caused. A cancellation from
    /// anywhere else has to keep its own identity rather than be reported as a timeout.
    /// </summary>
    [Fact]
    public void Run_OperationCancelledForAnotherReason_StaysACancellationRatherThanATimeout() {
        // Arrange
        using var unrelated = new CancellationTokenSource();
        unrelated.Cancel();

        // Act + Assert
        Assert.ThrowsAny<OperationCanceledException>(
            () => ExecutionLimits.Run(_ => Task.FromCanceled<int>(unrelated.Token), TimeSpan.FromSeconds(30)));
    }

    [Fact]
    public void Run_NullOperation_Throws() {
        // Arrange + Act + Assert
        Assert.Throws<ArgumentNullException>(
            () => ExecutionLimits.Run<int>(null!, TimeSpan.FromSeconds(30)));
    }
}

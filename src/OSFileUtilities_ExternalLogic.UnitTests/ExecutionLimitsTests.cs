using Microsoft.Extensions.Logging;
using OutSystems.OSFileUtilities_ExternalLogic.Test.Helpers;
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

    /// <summary>
    /// No deadline is passed, so this runs under <c>OperationTimeout</c> — the one every action uses, and
    /// the one no other test here covers, because they all pass a short deadline to reach the timeout path
    /// without waiting 80 seconds for it.
    /// </summary>
    [Fact]
    public void Run_OperationCompletes_ReturnsItsResult() {
        // Arrange + Act
        var result = ExecutionLimits.Run(_ => Task.FromResult(42));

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
        Assert.Contains("Consider using a smaller file", exception.Message);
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
            () => ExecutionLimits.Run(_ => Task.FromCanceled<int>(unrelated.Token)));
    }

    /// <summary>
    /// A bare deadline reports a file that is genuinely too large for one request and storage that is
    /// responding slowly with the identical message. How many bytes were read before the deadline expired
    /// is what tells the two apart, and the exception is the only channel that reaches the calling app.
    /// </summary>
    [Fact]
    public void Run_DeadlineExpiredAfterReadingSomeContent_ReportsHowFarItGot() {
        // Arrange
        var deadline = TimeSpan.FromMilliseconds(50);
        var progress = new ExecutionLimits.ByteCounter();
        progress.Add(1024);

        // Act
        var exception = Assert.Throws<TimeoutException>(() => ExecutionLimits.Run(async cancellationToken => {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return 0;
        }, deadline, progress));

        // Assert
        Assert.Contains("after reading 1,024 bytes", exception.Message);
        Assert.Contains("Consider using a smaller file", exception.Message);
    }

    /// <summary>
    /// Content that never arrived is not a size problem: a one byte file would have failed the same way,
    /// so recommending a smaller one would send a reader after the wrong cause. "After reading 0 bytes"
    /// would also read as a measurement rather than as the absence of one.
    /// </summary>
    [Fact]
    public void Run_DeadlineExpiredBeforeReadingAnything_DoesNotBlameTheFileSize() {
        // Arrange
        var deadline = TimeSpan.FromMilliseconds(50);
        var progress = new ExecutionLimits.ByteCounter();

        // Act
        var exception = Assert.Throws<TimeoutException>(() => ExecutionLimits.Run(async cancellationToken => {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return 0;
        }, deadline, progress));

        // Assert
        Assert.Contains("did not complete within", exception.Message);
        Assert.Contains("before any content was read", exception.Message);
        Assert.DoesNotContain("after reading", exception.Message);
        Assert.DoesNotContain("smaller file", exception.Message);
    }

    [Fact]
    public void Run_NullOperation_Throws() {
        // Arrange + Act + Assert
        Assert.Throws<ArgumentNullException>(() => ExecutionLimits.Run<int>(null!));
    }

    /// <summary>
    /// An expired deadline is logged as well as thrown. Thrown alone is not enough: a calling app that
    /// catches the exception and shows its own message discards the only copy of the diagnostic, and the
    /// platform log is the copy the app cannot swallow.
    /// </summary>
    [Fact]
    public void Run_DeadlineExpires_LogsTheSameDiagnosticItThrows() {
        // Arrange
        var deadline = TimeSpan.FromMilliseconds(50);
        var progress = new ExecutionLimits.ByteCounter();
        progress.Add(2048);
        var log = new FakeLogger();

        // Act
        var exception = Assert.Throws<TimeoutException>(() => ExecutionLimits.Run(async cancellationToken => {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return 0;
        }, deadline, progress, log));

        // Assert
        var entry = Assert.Single(log.Entries);
        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Equal(exception.Message, entry.Message);
        Assert.Contains("after reading 2,048 bytes", entry.Message);
    }

    /// <summary>
    /// Logging is confined to the failure path. An action that succeeds writes nothing, so enabling the
    /// logger cannot turn normal use into log volume.
    /// </summary>
    [Fact]
    public void Run_OperationCompletesWithinTheDeadline_LogsNothing() {
        // Arrange
        var log = new FakeLogger();

        // Act
        var result = ExecutionLimits.Run(_ => Task.FromResult(7), log: log);

        // Assert
        Assert.Equal(7, result);
        Assert.Empty(log.Entries);
    }
}

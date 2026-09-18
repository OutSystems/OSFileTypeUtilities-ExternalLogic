using System;
using System.Threading;
using System.Threading.Tasks;

namespace OutSystems.OSFileUtilities_ExternalLogic.Utils {

    /// <summary>
    /// Runs the asynchronous work behind each server action under a deadline that expires before the
    /// ODC platform kills the request, so callers get a clear error instead of a generic platform
    /// timeout.
    /// </summary>
    internal static class ExecutionLimits {

        /// <summary>ODC terminates an external logic request at 95 seconds.</summary>
        internal static readonly TimeSpan PlatformTimeout = TimeSpan.FromSeconds(95);

        /// <summary>
        /// Deadline applied to the work inside each action, leaving 15 seconds of the platform budget
        /// unclaimed.
        /// </summary>
        /// <remarks>
        /// The margin is large because the platform's clock and this one do not start together. ODC
        /// starts counting when the app invokes the server action; this timer starts once the action
        /// body runs, which is after the AWS Lambda execution environment has booted, the assembly has
        /// been loaded and JIT compiled, and <c>FileStorage.GetInstance()</c> has resolved. On a cold
        /// start that gap is seconds, and none of it is observable from here: nothing reports how much
        /// of the platform budget is already spent. A margin smaller than the worst cold start lets the
        /// platform kill the request while this timer still believes it has time, replacing the
        /// <see cref="TimeoutException"/> below with the generic platform error it exists to avoid.
        /// 15 seconds is a conservative estimate, not a measurement; see the cold start note in
        /// ARCHITECTURE.md.
        /// </remarks>
        internal static readonly TimeSpan OperationTimeout = TimeSpan.FromSeconds(80);

        /// <summary>Runs <paramref name="operation"/> synchronously, honouring <see cref="OperationTimeout"/>.</summary>
        internal static T Run<T>(Func<CancellationToken, Task<T>> operation) {
            return Run(operation, OperationTimeout);
        }

        /// <summary>
        /// Runs <paramref name="operation"/> synchronously under an explicit deadline. Every action uses
        /// <see cref="OperationTimeout"/>; this overload exists so tests can reach the timeout path
        /// without waiting for it.
        /// </summary>
        internal static T Run<T>(Func<CancellationToken, Task<T>> operation, TimeSpan timeout) {
            ArgumentNullException.ThrowIfNull(operation);

            return AsyncUtils.StartAndWait(async () => {
                using var deadline = new CancellationTokenSource(timeout);
                try {
                    return await operation(deadline.Token).ConfigureAwait(false);
                } catch (OperationCanceledException exception) when (deadline.IsCancellationRequested) {
                    throw new TimeoutException(
                        $"The operation did not complete within {timeout.TotalSeconds:F0} seconds. " +
                        "Consider using a smaller file.",
                        exception);
                }
            });
        }
    }
}

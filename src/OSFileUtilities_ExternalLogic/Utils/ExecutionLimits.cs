using System;
using System.Threading;
using System.Threading.Tasks;

namespace OutSystems.OSFileUtilities_ExternalLogic.Utils {

    /// <summary>
    /// Runs the asynchronous work behind each server action under a deadline that expires slightly
    /// before the ODC platform kills the request, so callers get a clear error instead of a generic
    /// platform timeout.
    /// </summary>
    internal static class ExecutionLimits {

        /// <summary>
        /// ODC terminates an external logic request at 95 seconds. Failing at 90 leaves room to
        /// surface a meaningful message.
        /// </summary>
        internal static readonly TimeSpan OperationTimeout = TimeSpan.FromSeconds(90);

        /// <summary>Runs <paramref name="operation"/> synchronously, honouring <see cref="OperationTimeout"/>.</summary>
        internal static T Run<T>(Func<CancellationToken, Task<T>> operation) {
            ArgumentNullException.ThrowIfNull(operation);

            return AsyncUtils.StartAndWait(async () => {
                using var timeout = new CancellationTokenSource(OperationTimeout);
                try {
                    return await operation(timeout.Token).ConfigureAwait(false);
                } catch (OperationCanceledException exception) when (timeout.IsCancellationRequested) {
                    throw new TimeoutException(
                        $"The operation did not complete within {OperationTimeout.TotalSeconds:F0} seconds. " +
                        "Consider using a smaller file.",
                        exception);
                }
            });
        }
    }
}

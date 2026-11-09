using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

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

        /// <summary>Runs <paramref name="operation"/> synchronously under a deadline.</summary>
        /// <param name="operation">The work to run.</param>
        /// <param name="timeout">
        /// The deadline to apply. Omitted, it is <see cref="OperationTimeout"/>, which is what every
        /// action uses. A caller supplying its own should only ever lower it: raising it past the margin
        /// hands the request back to the platform kill this deadline exists to pre-empt. Tests pass a
        /// short one to reach the timeout path without waiting for it.
        /// </param>
        /// <param name="progress">
        /// Optional counter recording how much of the content was read, used to explain a timeout.
        /// </param>
        /// <param name="log">
        /// Optional platform logger. The exception reaches the calling app, but an app that catches it
        /// and substitutes its own error message discards the only copy of the diagnostic; the platform
        /// log keeps one the app cannot swallow.
        /// </param>
        internal static T Run<T>(Func<CancellationToken, Task<T>> operation, TimeSpan? timeout = null,
                ByteCounter? progress = null, ILogger? log = null) {
            ArgumentNullException.ThrowIfNull(operation);

            // A TimeSpan is not a compile-time constant, so it cannot be the parameter's default. An
            // omitted deadline arrives as null and means OperationTimeout.
            var effectiveTimeout = timeout ?? OperationTimeout;

            // The work starts on the thread pool rather than on this thread. An ODC action signature is
            // synchronous, so something has to block; blocking the same thread the work started on can
            // deadlock, because a continuation that needs that thread waits for a thread that is waiting
            // for it. Starting elsewhere means the thread that waits is never the one the work resumes
            // on. GetResult rather than Result or Wait, so the operation's own exception reaches the
            // calling app instead of an AggregateException wrapping it.
            return Task.Run(async () => {
                using var deadline = new CancellationTokenSource(effectiveTimeout);
                try {
                    return await operation(deadline.Token).ConfigureAwait(false);
                } catch (OperationCanceledException exception) when (deadline.IsCancellationRequested) {
                    var message = DescribeTimeout(effectiveTimeout, progress);

                    // Warning rather than Error: the request failed, but a deadline expiring on an
                    // oversized file is the library working as designed, not a fault in it.
                    log?.LogWarning("{Diagnostic}", message);

                    throw new TimeoutException(message, exception);
                }
            }).GetAwaiter().GetResult();
        }

        /// <summary>
        /// Explains an expired deadline in terms of the progress the work made, because how far it got is
        /// what separates a file that is genuinely too large from content that never arrived — a bare
        /// deadline reports both identically.
        /// </summary>
        private static string DescribeTimeout(TimeSpan timeout, ByteCounter? progress) {
            var seconds = timeout.TotalSeconds.ToString("F0", CultureInfo.InvariantCulture);
            var deadline = $"The operation did not complete within {seconds} seconds";

            // Without a counter there is no progress to report: the callers that omit one read their
            // content in a single call, where size remains the likeliest cause.
            if (progress is null) {
                return $"{deadline}. Consider using a smaller file.";
            }

            var read = progress.Bytes;

            // Nothing arrived, so the size cannot be what the request struggled with — a one byte file
            // would have failed identically, and recommending a smaller one would send a reader the
            // wrong way. Say only what is known: that no content was read.
            if (read == 0) {
                return $"{deadline}, before any content was read, so the size of the file is unlikely " +
                    "to be the cause.";
            }

            return $"{deadline} after reading {read.ToString("N0", CultureInfo.InvariantCulture)} bytes. " +
                "Consider using a smaller file.";
        }

        /// <summary>
        /// Counts the bytes an operation has read, so an expired deadline can say how far it got.
        /// </summary>
        /// <remarks>
        /// Nested here because the timeout message is the only thing it exists to serve. Updates go
        /// through <see cref="Interlocked"/> because <c>Compare</c> hashes its two files concurrently
        /// against a single counter.
        /// </remarks>
        internal sealed class ByteCounter {

            private long bytes;

            /// <summary>Bytes counted so far.</summary>
            internal long Bytes => Volatile.Read(ref bytes);

            /// <summary>
            /// Records one completed read. Adding to a field is all this can do: it is called once per
            /// buffer from the streaming hash loop, hundreds of times for a single file, and anything
            /// heavier would show up in the allocation assertion that proves the content is streamed.
            /// </summary>
            internal void Add(int count) {
                Interlocked.Add(ref bytes, count);
            }
        }
    }
}

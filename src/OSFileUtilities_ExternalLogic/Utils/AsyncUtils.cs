using System;
using System.Threading;
using System.Threading.Tasks;

namespace OutSystems.OSFileUtilities_ExternalLogic.Utils {

    /// <summary>
    /// Bridges asynchronous code to the synchronous signatures that ODC server actions require.
    /// </summary>
    internal static class AsyncUtils {

        /// <summary>Runs async code with the default scheduler and waits for the result.</summary>
        internal static T StartAndWait<T>(Func<Task<T>> @async) {
            var tf = new TaskFactory(CancellationToken.None, TaskCreationOptions.None,
                TaskContinuationOptions.None, TaskScheduler.Default);
            Task<Task<T>> task = tf.StartNew(@async);
            return task.Unwrap().GetAwaiter().GetResult();
        }

        /// <summary>Runs async code with the default scheduler and waits for it to complete.</summary>
        internal static void StartAndWait(Func<Task> @async) {
            var tf = new TaskFactory(CancellationToken.None, TaskCreationOptions.None,
                TaskContinuationOptions.None, TaskScheduler.Default);
            Task<Task> task = tf.StartNew(@async);
            task.Unwrap().GetAwaiter().GetResult();
        }
    }
}

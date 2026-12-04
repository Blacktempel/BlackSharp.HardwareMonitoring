// SPDX-License-Identifier: MPL-2.0

#if NETFRAMEWORK

namespace System.Threading.Tasks
{
    /// <summary>
    /// Provides the task timeout helper used by tests on .NET Framework.
    /// </summary>
    internal static class TaskWaitCompatibilityExtensions
    {
        #region Public

        /// <summary>
        /// Cancels a source and returns after its callbacks have completed.
        /// </summary>
        /// <param name="source">The cancellation source.</param>
        /// <returns>A completed task.</returns>
        public static Task CancelAsync(this CancellationTokenSource source)
        {
            source.Cancel();

            return Task.CompletedTask;
        }

        /// <summary>
        /// Waits for a task to complete within the specified timeout.
        /// </summary>
        /// <param name="task">The task to await.</param>
        /// <param name="timeout">The maximum wait duration.</param>
        /// <returns>A task representing the asynchronous wait.</returns>
        /// <exception cref="TimeoutException">Thrown when the timeout elapses first.</exception>
        public static async Task WaitAsync(this Task task, TimeSpan timeout)
        {
            using var timeoutSource = new CancellationTokenSource();
            var timeoutTask = Task.Delay(timeout, timeoutSource.Token);

            if (task != await Task.WhenAny(task, timeoutTask).ConfigureAwait(false))
            {
                throw new TimeoutException();
            }

            timeoutSource.Cancel();

            await task.ConfigureAwait(false);
        }

        /// <summary>
        /// Waits for a task to complete within the specified timeout.
        /// </summary>
        /// <typeparam name="TResult">The task result type.</typeparam>
        /// <param name="task">The task to await.</param>
        /// <param name="timeout">The maximum wait duration.</param>
        /// <returns>The completed task result.</returns>
        /// <exception cref="TimeoutException">Thrown when the timeout elapses first.</exception>
        public static async Task<TResult> WaitAsync<TResult>(this Task<TResult> task, TimeSpan timeout)
        {
            using var timeoutSource = new CancellationTokenSource();
            var timeoutTask = Task.Delay(timeout, timeoutSource.Token);

            if (task != await Task.WhenAny(task, timeoutTask).ConfigureAwait(false))
            {
                throw new TimeoutException();
            }

            timeoutSource.Cancel();

            return await task.ConfigureAwait(false);
        }

        #endregion
    }
}

#endif

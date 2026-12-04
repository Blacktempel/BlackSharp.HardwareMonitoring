// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Service
{
    /// <summary>
    /// Provides runtime-compatible implementations for APIs that are unavailable on older target frameworks.
    /// </summary>
    internal static class ServiceFrameworkCompatibility
    {
        #region Properties

        /// <summary>
        /// Gets the current process identifier on every target framework.
        /// </summary>
        public static int ProcessID
        {
            get
            {
                using var process = System.Diagnostics.Process.GetCurrentProcess();

                return process.Id;
            }
        }

        #endregion

        #region Public

        /// <summary>
        /// Accepts a TCP client while preserving cancellation support on older target frameworks.
        /// </summary>
        /// <param name="listener">The listening socket.</param>
        /// <param name="cancellationToken">A token that signals when the operation should be canceled.</param>
        /// <returns>The accepted TCP client.</returns>
        public static async Task<System.Net.Sockets.TcpClient> AcceptTcpClientAsync(
            System.Net.Sockets.TcpListener listener,
            CancellationToken cancellationToken)
        {
#if NET6_0_OR_GREATER
            return await listener.AcceptTcpClientAsync(cancellationToken).ConfigureAwait(false);
#else
            using (cancellationToken.Register(state => ((System.Net.Sockets.TcpListener) state).Stop(), listener))
            {
                try
                {
                    return await listener.AcceptTcpClientAsync().ConfigureAwait(false);
                }
                catch (Exception) when (cancellationToken.IsCancellationRequested)
                {
                    throw new OperationCanceledException(cancellationToken);
                }
            }
#endif
        }

        /// <summary>
        /// Adds a process argument with preserved argument boundaries on older target frameworks.
        /// </summary>
        /// <param name="startInfo">The process start information.</param>
        /// <param name="argument">The argument to add.</param>
        public static void AddProcessArgument(System.Diagnostics.ProcessStartInfo startInfo, string argument)
        {
#if NET5_0_OR_GREATER
            startInfo.ArgumentList.Add(argument);
#else
            var quotedArgument = QuoteProcessArgument(argument ?? string.Empty);

            startInfo.Arguments = string.IsNullOrEmpty(startInfo.Arguments)
                ? quotedArgument
                : startInfo.Arguments + " " + quotedArgument;
#endif
        }

        /// <summary>
        /// Waits for a task and observes cancellation on every target framework.
        /// </summary>
        /// <param name="task">The task to await.</param>
        /// <param name="cancellationToken">A token that signals when the operation should be canceled.</param>
        /// <returns>A task representing the asynchronous operation.</returns>
        public static async Task WaitAsync(Task task, CancellationToken cancellationToken)
        {
            if (task.IsCompleted)
            {
                await task.ConfigureAwait(false);

                return;
            }

            var cancellationCompletion = new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);

            using (cancellationToken.Register(
                       state => ((TaskCompletionSource<bool>) state).TrySetResult(true),
                       cancellationCompletion))
            {
                if (task != await Task.WhenAny(task, cancellationCompletion.Task).ConfigureAwait(false))
                {
                    throw new OperationCanceledException(cancellationToken);
                }
            }

            await task.ConfigureAwait(false);
        }

        /// <summary>
        /// Waits for a task and observes cancellation on every target framework.
        /// </summary>
        /// <typeparam name="TResult">The task result type.</typeparam>
        /// <param name="task">The task to await.</param>
        /// <param name="cancellationToken">A token that signals when the operation should be canceled.</param>
        /// <returns>The completed task result.</returns>
        public static async Task<TResult> WaitAsync<TResult>(
            Task<TResult> task,
            CancellationToken cancellationToken)
        {
            if (task.IsCompleted)
            {
                return await task.ConfigureAwait(false);
            }

            var cancellationCompletion = new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);

            using (cancellationToken.Register(
                       state => ((TaskCompletionSource<bool>) state).TrySetResult(true),
                       cancellationCompletion))
            {
                if (task != await Task.WhenAny(task, cancellationCompletion.Task).ConfigureAwait(false))
                {
                    throw new OperationCanceledException(cancellationToken);
                }
            }

            return await task.ConfigureAwait(false);
        }

        #endregion

        #region Private

        /// <summary>
        /// Quotes one command-line argument according to the process argument parsing rules.
        /// </summary>
        /// <param name="argument">The raw argument.</param>
        /// <returns>The safely quoted argument.</returns>
        private static string QuoteProcessArgument(string argument)
        {
            var requiresQuotes = argument.Length == 0;

            foreach (var character in argument)
            {
                if (char.IsWhiteSpace(character) || character == '"')
                {
                    requiresQuotes = true;
                    break;
                }
            }

            if (!requiresQuotes)
            {
                return argument;
            }

            var builder = new System.Text.StringBuilder(argument.Length + 2);
            int backslashCount = 0;

            builder.Append('"');

            foreach (var character in argument)
            {
                if (character == '\\')
                {
                    ++backslashCount;
                    continue;
                }

                if (character == '"')
                {
                    builder.Append('\\', backslashCount * 2 + 1);
                    builder.Append('"');
                    backslashCount = 0;
                    continue;
                }

                builder.Append('\\', backslashCount);
                builder.Append(character);

                backslashCount = 0;
            }

            builder.Append('\\', backslashCount * 2);
            builder.Append('"');

            return builder.ToString();
        }

        #endregion
    }
}

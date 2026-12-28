// SPDX-License-Identifier: MPL-2.0

using System.Diagnostics;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;

namespace BlackSharp.HardwareMonitoring.Client.Compatibility
{
    /// <summary>
    /// Provides runtime-compatible implementations for APIs that are unavailable on older target frameworks.
    /// </summary>
    internal static class FrameworkCompatibility
    {
        #region Public

        /// <summary>
        /// Authenticates a TLS client stream while preserving cancellation support on older target frameworks.
        /// </summary>
        /// <param name="stream">The TLS stream to authenticate.</param>
        /// <param name="host">The expected server host name.</param>
        /// <param name="cancellationToken">A token that signals when the operation should be canceled.</param>
        /// <returns>A task representing the asynchronous operation.</returns>
        public static Task AuthenticateAsClientAsync(
            SslStream stream,
            string host,
            CancellationToken cancellationToken)
        {
#if NET5_0_OR_GREATER
            return stream.AuthenticateAsClientAsync(
                new SslClientAuthenticationOptions
                {
                    TargetHost          = host,
                    EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13,
                },
                cancellationToken);
#else
            return WaitAsync(
                stream.AuthenticateAsClientAsync(host, null, SslProtocols.Tls12, true),
                cancellationToken);
#endif
        }

        /// <summary>
        /// Connects a TCP client to the specified host and port.
        /// </summary>
        /// <param name="client">The client to connect.</param>
        /// <param name="host">The destination host.</param>
        /// <param name="port">The destination port.</param>
        /// <param name="cancellationToken">A token that signals when the operation should be canceled.</param>
        /// <returns>A task representing the asynchronous operation.</returns>
        /// <exception cref="OperationCanceledException">The connection attempt was canceled.</exception>
        public static async Task ConnectAsync(
            TcpClient client,
            string host,
            int port,
            CancellationToken cancellationToken)
        {
#if NET5_0_OR_GREATER
            await client.ConnectAsync(host, port, cancellationToken).ConfigureAwait(false);
#else
            using (cancellationToken.Register(state => ((TcpClient) state).Close(), client))
            {
                try
                {
                    if (System.Net.IPAddress.TryParse(host, out var address))
                    {
                        await client.ConnectAsync(address, port).ConfigureAwait(false);
                    }
                    else
                    {
                        await client.ConnectAsync(host, port).ConfigureAwait(false);
                    }
                }
                catch (Exception) when (cancellationToken.IsCancellationRequested)
                {
                    throw new OperationCanceledException(cancellationToken);
                }
            }

            // The cancellation callback can close the socket as the connection completes.
            cancellationToken.ThrowIfCancellationRequested();
#endif
        }

        /// <summary>
        /// Gets the elapsed time since a stopwatch timestamp.
        /// </summary>
        /// <param name="startTimestamp">The starting stopwatch timestamp.</param>
        /// <returns>The elapsed duration.</returns>
        public static TimeSpan GetElapsedTime(long startTimestamp)
        {
            var elapsedTicks = Stopwatch.GetTimestamp() - startTimestamp;

            return TimeSpan.FromSeconds((double) elapsedTicks / Stopwatch.Frequency);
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

            var cancellationCompletion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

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

            var cancellationCompletion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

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

        /// <summary>
        /// Waits for a task with a timeout and cancellation support on every target framework.
        /// </summary>
        /// <typeparam name="TResult">The task result type.</typeparam>
        /// <param name="task">The task to await.</param>
        /// <param name="timeout">The maximum wait duration.</param>
        /// <param name="cancellationToken">A token that signals when the operation should be canceled.</param>
        /// <returns>The completed task result.</returns>
        /// <exception cref="TimeoutException">Thrown when the timeout elapses before the task completes.</exception>
        public static async Task<TResult> WaitAsync<TResult>(
            Task<TResult> task,
            TimeSpan timeout,
            CancellationToken cancellationToken)
        {
            using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

            var timeoutTask = Task.Delay(timeout, timeoutSource.Token);

            if (task != await Task.WhenAny(task, timeoutTask).ConfigureAwait(false))
            {
                cancellationToken.ThrowIfCancellationRequested();

                throw new TimeoutException();
            }

            timeoutSource.Cancel();

            return await task.ConfigureAwait(false);
        }

        #endregion
    }
}

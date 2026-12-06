// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using System.IO.Pipes;

namespace BlackSharp.HardwareMonitoring.Service.Tests.Hosting
{
    /// <summary>
    /// Exchanges test streams over a dedicated pipe.
    /// </summary>
    sealed class TestLocalListener : IHardwareMonitorLocalListener
    {
        #region Fields

        /// <summary>
        /// The unique test pipe name.
        /// </summary>
        private readonly string _name = "BlackSharp.Service.Tests." + Guid.NewGuid().ToString("N");

        /// <summary>
        /// Signals the availability of a server pipe waiting for a client.
        /// </summary>
        private readonly SemaphoreSlim _pendingAccept = new(0, 1);

        #endregion

        #region Public

        /// <inheritdoc/>
        public async Task<Stream> AcceptAsync(CancellationToken cancellationToken)
        {
            var pipe = new NamedPipeServerStream(
                _name, PipeDirection.InOut, NamedPipeServerStream.MaxAllowedServerInstances,
                PipeTransmissionMode.Byte, PipeOptions.Asynchronous);

            try
            {
                var connection = pipe.WaitForConnectionAsync(cancellationToken);

                // Signal the client once this pipe instance has started its accept operation.
                _pendingAccept.Release();

                await connection.ConfigureAwait(false);
                return pipe;
            }
            catch
            {
                pipe.Dispose();
                throw;
            }
        }

        /// <summary>
        /// Opens the client side of the test pipe.
        /// </summary>
        /// <param name="cancellationToken">Cancels the connection attempt.</param>
        /// <returns>The connected stream owned by the caller.</returns>
        public async Task<Stream> ConnectAsync(CancellationToken cancellationToken)
        {
            // Wait for this connection's server instance. Unix pipe instances share a listening socket.
            await _pendingAccept.WaitAsync(cancellationToken).ConfigureAwait(false);

            var pipe = new NamedPipeClientStream(".", _name, PipeDirection.InOut, PipeOptions.Asynchronous);

            try
            {
                await pipe.ConnectAsync(cancellationToken).ConfigureAwait(false);
                return pipe;
            }
            catch
            {
                pipe.Dispose();
                throw;
            }
        }

        /// <inheritdoc/>
        public void Dispose() => _pendingAccept.Dispose();

        #endregion
    }
}

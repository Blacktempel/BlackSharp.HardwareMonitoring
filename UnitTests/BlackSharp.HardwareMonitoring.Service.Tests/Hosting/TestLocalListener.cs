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
                await pipe.WaitForConnectionAsync(cancellationToken).ConfigureAwait(false);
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
        public void Dispose()
        {
        }

        #endregion
    }
}

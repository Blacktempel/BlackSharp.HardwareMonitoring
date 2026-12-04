// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Configuration
{
    /// <summary>
    /// Accepts only operating-system-authorized local hardware-monitor clients.
    /// </summary>
    public interface IHardwareMonitorLocalListener : IDisposable
    {
        #region Public

        /// <summary>
        /// Accepts an already authorized local connection.
        /// </summary>
        /// <param name="cancellationToken">Cancels the wait for a connection.</param>
        /// <returns>The accepted stream. The caller owns the stream.</returns>
        Task<Stream> AcceptAsync(CancellationToken cancellationToken);

        #endregion
    }
}

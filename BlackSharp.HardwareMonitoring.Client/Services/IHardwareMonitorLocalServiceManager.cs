// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Reporting;

namespace BlackSharp.HardwareMonitoring.Client.Services
{
    /// <summary>
    /// Defines the contract for hardware monitor local service manager operations.
    /// </summary>
    public interface IHardwareMonitorLocalServiceManager
    {
        #region Public

        /// <summary>
        /// Determines whether manage connection.
        /// </summary>
        /// <param name="connectionOptions">The connection options used by the operation.</param>
        /// <returns>
        /// <see langword="true"/> when the requested condition is satisfied; otherwise, <see langword="false"/>.
        /// </returns>
        bool CanManageConnection(HardwareMonitorConnectionOptions connectionOptions);

        /// <summary>
        /// Ensures started async.
        /// </summary>
        /// <param name="connectionOptions">The connection options used by the operation.</param>
        /// <param name="cancellationToken">A token that signals when the operation should be canceled.</param>
        /// <returns>The value produced by ensure started async.</returns>
        Task EnsureStartedAsync(
            HardwareMonitorConnectionOptions connectionOptions,
            CancellationToken cancellationToken);

        /// <summary>
        /// Creates timing diagnostics.
        /// </summary>
        /// <returns>A new timing diagnostics instance.</returns>
        HardwareMonitorClientTimingDiagnostics CreateTimingDiagnostics();

        #endregion
    }
}

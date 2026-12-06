// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Protocol;

namespace BlackSharp.HardwareMonitoring.Service.Backends
{
    /// <summary>
    /// Rebuilds the presentation data in a hardware snapshot using the active culture.
    /// </summary>
    public interface IHardwareMonitorLocalizedSnapshotBackend
    {
        #region Public

        /// <summary>
        /// Refreshes the localized metadata in the current snapshot.
        /// </summary>
        /// <param name="cancellationToken">Cancels the snapshot refresh.</param>
        /// <returns>The refreshed snapshot, or the existing snapshot when hardware is not open.</returns>
        Task<HardwareMonitorSnapshot> RefreshLocalizedSnapshotAsync(CancellationToken cancellationToken);

        #endregion
    }
}

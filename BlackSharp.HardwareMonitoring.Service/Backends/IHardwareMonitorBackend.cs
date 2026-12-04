// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;

namespace BlackSharp.HardwareMonitoring.Service.Backends
{
    /// <summary>
    /// Defines the contract for hardware monitor backend operations.
    /// </summary>
    public interface IHardwareMonitorBackend : IHardwareMonitorClient
    {
        #region Properties

        /// <summary>
        /// Gets the stable identifier associated with this instance.
        /// </summary>
        string ID { get; }

        /// <summary>
        /// Gets or sets the rediscovery interval.
        /// </summary>
        TimeSpan RediscoveryInterval { get; set; }

        #endregion

        #region Public

        /// <summary>
        /// Processes record hardware update delivery for the hardware monitor backend component.
        /// </summary>
        /// <param name="isDelta">The is delta used by the operation.</param>
        /// <param name="fullSnapshotReason">The full snapshot reason used by the operation.</param>
        void RecordHardwareUpdateDelivery(bool isDelta, string fullSnapshotReason = null);

        /// <summary>
        /// Refreshes only the requested hardware categories and returns the resulting complete snapshot.
        /// </summary>
        /// <param name="hardwareKinds">The hardware categories to refresh.</param>
        /// <param name="cancellationToken">A token that signals when the operation should be canceled.</param>
        /// <returns>The complete hardware snapshot after the categorized refresh.</returns>
        Task<HardwareMonitorSnapshot> RefreshHardwareAsync(
            IReadOnlyCollection<HardwareKind> hardwareKinds,
            CancellationToken cancellationToken);

        #endregion
    }
}

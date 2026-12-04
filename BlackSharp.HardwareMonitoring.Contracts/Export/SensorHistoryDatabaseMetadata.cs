// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Protocol;

namespace BlackSharp.HardwareMonitoring.Contracts.Export
{
    /// <summary>
    /// Identifies the hardware and source system represented by a sensor-history database.
    /// </summary>
    public sealed class SensorHistoryDatabaseMetadata
    {
        #region Properties

        /// <summary>
        /// Gets or sets the display name of the source system.
        /// </summary>
        public string SourceDisplayName { get; init; } = string.Empty;

        /// <summary>
        /// Gets or sets the operating system description of the source system.
        /// </summary>
        public string SourceOperatingSystem { get; init; } = string.Empty;

        /// <summary>
        /// Gets the hardware snapshot describing the source system.
        /// </summary>
        public HardwareMonitorSnapshot Snapshot { get; init; } = HardwareMonitorSnapshot.Empty;

        #endregion
    }
}

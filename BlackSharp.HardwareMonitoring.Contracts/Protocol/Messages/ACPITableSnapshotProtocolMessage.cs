// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol.Messages
{
    /// <summary>
    /// Returns an ACPI table manifest.
    /// </summary>
    public sealed class ACPITableSnapshotProtocolMessage : HardwareMonitorProtocolMessage
    {
        #region Properties

        /// <inheritdoc/>
        public override HardwareMonitorProtocolMessageKind Kind => HardwareMonitorProtocolMessageKind.ACPITableSnapshot;

        /// <summary>
        /// Gets or sets the ACPI table manifest.
        /// </summary>
        public ACPITableSnapshot ACPITables { get; set; }

        /// <summary>
        /// Gets or sets the table snapshot identifier.
        /// </summary>
        public string ACPISnapshotID { get; set; } = string.Empty;

        #endregion
    }
}

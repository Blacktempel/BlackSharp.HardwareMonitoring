// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol.Messages
{
    /// <summary>
    /// Requests a chunk of an ACPI table.
    /// </summary>
    public sealed class GetACPITableChunkProtocolMessage : HardwareMonitorProtocolMessage
    {
        #region Properties

        /// <inheritdoc/>
        public override HardwareMonitorProtocolMessageKind Kind => HardwareMonitorProtocolMessageKind.GetACPITableChunk;

        /// <summary>
        /// Gets or sets the table snapshot identifier.
        /// </summary>
        public string ACPISnapshotID { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the table index.
        /// </summary>
        public int ACPITableIndex { get; set; }

        /// <summary>
        /// Gets or sets the byte offset.
        /// </summary>
        public int ACPITableOffset { get; set; }

        #endregion
    }
}

// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Configuration;

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol.Messages
{
    /// <summary>
    /// Delivers a hardware snapshot or delta.
    /// </summary>
    public sealed class HardwareUpdateProtocolMessage : HardwareMonitorProtocolMessage
    {
        #region Properties

        /// <inheritdoc/>
        public override HardwareMonitorProtocolMessageKind Kind => HardwareMonitorProtocolMessageKind.HardwareUpdate;

        /// <summary>
        /// Gets or sets a complete hardware snapshot.
        /// </summary>
        public HardwareMonitorSnapshot Snapshot { get; set; }

        /// <summary>
        /// Gets or sets incremental snapshot changes.
        /// </summary>
        public HardwareMonitorDelta Delta { get; set; }

        /// <summary>
        /// Gets or sets the service polling interval.
        /// </summary>
        public TimeSpan? ServiceUpdateInterval { get; set; }

        /// <summary>
        /// Gets or sets category-specific polling intervals.
        /// </summary>
        public HardwareCategoryUpdateIntervals HardwareCategoryUpdateIntervals { get; set; }

        /// <summary>
        /// Gets or sets the active warning rule identifiers.
        /// </summary>
        public IReadOnlyList<string> ActiveSensorWarningRuleIDs { get; set; }

        #endregion
    }
}

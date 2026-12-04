// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Configuration;

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol.Messages
{
    /// <summary>
    /// Changes category-specific polling intervals.
    /// </summary>
    public sealed class SetHardwareCategoryUpdateIntervalsProtocolMessage : HardwareMonitorProtocolMessage
    {
        #region Properties

        /// <inheritdoc/>
        public override HardwareMonitorProtocolMessageKind Kind => HardwareMonitorProtocolMessageKind.SetHardwareCategoryUpdateIntervals;

        /// <summary>
        /// Gets or sets category-specific polling intervals.
        /// </summary>
        public HardwareCategoryUpdateIntervals HardwareCategoryUpdateIntervals { get; set; }

        #endregion
    }
}

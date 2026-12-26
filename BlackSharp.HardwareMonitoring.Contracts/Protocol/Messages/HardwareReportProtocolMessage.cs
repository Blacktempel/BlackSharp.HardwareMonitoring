// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol.Messages
{
    /// <summary>
    /// Returns a hardware report and its snapshot.
    /// </summary>
    public sealed class HardwareReportProtocolMessage : HardwareMonitorProtocolMessage
    {
        #region Properties

        /// <inheritdoc/>
        public override HardwareMonitorProtocolMessageKind Kind => HardwareMonitorProtocolMessageKind.HardwareReport;

        /// <summary>
        /// Gets or sets the report kind.
        /// </summary>
        public HardwareMonitorReportKind ReportKind { get; set; } = HardwareMonitorReportKind.Standard;

        /// <summary>
        /// Gets or sets whether the service applied the requested report options.
        /// </summary>
        public bool SelectionApplied { get; set; }

        /// <summary>
        /// Gets or sets the report text.
        /// </summary>
        public string ReportText { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the reported hardware snapshot.
        /// </summary>
        public HardwareMonitorSnapshot Snapshot { get; set; }

        #endregion
    }
}

// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol
{
    /// <summary>
    /// Contains a hardware report and the exact hardware snapshot captured for that report.
    /// </summary>
    public sealed class HardwareMonitorReportResult
    {
        #region Properties

        /// <summary>
        /// Gets or sets the report text.
        /// </summary>
        public string ReportText { get; init; } = string.Empty;

        /// <summary>
        /// Gets or sets the report kind.
        /// </summary>
        public HardwareMonitorReportKind ReportKind { get; init; }

        /// <summary>
        /// Gets or sets the hardware snapshot captured while the report was created.
        /// </summary>
        public HardwareMonitorSnapshot Snapshot { get; init; } = HardwareMonitorSnapshot.Empty;

        #endregion
    }
}

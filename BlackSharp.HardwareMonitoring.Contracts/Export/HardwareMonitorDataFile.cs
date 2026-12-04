// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Protocol;

namespace BlackSharp.HardwareMonitoring.Contracts.Export
{
    /// <summary>
    /// Defines the versioned hardware data document written next to a hardware report.
    /// </summary>
    public sealed class HardwareMonitorDataFile
    {
        #region Constants

        /// <summary>
        /// Identifies the only hardware data format supported by this version.
        /// </summary>
        public const string CurrentFormatIdentifier = "BlackSharp.HardwareMonitor.HardwareData";

        /// <summary>
        /// Identifies the only hardware data schema supported by this version.
        /// </summary>
        public const int CurrentSchemaVersion = 1;

        #endregion

        #region Properties

        /// <summary>
        /// Gets or sets the format identifier.
        /// </summary>
        public string FormatIdentifier { get; init; } = CurrentFormatIdentifier;

        /// <summary>
        /// Gets or sets the schema version.
        /// </summary>
        public int SchemaVersion { get; init; } = CurrentSchemaVersion;

        /// <summary>
        /// Gets or sets the unique capture identifier.
        /// </summary>
        public string CaptureID { get; init; } = string.Empty;

        /// <summary>
        /// Gets or sets the capture timestamp in UTC.
        /// </summary>
        public DateTime CapturedUtc { get; init; }

        /// <summary>
        /// Gets or sets the version of the application that created the file.
        /// </summary>
        public string ApplicationVersion { get; init; } = string.Empty;

        /// <summary>
        /// Gets or sets the culture used while the hardware data was captured.
        /// </summary>
        public string SourceCulture { get; init; } = string.Empty;

        /// <summary>
        /// Gets or sets the display name of the source system.
        /// </summary>
        public string SourceDisplayName { get; init; } = string.Empty;

        /// <summary>
        /// Gets or sets the operating system description of the source system.
        /// </summary>
        public string SourceOperatingSystem { get; init; } = string.Empty;

        /// <summary>
        /// Gets or sets the kind of report created with this capture.
        /// </summary>
        public HardwareMonitorReportKind ReportKind { get; init; }

        /// <summary>
        /// Gets or sets the SHA3-512 hash of the corresponding report text.
        /// </summary>
        public string ReportHash { get; init; } = string.Empty;

        /// <summary>
        /// Gets or sets the captured hardware snapshot.
        /// </summary>
        public HardwareMonitorSnapshot Snapshot { get; init; } = HardwareMonitorSnapshot.Empty;

        #endregion
    }
}

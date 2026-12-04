// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol
{
    /// <summary>
    /// Contains the ACPI tables and any read failures captured on the service machine.
    /// </summary>
    public sealed class ACPITableSnapshot
    {
        #region Properties

        /// <summary>
        /// Gets or sets the captured table instances.
        /// </summary>
        public ACPITableSnapshotEntry[] Tables { get; init; } = Array.Empty<ACPITableSnapshotEntry>();

        /// <summary>
        /// Gets or sets the issues that make this snapshot incomplete.
        /// </summary>
        public ACPITableSnapshotIssue[] Issues { get; init; } = Array.Empty<ACPITableSnapshotIssue>();

        #endregion
    }
}

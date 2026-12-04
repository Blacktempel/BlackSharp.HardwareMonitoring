// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol
{
    /// <summary>
    /// Identifies one ACPI table that could not be included in a complete snapshot.
    /// </summary>
    public sealed class ACPITableSnapshotIssue
    {
        #region Properties

        /// <summary>
        /// Gets or sets the affected source name.
        /// </summary>
        public string Name { get; init; } = string.Empty;

        /// <summary>
        /// Gets or sets the reason reported by the ACPI reader.
        /// </summary>
        public string Reason { get; init; } = string.Empty;

        #endregion
    }
}

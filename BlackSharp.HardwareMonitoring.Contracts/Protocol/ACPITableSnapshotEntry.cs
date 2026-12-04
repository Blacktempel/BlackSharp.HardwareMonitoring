// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol
{
    /// <summary>
    /// Describes one raw ACPI table instance and its binary contents.
    /// </summary>
    public sealed class ACPITableSnapshotEntry
    {
        #region Properties

        /// <summary>
        /// Gets or sets the source-specific table name.
        /// </summary>
        public string Name { get; init; } = string.Empty;

        /// <summary>
        /// Gets or sets the ACPI signature.
        /// </summary>
        public string Signature { get; init; } = string.Empty;

        /// <summary>
        /// Gets or sets the expected number of bytes in the table.
        /// </summary>
        public int Length { get; init; }

        /// <summary>
        /// Gets or sets the table bytes. Manifest responses omit these bytes.
        /// </summary>
        public byte[] Data { get; init; } = Array.Empty<byte>();

        #endregion
    }
}

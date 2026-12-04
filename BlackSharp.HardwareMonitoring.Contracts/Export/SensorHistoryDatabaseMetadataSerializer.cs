// SPDX-License-Identifier: MPL-2.0

using System.Text.Json;

namespace BlackSharp.HardwareMonitoring.Contracts.Export
{
    /// <summary>
    /// Serializes the hardware metadata stored alongside SQLite sensor observations.
    /// </summary>
    public static class SensorHistoryDatabaseMetadataSerializer
    {
        #region Public

        /// <summary>
        /// Validates the metadata and serializes it as UTF-8 JSON.
        /// </summary>
        /// <param name="metadata">The metadata to serialize.</param>
        /// <returns>The UTF-8 metadata document.</returns>
        public static byte[] Serialize(SensorHistoryDatabaseMetadata metadata)
        {
            Validate(metadata);

            var bytes = JsonSerializer.SerializeToUtf8Bytes(
                metadata,
                HardwareMonitorDataFileJsonContext.Default.SensorHistoryDatabaseMetadata);

            if (bytes.Length > HardwareMonitorDataFileSerializer.MaximumFileSizeBytes)
            {
                throw new InvalidDataException("The sensor-history metadata exceeds the supported size limit.");
            }

            return bytes;
        }

        /// <summary>
        /// Deserializes and validates sensor-history metadata from UTF-8 JSON.
        /// </summary>
        /// <param name="utf8Json">The UTF-8 metadata document.</param>
        /// <returns>The validated hardware metadata.</returns>
        public static SensorHistoryDatabaseMetadata Deserialize(ReadOnlySpan<byte> utf8Json)
        {
            if (utf8Json.Length == 0 || utf8Json.Length > HardwareMonitorDataFileSerializer.MaximumFileSizeBytes)
            {
                throw new InvalidDataException("The sensor-history metadata is empty or exceeds the supported size limit.");
            }

            SensorHistoryDatabaseMetadata metadata;

            try
            {
                metadata = JsonSerializer.Deserialize(
                    utf8Json,
                    HardwareMonitorDataFileJsonContext.Default.SensorHistoryDatabaseMetadata);
            }
            catch (JsonException exception)
            {
                throw new InvalidDataException("The sensor-history metadata contains invalid JSON.", exception);
            }

            Validate(metadata);

            return metadata;
        }

        #endregion

        #region Private

        /// <summary>
        /// Validates the source description and the snapshot's hardware hierarchy.
        /// </summary>
        /// <param name="metadata">The metadata to validate.</param>
        private static void Validate(SensorHistoryDatabaseMetadata metadata)
        {
            if (metadata == null
             || metadata.SourceDisplayName     == null
             || metadata.SourceOperatingSystem == null
             || metadata.Snapshot?.Hardware    == null)
            {
                throw new InvalidDataException("The sensor-history database has incomplete hardware metadata.");
            }

            HardwareMonitorDataFileSerializer.ValidateHardware(metadata.Snapshot.Hardware);
        }

        #endregion
    }
}

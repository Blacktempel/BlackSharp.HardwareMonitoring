// SPDX-License-Identifier: MPL-2.0

using System.Text.Json.Serialization;

namespace BlackSharp.HardwareMonitoring.Contracts.Export
{
    /// <summary>
    /// Provides source-generated JSON metadata for hardware data files.
    /// </summary>
    [JsonSourceGenerationOptions(
        GenerationMode = JsonSourceGenerationMode.Metadata,
        PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = false,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        UseStringEnumConverter = true,
        WriteIndented = true)]
    [JsonSerializable(typeof(HardwareMonitorDataFile))]
    [JsonSerializable(typeof(SensorHistoryDatabaseMetadata))]
    internal sealed partial class HardwareMonitorDataFileJsonContext : JsonSerializerContext
    {
    }
}

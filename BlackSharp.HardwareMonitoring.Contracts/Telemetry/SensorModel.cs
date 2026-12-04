// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Telemetry
{
    /// <summary>
    /// Provides the sensor model implementation used by the hardware monitoring system.
    /// </summary>
    public sealed class SensorModel
    {
        #region Properties

        /// <summary>
        /// Gets or sets the sensor identifier.
        /// </summary>
        public string SensorID { get; init; } = string.Empty;

        /// <summary>
        /// Gets or sets the name.
        /// </summary>
        public string Name { get; init; } = string.Empty;

        /// <summary>
        /// Gets or sets the sensor kind.
        /// </summary>
        public SensorKind SensorKind { get; init; }

        /// <summary>
        /// Gets or sets the value.
        /// </summary>
        public double? Value { get; init; }

        /// <summary>
        /// Gets or sets whether consecutive missing readings have made this sensor stale.
        /// </summary>
        public bool IsStale { get; init; }

        /// <summary>
        /// Gets or sets the last valid reading retained for display while the current value is unavailable.
        /// </summary>
        public double? LastValidValue { get; init; }

        /// <summary>
        /// Gets or sets the number of missing refreshes that triggers the stale indicator.
        /// </summary>
        public int StaleAfterMissingValues { get; init; }

        /// <summary>
        /// Gets or sets the backend-local missing-reading streak for sensors outside a lifecycle collection.
        /// </summary>
        public int MissingValueStreak { get; init; }

        /// <summary>
        /// Gets or sets the unit.
        /// </summary>
        public string Unit { get; init; } = string.Empty;

        /// <summary>
        /// Gets or sets the timestamp utc.
        /// </summary>
        public DateTime TimestampUtc { get; init; } = DateTime.UtcNow;

        #endregion
    }
}

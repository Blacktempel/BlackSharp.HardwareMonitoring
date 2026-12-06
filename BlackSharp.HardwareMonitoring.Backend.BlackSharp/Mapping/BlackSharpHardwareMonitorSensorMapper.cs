// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Hardware.Abstractions.Interfaces;
using BlackSharp.Hardware.Abstractions.Models;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;
using HardwareSensorType = BlackSharp.Hardware.Abstractions.Enums.SensorType;
using MonitorSensorKind = BlackSharp.HardwareMonitoring.Contracts.Telemetry.SensorKind;

namespace BlackSharp.HardwareMonitoring.Backend.BlackSharp.Mapping
{
    /// <summary>
    /// Maps sensor readings and missing-value lifecycle state to transport models.
    /// </summary>
    internal static class BlackSharpHardwareMonitorSensorMapper
    {
        #region Internal

        /// <summary>
        /// Maps sensor.
        /// </summary>
        /// <param name="sensor">The sensor used by the operation.</param>
        /// <param name="timestampUtc">The timestamp utc used by the operation.</param>
        /// <param name="previous">The previous used by the operation.</param>
        /// <param name="missingValueStaleThreshold">The configured missing-value stale threshold.</param>
        /// <param name="preserveReading">Whether to retain the previous reading and its lifecycle state.</param>
        /// <returns>The value produced by map sensor.</returns>
        /// <exception cref="InvalidOperationException">The sensor has no ID.</exception>
        internal static SensorModel MapSensor(
            ISensor sensor, DateTime timestampUtc, SensorModel previous, int missingValueStaleThreshold, bool preserveReading = false)
        {
            var sensorID = BlackSharpHardwareMonitorModelMapper.RequireProviderID(sensor.ID, sensor);
            previous     = previous?.SensorID == sensorID ? previous : null;
            var name     = sensor.Name ?? string.Empty;
            var unit     = sensor.Unit ?? string.Empty;

            if (preserveReading && previous != null)
            {
                return RefreshLocalizedMetadata(previous, name, unit);
            }

            var sensorKind = MapSensorKind(sensor.SensorType);
            var value      = SensorValue.IsValid(sensor.Value) ? sensor.Value : null;
            var state      = sensor as ISensorLifecycleState;

            var staleAfterMissingValues = state?.StaleAfterMissingValues
                ?? SensorLifecycleOptions.NormalizeMissingValueStaleThreshold(missingValueStaleThreshold);

            var previousValidValue = state?.LastValidValue ?? previous?.Value ?? previous?.LastValidValue;

            var lastValidValue = !value.HasValue && SensorValue.IsValid(previousValidValue)
                ? previousValidValue
                : null;

            // Direct sensors use the previous backend model to track missing readings between refreshes.
            var missingValueStreak = state == null && !value.HasValue && staleAfterMissingValues > 0
                ? Math.Min(Math.Max(previous?.MissingValueStreak ?? 0, 0), staleAfterMissingValues - 1) + 1
                : 0;

            var isStale                = state?.IsStale
                ?? (lastValidValue.HasValue && staleAfterMissingValues > 0 && missingValueStreak >= staleAfterMissingValues);

            if (previous                         != null
             && previous.SensorID                == sensorID
             && previous.Name                    == name
             && previous.SensorKind              == sensorKind
             && previous.Value                   == value
             && previous.IsStale                 == isStale
             && previous.LastValidValue          == lastValidValue
             && previous.StaleAfterMissingValues == staleAfterMissingValues
             && previous.MissingValueStreak      == missingValueStreak
             && previous.Unit                    == unit)
            {
                return previous;
            }

            return new SensorModel
            {
                SensorID                = sensorID,
                Name                    = name,
                SensorKind              = sensorKind,
                Value                   = value,
                IsStale                 = isStale,
                LastValidValue          = lastValidValue,
                StaleAfterMissingValues = staleAfterMissingValues,
                MissingValueStreak      = missingValueStreak,
                Unit                    = unit,
                TimestampUtc            = timestampUtc,
            };
        }

        /// <summary>
        /// Maps sensor collection.
        /// </summary>
        /// <param name="sensors">The sensors used by the operation.</param>
        /// <param name="timestampUtc">The timestamp utc used by the operation.</param>
        /// <param name="previous">The previous used by the operation.</param>
        /// <param name="missingValueStaleThreshold">The configured missing-value stale threshold.</param>
        /// <param name="preserveReadings">Whether to retain existing readings and their lifecycle states.</param>
        /// <returns>The map sensor collection entries.</returns>
        internal static IReadOnlyList<SensorModel> MapSensorCollection(
            IReadOnlyList<ISensor> sensors,
            DateTime timestampUtc,
            IReadOnlyList<SensorModel> previous,
            int missingValueStaleThreshold,
            bool preserveReadings = false)
        {
            sensors  ??= Array.Empty<ISensor>();
            previous ??= Array.Empty<SensorModel>();

            // Allocate a replacement lazily at the first changed sensor; unchanged prefixes reuse their existing model
            // instances and avoid per-refresh object churn.
            var result = sensors.Count == previous.Count
                ? null
                : new SensorModel[sensors.Count];

            Dictionary<string, SensorModel> previousByID = null;

            // Map every non-null sensor into its serializable value and metadata representation.
            for (int index = 0; index < sensors.Count; ++index)
            {
                var sensor = sensors[index];

                var previousItem = index < previous.Count
                    ? previous[index]
                    : null;

                var sensorID = BlackSharpHardwareMonitorModelMapper.RequireProviderID(sensor.ID, sensor);

                if (previousItem?.SensorID != sensorID)
                {
                    if (previousByID == null)
                    {
                        previousByID = new Dictionary<string, SensorModel>(StringComparer.Ordinal);

                        // Index the first previous reading for each sensor ID.
                        foreach (var previousSensor in previous)
                        {
                            if (previousSensor?.SensorID != null && !previousByID.ContainsKey(previousSensor.SensorID))
                            {
                                previousByID.Add(previousSensor.SensorID, previousSensor);
                            }
                        }
                    }

                    previousByID.TryGetValue(sensorID, out previousItem);
                }

                var mapped = MapSensor(sensor, timestampUtc, previousItem, missingValueStaleThreshold, preserveReadings);

                if (result != null)
                {
                    result[index] = mapped;
                }
                else if (!ReferenceEquals(mapped, previousItem))
                {
                    result = new SensorModel[sensors.Count];

                    for (int previousIndex = 0; previousIndex < index; ++previousIndex)
                    {
                        result[previousIndex] = previous[previousIndex];
                    }

                    result[index] = mapped;
                }
            }

            return result ?? previous;
        }

        /// <summary>
        /// Maps sensor kind.
        /// </summary>
        /// <param name="sensorKind">The sensor kind used by the operation.</param>
        /// <returns>The value produced by map sensor kind.</returns>
        internal static MonitorSensorKind MapSensorKind(HardwareSensorType sensorKind)
        {
            return sensorKind switch
            {
                HardwareSensorType.Capacity    => MonitorSensorKind.Capacity,
                HardwareSensorType.Clock       => MonitorSensorKind.Clock,
                HardwareSensorType.Current     => MonitorSensorKind.Current,
                HardwareSensorType.Data        => MonitorSensorKind.Data,
                HardwareSensorType.Energy      => MonitorSensorKind.Energy,
                HardwareSensorType.Fan         => MonitorSensorKind.Fan,
                HardwareSensorType.Flow        => MonitorSensorKind.Flow,
                HardwareSensorType.Humidity    => MonitorSensorKind.Humidity,
                HardwareSensorType.Level       => MonitorSensorKind.Level,
                HardwareSensorType.Load        => MonitorSensorKind.Load,
                HardwareSensorType.Noise       => MonitorSensorKind.Noise,
                HardwareSensorType.Power       => MonitorSensorKind.Power,
                HardwareSensorType.Pressure    => MonitorSensorKind.Pressure,
                HardwareSensorType.Temperature => MonitorSensorKind.Temperature,
                HardwareSensorType.Throughput  => MonitorSensorKind.Throughput,
                HardwareSensorType.Time        => MonitorSensorKind.Time,
                HardwareSensorType.Voltage     => MonitorSensorKind.Voltage,
                HardwareSensorType.Other       => MonitorSensorKind.Other,
                _                              => MonitorSensorKind.Unknown,
            };
        }

        #endregion

        #region Private

        /// <summary>
        /// Updates a reading's localized name and unit.
        /// </summary>
        /// <param name="sensor">The existing reading.</param>
        /// <param name="name">The sensor's current display name.</param>
        /// <param name="unit">The sensor's current unit.</param>
        /// <returns>The reading with its current localized metadata.</returns>
        private static SensorModel RefreshLocalizedMetadata(SensorModel sensor, string name, string unit)
        {
            if (sensor.Name == name && sensor.Unit == unit)
            {
                return sensor;
            }

            return new SensorModel
            {
                SensorID                = sensor.SensorID,
                Name                    = name,
                SensorKind              = sensor.SensorKind,
                Value                   = sensor.Value,
                IsStale                 = sensor.IsStale,
                LastValidValue          = sensor.LastValidValue,
                StaleAfterMissingValues = sensor.StaleAfterMissingValues,
                MissingValueStreak      = sensor.MissingValueStreak,
                Unit                    = unit,
                TimestampUtc            = sensor.TimestampUtc,
            };
        }

        #endregion
    }
}

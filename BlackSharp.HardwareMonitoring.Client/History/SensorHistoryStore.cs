// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Export;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;

namespace BlackSharp.HardwareMonitoring.Client.History
{
    /// <summary>
    /// Keeps sensor histories in memory for one live client connection and removes expired observations.
    /// </summary>
    public sealed class SensorHistoryStore
    {
        #region Constructor

        /// <summary>
        /// Initializes a history store with the requested retention duration.
        /// </summary>
        /// <param name="duration">How long samples remain available.</param>
        public SensorHistoryStore(TimeSpan duration)
        {
            Duration = ValidateDuration(duration);
        }

        #endregion

        #region Fields

        /// <summary>
        /// Synchronizes updates and immutable copies returned to chart windows.
        /// </summary>
        private readonly object _synchronizationRoot = new();

        /// <summary>
        /// Groups histories by hardware and sensor ID.
        /// </summary>
        private readonly Dictionary<string, Dictionary<string, SensorHistoryBuffer>> _histories =
            new(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Holds one observation timestamp for all readings recorded in the same update.
        /// </summary>
        private readonly SensorHistorySegments<DateTime> _timeline = new();

        /// <summary>
        /// Stores the source revision of the last accepted snapshot for sample deduplication.
        /// </summary>
        private long _lastSnapshotRevision = -1;

        /// <summary>
        /// Stores the source timestamp of the last accepted snapshot.
        /// </summary>
        private DateTime _lastSourceTimestampUtc;

        /// <summary>
        /// Stores the local observation time of the most recent accepted update.
        /// </summary>
        private DateTime _lastObservedUtc;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the current retention duration.
        /// </summary>
        public TimeSpan Duration { get; private set; }

        #endregion

        #region Public

        /// <summary>
        /// Copies the retained sensor histories.
        /// </summary>
        /// <param name="hardwareIDs">The selected devices. Null includes all devices.</param>
        /// <returns>An independent snapshot of the selected sensor series.</returns>
        public SensorHistorySeries[] Capture(ISet<string> hardwareIDs = null)
        {
            lock (_synchronizationRoot)
            {
                Trim(DateTime.UtcNow - Duration);

                return _histories
                    .Where(hardware => hardwareIDs == null || hardwareIDs.Contains(hardware.Key))
                    .SelectMany(hardware => hardware.Value.Select(sensor => new SensorHistorySeries
                    {
                        HardwareID = hardware.Key,
                        SensorID   = sensor.Key,
                        Samples    = sensor.Value.Copy(_timeline, static (timestampUtc, value) => new SensorHistoryPoint
                        {
                            TimestampUtc = timestampUtc,
                            Value        = double.IsNaN(value) ? null : value,
                        }),
                    }))
                    .ToArray();
            }
        }

        /// <summary>
        /// Adds sensor values from the supplied snapshot using the current observation time.
        /// </summary>
        /// <param name="snapshot">The current complete client snapshot.</param>
        public void AddSnapshot(HardwareMonitorSnapshot snapshot)
        {
            AddSnapshot(snapshot, DateTime.UtcNow);
        }

        /// <summary>
        /// Resets snapshot tracking and appends a missing-value sample to each sensor history.
        /// </summary>
        public void MarkDisconnected()
        {
            lock (_synchronizationRoot)
            {
                var timestampUtc = DateTime.UtcNow;

                if (timestampUtc <= _lastObservedUtc)
                {
                    timestampUtc = _lastObservedUtc.AddTicks(1);
                }

                _lastObservedUtc        = timestampUtc;
                _lastSnapshotRevision   = -1;
                _lastSourceTimestampUtc = default;

                if (_histories.Count == 0)
                {
                    return;
                }

                var timeIndex = _timeline.Add(timestampUtc);

                // Visit each hardware group to add the disconnect observation to its retained series.
                foreach (var sensors in _histories.Values)
                {
                    // Record an explicit gap in each sensor series at the same observation index.
                    foreach (var history in sensors.Values)
                    {
                        history.Add(timeIndex, double.NaN);
                    }
                }
            }
        }

        /// <summary>
        /// Copies the retained points for one sensor.
        /// </summary>
        /// <param name="hardwareID">The owning hardware identifier.</param>
        /// <param name="sensorID">The sensor identifier within that hardware.</param>
        /// <returns>The retained points in chronological order.</returns>
        public IReadOnlyList<SensorHistorySample> GetSamples(string hardwareID, string sensorID)
        {
            lock (_synchronizationRoot)
            {
                Trim(DateTime.UtcNow - Duration);

                return _histories.TryGetValue(hardwareID ?? string.Empty, out var sensors)
                    && sensors.TryGetValue(sensorID ?? string.Empty, out var history)
                     ? history.Copy(_timeline, static (timestampUtc, value) => new SensorHistorySample(timestampUtc, value))
                     : Array.Empty<SensorHistorySample>();
            }
        }

        /// <summary>
        /// Changes retention immediately, trimming points outside the new window.
        /// </summary>
        /// <param name="duration">The requested retention duration.</param>
        public void SetDuration(TimeSpan duration)
        {
            lock (_synchronizationRoot)
            {
                Duration = ValidateDuration(duration);
                Trim(DateTime.UtcNow - Duration);
            }
        }

        /// <summary>
        /// Releases all retained sensor values and observation timestamps.
        /// </summary>
        public void Clear()
        {
            lock (_synchronizationRoot)
            {
                _histories.Clear();
                _timeline.TrimBefore(_timeline.EndIndex);

                _lastSnapshotRevision   = -1;
                _lastSourceTimestampUtc = default;
                _lastObservedUtc        = default;
            }
        }

        #endregion

        #region Internal

        /// <summary>
        /// Adds a snapshot using an explicit local observation time.
        /// </summary>
        /// <param name="snapshot">The current complete client snapshot.</param>
        /// <param name="observedUtc">The local time when the update was observed.</param>
        internal void AddSnapshot(HardwareMonitorSnapshot snapshot, DateTime observedUtc)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            lock (_synchronizationRoot)
            {
                if (snapshot.SnapshotRevision == _lastSnapshotRevision
                 && snapshot.TimestampUtc == _lastSourceTimestampUtc)
                {
                    return;
                }

                // Use the client's observation clock; remote clocks and per-sensor timestamps may be stale.
                if (observedUtc <= _lastObservedUtc)
                {
                    observedUtc = _lastObservedUtc.AddTicks(1);
                }

                _lastSnapshotRevision   = snapshot.SnapshotRevision;
                _lastSourceTimestampUtc = snapshot.TimestampUtc;
                _lastObservedUtc        = observedUtc;

                long? timeIndex = null;

                // Append each hardware tree's readings using one shared observation index.
                foreach (var hardware in snapshot.Hardware ?? Array.Empty<HardwareModel>())
                {
                    AddHardware(hardware, observedUtc, ref timeIndex);
                }

                Trim(observedUtc - Duration);
            }
        }

        #endregion

        #region Private

        /// <summary>
        /// Adds all sensors of a hardware node, including nested hardware.
        /// </summary>
        /// <param name="hardware">The current hardware node.</param>
        /// <param name="timestampUtc">The update time.</param>
        /// <param name="timeIndex">Holds the timeline index assigned when the first reading is appended.</param>
        private void AddHardware(HardwareModel hardware, DateTime timestampUtc, ref long? timeIndex)
        {
            if (hardware == null)
            {
                return;
            }

            var hardwareID = hardware.HardwareID ?? string.Empty;

            _histories.TryGetValue(hardwareID, out var sensors);

            // Add all sensors of this hardware node, creating new histories as needed.
            foreach (var sensor in hardware.Sensors ?? Array.Empty<SensorModel>())
            {
                if (sensor == null)
                {
                    continue;
                }

                var sensorID = sensor.SensorID ?? string.Empty;

                if (sensors == null)
                {
                    sensors = new Dictionary<string, SensorHistoryBuffer>(StringComparer.OrdinalIgnoreCase);
                    _histories.Add(hardwareID, sensors);
                }

                if (!sensors.TryGetValue(sensorID, out var history))
                {
                    history = new SensorHistoryBuffer();
                    sensors.Add(sensorID, history);
                }

                var value = sensor.Value;
                timeIndex ??= _timeline.Add(timestampUtc);

                history.Add(
                    timeIndex.Value,
                    value.HasValue && !double.IsNaN(value.Value) && !double.IsInfinity(value.Value)
                        ? value.Value
                        : double.NaN);
            }

            // Add all nested hardware nodes recursively.
            foreach (var child in hardware.SubHardware ?? Array.Empty<HardwareModel>())
            {
                AddHardware(child, timestampUtc, ref timeIndex);
            }
        }

        /// <summary>
        /// Drops expired points and empty histories.
        /// </summary>
        /// <param name="minimumTimeUtc">The oldest permitted sample time.</param>
        private void Trim(DateTime minimumTimeUtc)
        {
            var firstTimeIndex = _timeline.FirstIndex;

            // Find the first timestamp inside the retention window once for all sensors.
            while (firstTimeIndex < _timeline.EndIndex)
            {
                var segment = _timeline.GetSegment(firstTimeIndex, out var offset);

                if (segment[offset] >= minimumTimeUtc)
                {
                    break;
                }

                ++firstTimeIndex;
            }

            if (firstTimeIndex == _timeline.FirstIndex)
            {
                return;
            }

            _timeline.TrimBefore(firstTimeIndex);

            List<string> emptyHardware = null;

            // Trim all sensors of all hardware nodes, removing empty histories.
            foreach (var hardware in _histories)
            {
                List<string> emptySensors = null;

                // Trim all sensors of this hardware node, removing empty histories.
                foreach (var sensor in hardware.Value)
                {
                    sensor.Value.TrimBefore(firstTimeIndex);

                    if (sensor.Value.Count == 0)
                    {
                        (emptySensors ??= new List<string>()).Add(sensor.Key);
                    }
                }

                if (emptySensors != null)
                {
                    // Remove series whose last observation expired.
                    foreach (var sensorID in emptySensors)
                    {
                        hardware.Value.Remove(sensorID);
                    }
                }

                if (hardware.Value.Count == 0)
                {
                    (emptyHardware ??= new List<string>()).Add(hardware.Key);
                }
            }

            if (emptyHardware != null)
            {
                // Remove hardware groups with no remaining series.
                foreach (var hardwareID in emptyHardware)
                {
                    _histories.Remove(hardwareID);
                }
            }
        }

        /// <summary>
        /// Validates retention durations against the supported timeline range.
        /// </summary>
        /// <param name="duration">The requested duration.</param>
        /// <returns>The validated duration.</returns>
        private static TimeSpan ValidateDuration(TimeSpan duration)
        {
            return duration > TimeSpan.Zero
                 ? duration
                 : throw new ArgumentOutOfRangeException(nameof(duration));
        }

        #endregion
    }
}

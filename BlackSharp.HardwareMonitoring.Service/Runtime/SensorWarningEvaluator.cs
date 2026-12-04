// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;

namespace BlackSharp.HardwareMonitoring.Service.Runtime
{
    /// <summary>
    /// Maintains the active warning state from snapshots produced by service polling.
    /// </summary>
    public sealed class SensorWarningEvaluator
    {
        #region Fields

        /// <summary>
        /// Serializes rule changes and snapshot evaluation.
        /// </summary>
        private readonly object _sync = new();

        /// <summary>
        /// Contains identifiers of rules whose last usable reading crossed a threshold.
        /// </summary>
        private readonly HashSet<string> _activeRuleIDs = new(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Contains independent copies of configured rules.
        /// </summary>
        private IReadOnlyList<SensorWarningRule> _rules = Array.Empty<SensorWarningRule>();

        #endregion

        #region Public

        /// <summary>
        /// Replaces rules while retaining active state for unchanged rules.
        /// </summary>
        /// <param name="rules">The configured rules.</param>
        public void SetRules(IEnumerable<SensorWarningRule> rules)
        {
            lock (_sync)
            {
                var next = rules?.Where(rule => rule != null).Select(rule => rule.Clone()).ToArray()
                        ?? Array.Empty<SensorWarningRule>();

                var previous = _rules.ToDictionary(rule => rule.ID, StringComparer.OrdinalIgnoreCase);

                // Preserve active state only for unchanged, enabled rules.
                foreach (var ruleID in _activeRuleIDs.ToArray())
                {
                    var rule = next.FirstOrDefault(item =>
                        string.Equals(item.ID, ruleID, StringComparison.OrdinalIgnoreCase));

                    if (rule == null
                     || !rule.IsEnabled
                     || !previous.TryGetValue(ruleID, out var old)
                     || !string.Equals(rule.HardwareID, old.HardwareID, StringComparison.OrdinalIgnoreCase)
                     || !string.Equals(rule.SensorID  , old.SensorID  , StringComparison.OrdinalIgnoreCase)
                     || rule.Comparison != old.Comparison
                     || rule.Threshold != old.Threshold)
                    {
                        _activeRuleIDs.Remove(ruleID);
                    }
                }

                _rules = next;
            }
        }

        /// <summary>
        /// Evaluates one snapshot produced by the service poller.
        /// </summary>
        /// <param name="snapshot">The newly produced snapshot.</param>
        public void Evaluate(HardwareMonitorSnapshot snapshot)
        {
            if (snapshot == null)
            {
                return;
            }

            lock (_sync)
            {
                EvaluateCore(snapshot);
            }
        }

        /// <summary>
        /// Copies identifiers of currently active rules.
        /// </summary>
        /// <returns>An independent array of rule identifiers.</returns>
        public IReadOnlyList<string> GetActiveRuleIDs()
        {
            lock (_sync)
            {
                return _activeRuleIDs.ToArray();
            }
        }

        #endregion

        #region Private

        /// <summary>
        /// Updates active state from valid readings and clears state for removed sensors.
        /// </summary>
        /// <param name="snapshot">The hardware hierarchy to evaluate.</param>
        private void EvaluateCore(HardwareMonitorSnapshot snapshot)
        {
            // Evaluate each configured rule against its identified sensor.
            foreach (var rule in _rules)
            {
                if (!rule.IsEnabled)
                {
                    _activeRuleIDs.Remove(rule.ID);

                    continue;
                }

                var sensor = FindSensor(snapshot.Hardware, rule.HardwareID, rule.SensorID);

                if (sensor == null)
                {
                    _activeRuleIDs.Remove(rule.ID);

                    continue;
                }

                // A missing or stale reading retains the last evaluated warning state.
                if (sensor.IsStale
                 || !sensor.Value.HasValue
                 || double.IsNaN(sensor.Value.Value)
                 || double.IsInfinity(sensor.Value.Value))
                {
                    continue;
                }

                var breached = rule.Comparison == SensorWarningComparison.Above
                    ? sensor.Value.Value > rule.Threshold
                    : sensor.Value.Value < rule.Threshold;

                if (breached)
                {
                    _activeRuleIDs.Add(rule.ID);
                }
                else
                {
                    _activeRuleIDs.Remove(rule.ID);
                }
            }
        }

        /// <summary>
        /// Finds a sensor using the hardware and sensor identifiers.
        /// </summary>
        /// <param name="hardwareItems">The hardware level to inspect.</param>
        /// <param name="hardwareID">The owning hardware identifier.</param>
        /// <param name="sensorID">The sensor identifier.</param>
        /// <returns>The matching sensor, or <see langword="null"/>.</returns>
        private static SensorModel FindSensor(
            IReadOnlyList<HardwareModel> hardwareItems,
            string hardwareID,
            string sensorID)
        {
            // Search this level and its nested hardware for the identified sensor.
            foreach (var hardware in hardwareItems ?? Array.Empty<HardwareModel>())
            {
                if (hardware == null)
                {
                    continue;
                }

                if (string.Equals(hardware.HardwareID, hardwareID, StringComparison.OrdinalIgnoreCase))
                {
                    var sensor = (hardware.Sensors ?? Array.Empty<SensorModel>()).FirstOrDefault(item =>
                        item != null && string.Equals(item.SensorID, sensorID, StringComparison.OrdinalIgnoreCase));

                    if (sensor != null)
                    {
                        return sensor;
                    }
                }

                var nested = FindSensor(hardware.SubHardware, hardwareID, sensorID);

                if (nested != null)
                {
                    return nested;
                }
            }

            return null;
        }

        #endregion
    }
}

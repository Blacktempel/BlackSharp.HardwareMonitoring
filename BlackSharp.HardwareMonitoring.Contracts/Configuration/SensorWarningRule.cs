// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Configuration
{
    /// <summary>
    /// Defines a service-owned threshold for one identified sensor.
    /// </summary>
    public sealed class SensorWarningRule
    {
        #region Properties

        /// <summary>
        /// Gets or sets the stable rule identifier.
        /// </summary>
        public string ID { get; set; } = Guid.NewGuid().ToString("N");

        /// <summary>
        /// Gets or sets the owning hardware identifier.
        /// </summary>
        public string HardwareID { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the sensor identifier.
        /// </summary>
        public string SensorID { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the direction used to compare fresh readings.
        /// </summary>
        public SensorWarningComparison Comparison { get; set; }

        /// <summary>
        /// Gets or sets the threshold in the sensor's source unit.
        /// </summary>
        public double Threshold { get; set; }

        /// <summary>
        /// Gets or sets whether the service evaluates this rule.
        /// </summary>
        public bool IsEnabled { get; set; } = true;

        #endregion

        #region Public

        /// <summary>
        /// Copies this rule.
        /// </summary>
        /// <returns>An independent rule instance.</returns>
        public SensorWarningRule Clone()
        {
            return new SensorWarningRule
            {
                ID         = ID,
                HardwareID = HardwareID,
                SensorID   = SensorID,
                Comparison = Comparison,
                Threshold  = Threshold,
                IsEnabled  = IsEnabled,
            };
        }

        #endregion
    }
}

// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Telemetry;

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol
{
    /// <summary>
    /// Provides the sensor update model implementation used by the hardware monitoring system.
    /// </summary>
    public sealed class SensorUpdateModel
    {
        #region Properties

        /// <summary>
        /// Gets or sets the hardware identifier.
        /// </summary>
        public string HardwareID { get; init; } = string.Empty;

        /// <summary>
        /// Gets or sets the sensor.
        /// </summary>
        public SensorModel Sensor { get; init; }

        #endregion
    }
}

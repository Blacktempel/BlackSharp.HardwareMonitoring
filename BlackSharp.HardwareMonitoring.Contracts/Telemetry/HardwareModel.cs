// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Telemetry
{
    /// <summary>
    /// Provides the hardware model implementation used by the hardware monitoring system.
    /// </summary>
    public sealed class HardwareModel
    {
        #region Properties

        /// <summary>
        /// Gets or sets the hardware identifier.
        /// </summary>
        public string HardwareID { get; init; } = string.Empty;

        /// <summary>
        /// Gets or sets the name.
        /// </summary>
        public string Name { get; init; } = string.Empty;

        /// <summary>
        /// Gets or sets the hardware kind.
        /// </summary>
        public HardwareKind HardwareKind { get; init; }

        /// <summary>
        /// Gets or sets the manufacturer.
        /// </summary>
        public string Manufacturer { get; init; } = string.Empty;

        /// <summary>
        /// Gets or sets the model.
        /// </summary>
        public string Model { get; init; } = string.Empty;

        /// <summary>
        /// Gets or sets the serial number.
        /// </summary>
        public string SerialNumber { get; init; } = string.Empty;

        /// <summary>
        /// Gets or sets the information associated with this instance.
        /// </summary>
        public IReadOnlyList<InformationModel> Information { get; init; } = Array.Empty<InformationModel>();

        /// <summary>
        /// Gets or sets the state associated with this instance.
        /// </summary>
        public IReadOnlyList<HardwareStateModel> State { get; init; } = Array.Empty<HardwareStateModel>();

        /// <summary>
        /// Gets or sets the sensors associated with this instance.
        /// </summary>
        public IReadOnlyList<SensorModel> Sensors { get; init; } = Array.Empty<SensorModel>();

        /// <summary>
        /// Gets or sets the controls associated with this instance.
        /// </summary>
        public IReadOnlyList<ControlModel> Controls { get; init; } = Array.Empty<ControlModel>();

        /// <summary>
        /// Gets or sets the sub hardware associated with this instance.
        /// </summary>
        public IReadOnlyList<HardwareModel> SubHardware { get; init; } = Array.Empty<HardwareModel>();

        #endregion
    }
}

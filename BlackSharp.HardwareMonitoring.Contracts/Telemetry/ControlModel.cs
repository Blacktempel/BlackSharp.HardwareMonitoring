// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Telemetry
{
    /// <summary>
    /// Provides the control model implementation used by the hardware monitoring system.
    /// </summary>
    public sealed class ControlModel
    {
        #region Properties

        /// <summary>
        /// Gets or sets the control identifier.
        /// </summary>
        public string ControlID { get; init; } = string.Empty;

        /// <summary>
        /// Gets or sets the name.
        /// </summary>
        public string Name { get; init; } = string.Empty;

        /// <summary>
        /// Gets or sets the control kind.
        /// </summary>
        public ControlKind ControlKind { get; init; }

        /// <summary>
        /// Gets or sets a value indicating whether write can be performed.
        /// </summary>
        public bool CanWrite { get; init; }

        /// <summary>
        /// Gets or sets a value indicating whether the write restricted condition is present.
        /// </summary>
        public bool IsWriteRestricted { get; init; }

        /// <summary>
        /// Gets or sets the write safety note.
        /// </summary>
        public string WriteSafetyNote { get; init; } = string.Empty;

        /// <summary>
        /// Gets or sets a value indicating whether the fan control condition is present.
        /// </summary>
        public bool IsFanControl { get; init; }

        /// <summary>
        /// Gets or sets the sensor identifier.
        /// </summary>
        public string SensorID { get; init; } = string.Empty;

        /// <summary>
        /// Gets or sets the current duty percent.
        /// </summary>
        public double? CurrentDutyPercent { get; init; }

        /// <summary>
        /// Gets the configured manual target percentage, or <see langword="null"/> when it is unavailable.
        /// </summary>
        public double? ManualDutyPercent { get; init; }

        /// <summary>
        /// Gets or sets the current mode.
        /// </summary>
        public FanControlMode CurrentMode { get; init; }

        /// <summary>
        /// Gets or sets the supported modes associated with this instance.
        /// </summary>
        public IReadOnlyList<FanControlMode> SupportedModes { get; init; } = Array.Empty<FanControlMode>();

        /// <summary>
        /// Gets or sets a value indicating whether set manual duty can be performed.
        /// </summary>
        public bool CanSetManualDuty { get; init; }

        /// <summary>
        /// Gets or sets a value indicating whether set automatic mode can be performed.
        /// </summary>
        public bool CanSetAutomaticMode { get; init; }

        /// <summary>
        /// Gets or sets a value indicating whether set curve points can be performed.
        /// </summary>
        public bool CanSetCurvePoints { get; init; }

        /// <summary>
        /// Gets or sets a value indicating whether set configuration can be performed.
        /// </summary>
        public bool CanSetConfiguration { get; init; }

        #endregion
    }
}

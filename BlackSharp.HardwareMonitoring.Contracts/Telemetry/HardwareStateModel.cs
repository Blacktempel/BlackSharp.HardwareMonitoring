// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Telemetry
{
    /// <summary>
    /// Provides the hardware state model implementation used by the hardware monitoring system.
    /// </summary>
    public sealed class HardwareStateModel
    {
        #region Properties

        /// <summary>
        /// Gets or sets the state identifier.
        /// </summary>
        public string StateID { get; init; } = string.Empty;

        /// <summary>
        /// Gets or sets the name.
        /// </summary>
        public string Name { get; init; } = string.Empty;

        /// <summary>
        /// Gets or sets the state kind.
        /// </summary>
        public HardwareStateKind StateKind { get; init; }

        /// <summary>
        /// Gets or sets the value.
        /// </summary>
        public string Value { get; init; } = string.Empty;

        /// <summary>
        /// Gets or sets the raw value.
        /// </summary>
        public string RawValue { get; init; } = string.Empty;

        /// <summary>
        /// Gets or sets the children associated with this instance.
        /// </summary>
        public IReadOnlyList<HardwareStateModel> Children { get; init; } = Array.Empty<HardwareStateModel>();

        #endregion
    }
}

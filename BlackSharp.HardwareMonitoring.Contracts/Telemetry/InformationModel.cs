// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Telemetry
{
    /// <summary>
    /// Provides the information model implementation used by the hardware monitoring system.
    /// </summary>
    public sealed class InformationModel
    {
        #region Properties

        /// <summary>
        /// Gets or sets the information identifier.
        /// </summary>
        public string InformationID { get; init; } = string.Empty;

        /// <summary>
        /// Gets or sets the name.
        /// </summary>
        public string Name { get; init; } = string.Empty;

        /// <summary>
        /// Gets or sets the category.
        /// </summary>
        public string Category { get; init; } = string.Empty;

        /// <summary>
        /// Gets or sets the information kind.
        /// </summary>
        public HardwareInformationKind InformationKind { get; init; }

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
        public IReadOnlyList<InformationModel> Children { get; init; } = Array.Empty<InformationModel>();

        #endregion
    }
}

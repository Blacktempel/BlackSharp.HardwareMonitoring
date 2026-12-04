// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Telemetry;

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol
{
    /// <summary>
    /// Provides the hardware state update model implementation used by the hardware monitoring system.
    /// </summary>
    public sealed class HardwareStateUpdateModel
    {
        #region Properties

        /// <summary>
        /// Gets or sets the hardware identifier.
        /// </summary>
        public string HardwareID { get; init; } = string.Empty;

        /// <summary>
        /// Gets or sets the state associated with this instance.
        /// </summary>
        public IReadOnlyList<HardwareStateModel> State { get; init; } = Array.Empty<HardwareStateModel>();

        #endregion
    }
}

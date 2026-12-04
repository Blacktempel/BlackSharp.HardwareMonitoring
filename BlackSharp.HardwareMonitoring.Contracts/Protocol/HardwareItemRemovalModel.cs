// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol
{
    /// <summary>
    /// Provides the hardware item removal model implementation used by the hardware monitoring system.
    /// </summary>
    public sealed class HardwareItemRemovalModel
    {
        #region Properties

        /// <summary>
        /// Gets or sets the hardware identifier.
        /// </summary>
        public string HardwareID { get; init; } = string.Empty;

        /// <summary>
        /// Gets or sets the item identifier.
        /// </summary>
        public string ItemID { get; init; } = string.Empty;

        #endregion
    }
}

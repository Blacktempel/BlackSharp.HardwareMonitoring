// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol.Messages
{
    /// <summary>
    /// Identifies a fan control on a hardware device.
    /// </summary>
    public abstract class FanControlProtocolMessage : HardwareMonitorProtocolMessage
    {
        #region Properties

        /// <summary>
        /// Gets or sets the hardware identifier.
        /// </summary>
        public string HardwareID { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets the control identifier.
        /// </summary>
        public string ControlID { get; set; } = string.Empty;

        #endregion
    }
}

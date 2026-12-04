// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol
{
    /// <summary>
    /// Defines the contract for hardware monitor capabilities client operations.
    /// </summary>
    public interface IHardwareMonitorCapabilitiesClient : IHardwareMonitorClient
    {
        #region Properties

        /// <summary>
        /// Gets the capabilities.
        /// </summary>
        HardwareMonitorProtocolCapabilities Capabilities { get; }

        #endregion
    }
}

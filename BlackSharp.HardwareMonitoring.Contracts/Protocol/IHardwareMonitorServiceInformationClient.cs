// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol
{
    /// <summary>
    /// Provides information about the hardware-monitor service endpoint.
    /// </summary>
    public interface IHardwareMonitorServiceInformationClient : IHardwareMonitorClient
    {
        #region Properties

        /// <summary>
        /// Gets a user-readable description of the operating system running the service.
        /// </summary>
        string ServiceOperatingSystem { get; }

        #endregion
    }
}

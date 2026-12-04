// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol
{
    /// <summary>
    /// Provides the hardware monitor service configuration result implementation used by the hardware monitoring
    /// system.
    /// </summary>
    public sealed class HardwareMonitorServiceConfigurationResult
    {
        #region Properties

        /// <summary>
        /// Gets or sets the configuration.
        /// </summary>
        public HardwareMonitorServiceConfiguration Configuration { get; set; }

        /// <summary>
        /// Gets or sets the credentials associated with this instance.
        /// </summary>
        public IReadOnlyList<HardwareMonitorCredentialInfo> Credentials { get; set; } = Array.Empty<HardwareMonitorCredentialInfo>();

        #endregion
    }
}

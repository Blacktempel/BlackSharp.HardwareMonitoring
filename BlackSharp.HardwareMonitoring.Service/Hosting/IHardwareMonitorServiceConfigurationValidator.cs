// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Protocol;

namespace BlackSharp.HardwareMonitoring.Service.Hosting
{
    /// <summary>
    /// Defines additional configuration constraints enforced by a service host.
    /// </summary>
    public interface IHardwareMonitorServiceConfigurationValidator
    {
        #region Public

        /// <summary>
        /// Rejects configuration changes that violate host constraints.
        /// </summary>
        /// <param name="configuration">The requested service settings.</param>
        /// <exception cref="InvalidOperationException">The settings are not permitted by the host.</exception>
        void Validate(HardwareMonitorServiceConfiguration configuration);

        #endregion
    }
}

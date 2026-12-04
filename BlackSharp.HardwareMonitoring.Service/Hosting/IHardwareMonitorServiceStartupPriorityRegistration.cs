// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Configuration;

namespace BlackSharp.HardwareMonitoring.Service.Hosting
{
    /// <summary>
    /// Manages a service startup registration with a configurable scheduling priority.
    /// </summary>
    public interface IHardwareMonitorServiceStartupPriorityRegistration : IHardwareMonitorServiceStartupRegistration
    {
        #region Public

        /// <summary>
        /// Enables or disables the system-wide startup registration with a specified priority.
        /// </summary>
        /// <param name="enabled">Whether the service is registered to start with the operating system.</param>
        /// <param name="configurationPath">The service configuration file passed to the registered process.</param>
        /// <param name="priority">The scheduling priority to assign when enabling the registration.</param>
        void SetEnabled(bool enabled, string configurationPath, HardwareMonitorServiceStartupPriority priority);

        #endregion
    }
}

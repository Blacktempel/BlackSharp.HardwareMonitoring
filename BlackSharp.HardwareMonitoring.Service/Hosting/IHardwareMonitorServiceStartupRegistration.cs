// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Service.Hosting
{
    /// <summary>
    /// Manages the operating-system startup registration of the hardware monitor service.
    /// </summary>
    public interface IHardwareMonitorServiceStartupRegistration
    {
        #region Public

        /// <summary>
        /// Enables or disables the system-wide startup registration.
        /// </summary>
        /// <param name="enabled">
        /// <see langword="true"/> to start the service with the operating system; otherwise, <see langword="false"/>.
        /// </param>
        /// <param name="configurationPath">The service configuration file passed to the registered process.</param>
        void SetEnabled(bool enabled, string configurationPath);

        #endregion
    }
}

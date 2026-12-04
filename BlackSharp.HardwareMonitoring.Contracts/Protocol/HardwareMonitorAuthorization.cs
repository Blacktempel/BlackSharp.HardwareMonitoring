// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol
{
    /// <summary>
    /// Provides the hardware monitor authorization implementation used by the hardware monitoring system.
    /// </summary>
    public static class HardwareMonitorAuthorization
    {
        #region Public

        /// <summary>
        /// Retrieves permissions.
        /// </summary>
        /// <param name="role">The role used by the operation.</param>
        /// <returns>The requested permissions.</returns>
        public static HardwareMonitorPermissions GetPermissions(HardwareMonitorAccessRole role)
        {
            return role switch
            {
                HardwareMonitorAccessRole.Local         => HardwareMonitorPermissions.All,
                HardwareMonitorAccessRole.Administrator => HardwareMonitorPermissions.All,
                HardwareMonitorAccessRole.User          => HardwareMonitorPermissions.User,
                _                                       => HardwareMonitorPermissions.None,
            };
        }

        #endregion
    }
}

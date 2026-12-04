// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Configuration;

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol
{
    /// <summary>
    /// Defines the contract for authorized hardware monitor client operations.
    /// </summary>
    public interface IAuthorizedHardwareMonitorClient : IHardwareMonitorClient
    {
        #region Properties

        /// <summary>
        /// Gets the access role.
        /// </summary>
        HardwareMonitorAccessRole AccessRole { get; }

        /// <summary>
        /// Gets the permissions.
        /// </summary>
        HardwareMonitorPermissions Permissions { get; }

        /// <summary>
        /// Gets the service update interval.
        /// </summary>
        TimeSpan ServiceUpdateInterval { get; }

        /// <summary>
        /// Gets the optional update-interval overrides for individual hardware categories.
        /// </summary>
        HardwareCategoryUpdateIntervals HardwareCategoryUpdateIntervals { get; }

        #endregion
    }
}

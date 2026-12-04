// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Configuration;

namespace BlackSharp.HardwareMonitoring.Service.Hosting
{
    /// <summary>
    /// Defines the contract for hardware monitor service options persistence operations.
    /// </summary>
    public interface IHardwareMonitorServiceOptionsPersistence
    {
        #region Public

        /// <summary>
        /// Processes save for the hardware monitor service options persistence component.
        /// </summary>
        /// <param name="options">The options that control the operation.</param>
        void Save(HardwareMonitorServiceOptions options);

        #endregion
    }
}

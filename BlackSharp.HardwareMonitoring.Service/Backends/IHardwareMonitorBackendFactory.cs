// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Configuration;

namespace BlackSharp.HardwareMonitoring.Service.Backends
{
    /// <summary>
    /// Defines the contract for hardware monitor backend operations.
    /// </summary>
    public interface IHardwareMonitorBackendFactory
    {
        #region Properties

        /// <summary>
        /// Gets the stable identifier associated with this instance.
        /// </summary>
        string ID { get; }

        #endregion

        #region Public

        /// <summary>
        /// Processes create for the hardware monitor backend component.
        /// </summary>
        /// <param name="options">The options that control the operation.</param>
        /// <returns>The value produced by create.</returns>
        IHardwareMonitorBackend Create(HardwareMonitorServiceOptions options);

        #endregion
    }
}

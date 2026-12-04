// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Service.Runtime
{
    /// <summary>
    /// Exposes the current demand for hardware updates from subscribers.
    /// </summary>
    public interface IHardwareMonitorPollingDemand
    {
        #region Properties

        /// <summary>
        /// Gets whether at least one client has an active hardware subscription.
        /// </summary>
        bool HasSubscribers { get; }

        #endregion
    }
}

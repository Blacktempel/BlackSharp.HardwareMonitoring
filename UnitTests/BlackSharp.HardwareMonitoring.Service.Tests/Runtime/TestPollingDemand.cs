// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Service.Runtime;

namespace BlackSharp.HardwareMonitoring.Service.Tests.Runtime
{
    /// <summary>
    /// Supplies subscriber demand.
    /// </summary>
    internal sealed class TestPollingDemand : IHardwareMonitorPollingDemand
    {
        #region Fields

        /// <summary>
        /// Stores the subscriber state shared by the test and the polling loop.
        /// </summary>
        private volatile bool _hasSubscribers;

        #endregion

        #region Properties

        /// <summary>
        /// Gets or sets whether test subscribers require hardware polling.
        /// </summary>
        public bool HasSubscribers
        {
            get => _hasSubscribers;
            set => _hasSubscribers = value;
        }

        #endregion
    }
}

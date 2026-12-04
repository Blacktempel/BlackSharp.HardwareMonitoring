// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Configuration;

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol
{
    /// <summary>
    /// Defines the contract for configurable hardware monitor client operations.
    /// </summary>
    public interface IConfigurableHardwareMonitorClient : IHardwareMonitorClient
    {
        #region Properties

        /// <summary>
        /// Gets the connection options.
        /// </summary>
        HardwareMonitorConnectionOptions ConnectionOptions { get; }

        /// <summary>
        /// Gets or sets the update interval.
        /// </summary>
        TimeSpan UpdateInterval { get; set; }

        /// <summary>
        /// Gets or sets the rediscovery interval.
        /// </summary>
        TimeSpan? RediscoveryInterval { get; set; }

        #endregion

        #region Public

        /// <summary>
        /// Applies connection options.
        /// </summary>
        /// <param name="connectionOptions">The connection options used by the operation.</param>
        void ApplyConnectionOptions(HardwareMonitorConnectionOptions connectionOptions);

        #endregion
    }
}

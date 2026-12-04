// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Protocol;

namespace BlackSharp.HardwareMonitoring.Contracts.Configuration
{
    /// <summary>
    /// Provides the hardware monitor connection profile implementation used by the hardware monitoring system.
    /// </summary>
    public sealed class HardwareMonitorConnectionProfile
    {
        #region Properties

        /// <summary>
        /// Gets or sets the stable identifier associated with this instance.
        /// </summary>
        public string                             ID                  { get; set; } = Guid.NewGuid().ToString("N");

        /// <summary>
        /// Gets or sets the name.
        /// </summary>
        public string                             Name                { get; set; } = string.Empty;

        /// <summary>
        /// Gets or sets a value indicating whether the enabled condition is present.
        /// </summary>
        public bool                               IsEnabled           { get; set; } = true;

        /// <summary>
        /// Gets or sets the connection options.
        /// </summary>
        public HardwareMonitorConnectionOptions   ConnectionOptions   { get; set; } = new();

        /// <summary>
        /// Gets or sets the subscription options.
        /// </summary>
        public HardwareMonitorSubscriptionOptions SubscriptionOptions { get; set; }

        #endregion

        #region Public

        /// <summary>
        /// Processes clone for the hardware monitor connection profile component.
        /// </summary>
        /// <returns>The value produced by clone.</returns>
        public HardwareMonitorConnectionProfile Clone()
        {
            return new HardwareMonitorConnectionProfile
            {
                ID                  = ID,
                Name                = Name,
                IsEnabled           = IsEnabled,
                ConnectionOptions   = ConnectionOptions?.Clone() ?? new HardwareMonitorConnectionOptions(),
                SubscriptionOptions = SubscriptionOptions?.Clone(),
            };
        }

        #endregion
    }
}

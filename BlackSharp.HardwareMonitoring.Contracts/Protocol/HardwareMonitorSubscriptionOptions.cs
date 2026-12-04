// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Configuration;

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol
{
    /// <summary>
    /// Specifies configuration used by the hardware monitor subscription component.
    /// </summary>
    public sealed class HardwareMonitorSubscriptionOptions
    {
        #region Properties

        /// <summary>
        /// Gets or sets the update mode.
        /// </summary>
        public HardwareMonitorUpdateMode UpdateMode { get; init; } = HardwareMonitorUpdateMode.Delta;

        /// <summary>
        /// Gets or sets the update interval.
        /// </summary>
        public TimeSpan UpdateInterval { get; init; } = TimeSpan.FromSeconds(1);

        /// <summary>
        /// Gets or sets the rediscovery interval.
        /// </summary>
        public TimeSpan? RediscoveryInterval { get; init; }

        /// <summary>
        /// Gets or sets the include hidden sensors.
        /// </summary>
        public bool IncludeHiddenSensors { get; init; }

        /// <summary>
        /// Gets or sets the hardware options.
        /// </summary>
        public HardwareMonitorHardwareOptions HardwareOptions { get; init; } = new();

        #endregion

        #region Public

        /// <summary>
        /// Processes clone for the hardware monitor subscription component.
        /// </summary>
        /// <returns>The value produced by clone.</returns>
        public HardwareMonitorSubscriptionOptions Clone()
        {
            return new HardwareMonitorSubscriptionOptions
            {
                UpdateMode           = UpdateMode,
                UpdateInterval       = UpdateInterval,
                RediscoveryInterval  = RediscoveryInterval,
                IncludeHiddenSensors = IncludeHiddenSensors,
                HardwareOptions      = HardwareMonitorHardwareOptions.CloneOrDefault(HardwareOptions),
            };
        }

        /// <summary>
        /// Retrieves effective rediscovery interval.
        /// </summary>
        /// <returns>The requested effective rediscovery interval.</returns>
        public TimeSpan GetEffectiveRediscoveryInterval()
        {
            return RediscoveryInterval ?? TimeSpan.FromTicks(checked(UpdateInterval.Ticks * 2));
        }

        #endregion
    }
}

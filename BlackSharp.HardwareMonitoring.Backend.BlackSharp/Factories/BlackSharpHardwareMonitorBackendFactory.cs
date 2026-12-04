// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Backend.BlackSharp.Backends;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Service.Backends;

namespace BlackSharp.HardwareMonitoring.Backend.BlackSharp.Factories
{
    /// <summary>
    /// Creates black sharp hardware monitor backend instances from the available platform data.
    /// </summary>
    public sealed class BlackSharpHardwareMonitorBackendFactory : IHardwareMonitorBackendFactory
    {
        #region Properties

        /// <inheritdoc/>
        public string ID => BlackSharpHardwareMonitorBackend.BackendID;

        #endregion

        #region Public

        /// <inheritdoc/>
        public IHardwareMonitorBackend Create(HardwareMonitorServiceOptions options)
        {
            if (options == null)
            {
                throw new ArgumentNullException(nameof(options));
            }

            return new BlackSharpHardwareMonitorBackend(options)
            {
                HardwareOptions      = HardwareMonitorHardwareOptions.CloneWithProviderRediscoveryDefaults(
                    options.HardwareOptions,
                    options.RediscoveryInterval),
                IncludeHiddenSensors = options.IncludeHiddenSensors,
                RediscoveryInterval  = options.RediscoveryInterval
                    ?? new HardwareMonitorSubscriptionOptions()
                        .GetEffectiveRediscoveryInterval(),
            };
        }

        #endregion
    }
}

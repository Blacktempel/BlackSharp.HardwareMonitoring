// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Driver.Logging;
using BlackSharp.Hardware;
using BlackSharp.Hardware.Abstractions.Logging;
using BlackSharp.Hardware.Constants;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using HardwareMonitorEngine = BlackSharp.Hardware.HardwareMonitor;

namespace BlackSharp.HardwareMonitoring.Backend.BlackSharp.Factories
{
    /// <summary>
    /// Configures hardware providers for a BlackSharp monitor instance.
    /// </summary>
    internal static class BlackSharpHardwareMonitorBuilderFactory
    {
        #region Internal

        /// <summary>
        /// Creates monitor builder.
        /// </summary>
        /// <param name="hardwareOptions">The hardware options used by the operation.</param>
        /// <param name="includeHiddenSensors">Whether hidden sensors should be included.</param>
        /// <param name="logDirectory">The service log directory, or <see langword="null"/> for standalone use.</param>
        /// <param name="rediscoveryInterval">The configured hardware rediscovery interval.</param>
        /// <returns>A configured monitor builder.</returns>
        internal static HardwareMonitorBuilder Create(
            HardwareMonitorHardwareOptions hardwareOptions,
            bool includeHiddenSensors,
            string logDirectory,
            TimeSpan rediscoveryInterval)
        {
            // Clone the caller-owned options before normalizing values for the monitor instance.
            hardwareOptions = HardwareMonitorHardwareOptions.CloneOrDefault(hardwareOptions);

            var builder = HardwareMonitorEngine.Create();

            builder.WithDriverOptions(options =>
            {
                options.LogFilePath = logDirectory == null ? null : Path.Combine(logDirectory, DriverLog.LogFileName);
            });

            builder.WithRediscoveryInterval(rediscoveryInterval);

            var providerIntervals = hardwareOptions.ProviderRediscoveryIntervals;

            providerIntervals.Validate();

            builder.WithProviderRediscoveryInterval(HardwareMonitorProviderNames.Battery     , providerIntervals.Battery     )
                   .WithProviderRediscoveryInterval(HardwareMonitorProviderNames.Chipset     , providerIntervals.Chipset     )
                   .WithProviderRediscoveryInterval(HardwareMonitorProviderNames.GPU         , providerIntervals.GPU         )
                   .WithProviderRediscoveryInterval(HardwareMonitorProviderNames.Memory      , providerIntervals.Memory      )
                   .WithProviderRediscoveryInterval(HardwareMonitorProviderNames.PowerMonitor, providerIntervals.PowerMonitor)
                   .WithProviderRediscoveryInterval(HardwareMonitorProviderNames.UPS         , providerIntervals.UPS         );

            builder.WithSensorLifecycle(options =>
            {
                options.MissingValueRemovalThreshold = hardwareOptions.MissingSensorValueRemovalThreshold;
                options.MissingValueStaleThreshold   = hardwareOptions.MissingSensorValueStaleThreshold;
            });

            if (hardwareOptions.IncludeACPI)
            {
                builder.WithACPI(options =>
                {
                    options.LogFilePath = GetHardwareLogFilePath(logDirectory, HardwareAssemblyLogging.ACPI);
                });
            }

            if (hardwareOptions.IncludeSMBIOS)
            {
                builder.WithSMBIOS(options =>
                {
                    options.LogFilePath = GetHardwareLogFilePath(logDirectory, HardwareAssemblyLogging.SMBIOS);
                });
            }

            if (hardwareOptions.IncludeBattery)
            {
                builder.WithBattery(options =>
                {
                    options.LogFilePath = GetHardwareLogFilePath(logDirectory, HardwareAssemblyLogging.Battery);
                });
            }

            if (hardwareOptions.IncludeUPS)
            {
                builder.WithUPS(options =>
                {
                    options.LogFilePath = GetHardwareLogFilePath(logDirectory, HardwareAssemblyLogging.UPS);
                });
            }

            if (hardwareOptions.IncludeChipset)
            {
                builder.WithChipset(options =>
                {
                    options.LogFilePath = GetHardwareLogFilePath(logDirectory, HardwareAssemblyLogging.Chipset);
                });
            }

            if (hardwareOptions.IncludeCPU)
            {
                builder.WithCPU(options =>
                {
                    options.LogFilePath = GetHardwareLogFilePath(logDirectory, HardwareAssemblyLogging.CPU);
                });
            }

            if (hardwareOptions.IncludeDisplay)
            {
                builder.WithDisplay(options =>
                {
                    options.EnableVCPQueries = hardwareOptions.IncludeDisplayVCPValues;
                    options.LogFilePath      = GetHardwareLogFilePath(logDirectory, HardwareAssemblyLogging.Display);
                });
            }

            if (hardwareOptions.IncludeCooler)
            {
                builder.WithCooler(options =>
                {
                    options.EnableFanControlWrites = true;
                    options.LogFilePath            = GetHardwareLogFilePath(logDirectory, HardwareAssemblyLogging.Cooler);
                });
            }

            if (hardwareOptions.IncludeGPU)
            {
                builder.WithGPU(options =>
                {
                    options.EnableFanControlWrites = true;
                    options.LogFilePath            = GetHardwareLogFilePath(logDirectory, HardwareAssemblyLogging.GPU);
                });
            }

            if (hardwareOptions.IncludeMemory)
            {
                builder.WithMemory(options =>
                {
                    options.ProbeUnknownSMBusControllers = hardwareOptions.ProbeUnknownMemorySMBusControllers;
                    options.LogFilePath                  = GetHardwareLogFilePath(logDirectory, HardwareAssemblyLogging.Memory);
                });
            }

            if (hardwareOptions.IncludeStorage)
            {
                builder.WithStorage(options =>
                {
                    options.SmartUpdateCycleInterval    = Math.Max(1, hardwareOptions.SmartUpdateCycleInterval);
                    options.EnableStorageSpacesHardware = hardwareOptions.IncludeStorageSpaces;
                    options.ExcludeUsbDevices           = hardwareOptions.ExcludeUsbDevices;
                    options.LogFilePath                 = GetHardwareLogFilePath(logDirectory, HardwareAssemblyLogging.Storage);
                });
            }

            if (hardwareOptions.IncludeNetwork)
            {
                // Public options express exclusions while the network provider expresses
                // inclusions, hence the deliberate inversion below.
                builder.WithNetwork(
                    options =>
                    {
                        options.IncludeInactiveInterfaces       = !hardwareOptions.ExcludeInactiveNetworkAdapters;
                        options.IncludeVirtualInterfaces        = !hardwareOptions.ExcludeVirtualNetworkAdapters;
                        options.IncludeHiddenOrFilterInterfaces = !hardwareOptions.ExcludeHiddenOrFilterNetworkAdapters;
                        options.LogFilePath                     = GetHardwareLogFilePath(logDirectory, HardwareAssemblyLogging.Network);
                    });
            }

            if (hardwareOptions.IncludeEmbeddedController
             || hardwareOptions.IncludeOther
             || hardwareOptions.IncludeSuperIO)
            {
                // Both mainboard providers share one builder stage and one write-policy surface.
                builder.WithMainboard(
                    options =>
                    {
                        options.IncludeHiddenSensors                = includeHiddenSensors;
                        options.IncludeEmbeddedController           = hardwareOptions.IncludeEmbeddedController;
                        options.IncludeOther                        = hardwareOptions.IncludeOther;
                        options.IncludeSuperIO                      = hardwareOptions.IncludeSuperIO;
                        options.EnableFanControlWrites              = true;
                        options.EnableFanCurveWrites                = true;
                        options.EnableFanControlConfigurationWrites = true;
                        options.LogFilePath                         = GetHardwareLogFilePath(logDirectory, HardwareAssemblyLogging.Hardware          );
                        options.EmbeddedControllerLogFilePath       = GetHardwareLogFilePath(logDirectory, HardwareAssemblyLogging.EmbeddedController);
                        options.SuperIOLogFilePath                  = GetHardwareLogFilePath(logDirectory, HardwareAssemblyLogging.SuperIO           );
                    });
            }

            if (hardwareOptions.IncludeAuxiliaryControllers)
            {
                builder.WithAuxiliaryControllers(options =>
                {
                    options.LogFilePath = GetHardwareLogFilePath(logDirectory, HardwareAssemblyLogging.AuxiliaryControllers);
                });
            }

            if (hardwareOptions.IncludePowerMonitor)
            {
                builder.WithPowerMonitor(options =>
                {
                    options.EnableFanControlWrites = true;
                    options.LogFilePath            = GetHardwareLogFilePath(logDirectory, HardwareAssemblyLogging.PowerMonitor);
                });
            }

            if (hardwareOptions.IncludePSU)
            {
                builder.WithPSU(options =>
                {
                    options.EnableFanControlWrites = true;
                    options.LogFilePath            = GetHardwareLogFilePath(logDirectory, HardwareAssemblyLogging.PSU);
                });
            }

            return builder;
        }

        #endregion

        #region Private

        /// <summary>
        /// Resolves an assembly log file beneath the service log directory.
        /// </summary>
        /// <param name="logDirectory">The service log directory.</param>
        /// <param name="fileName">The assembly-specific log file name.</param>
        /// <returns>The configured file path, or <see langword="null"/> for standalone use.</returns>
        private static string GetHardwareLogFilePath(string logDirectory, string fileName)
        {
            return logDirectory == null ? null : Path.Combine(logDirectory, HardwareAssemblyLogging.LogDirectoryName, fileName);
        }

        #endregion
    }
}

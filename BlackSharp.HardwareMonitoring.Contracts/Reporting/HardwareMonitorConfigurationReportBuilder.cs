// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Utilities;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using System.Globalization;
using System.Text;

namespace BlackSharp.HardwareMonitoring.Contracts.Reporting
{
    /// <summary>
    /// Provides the hardware monitor configuration report builder implementation used by the hardware monitoring
    /// system.
    /// </summary>
    public static class HardwareMonitorConfigurationReportBuilder
    {
        #region Fields

        /// <summary>
        /// Defines the fixed empty value value used by this component.
        /// </summary>
        private const string EmptyValue = "(empty)";

        /// <summary>
        /// Defines the fixed null value value used by this component.
        /// </summary>
        private const string NullValue  = "(null)";

        #endregion

        #region Public

        /// <summary>
        /// Processes append client configuration for the hardware monitor configuration report builder component.
        /// </summary>
        /// <param name="reportText">The report text used by the operation.</param>
        /// <param name="connectionOptions">The connection options used by the operation.</param>
        /// <param name="subscriptionOptions">The subscription options used by the operation.</param>
        /// <returns>The value produced by append client configuration.</returns>
        public static string AppendClientConfiguration(
            string reportText,
            HardwareMonitorConnectionOptions connectionOptions,
            HardwareMonitorSubscriptionOptions subscriptionOptions)
        {
            return AppendClientConfiguration(reportText, connectionOptions, subscriptionOptions, null, null);
        }

        /// <summary>
        /// Processes append client configuration for the hardware monitor configuration report builder component.
        /// </summary>
        /// <param name="reportText">The report text used by the operation.</param>
        /// <param name="connectionOptions">The connection options used by the operation.</param>
        /// <param name="subscriptionOptions">The subscription options used by the operation.</param>
        /// <param name="timingDiagnostics">The timing diagnostics used by the operation.</param>
        /// <param name="options">The report options used by the operation.</param>
        /// <returns>The value produced by append client configuration.</returns>
        public static string AppendClientConfiguration(
            string reportText,
            HardwareMonitorConnectionOptions connectionOptions,
            HardwareMonitorSubscriptionOptions subscriptionOptions,
            HardwareMonitorClientTimingDiagnostics timingDiagnostics,
            HardwareMonitorReportOptions options)
        {
            var builder = new StringBuilder();

            AppendClientConfiguration(builder, connectionOptions, subscriptionOptions, timingDiagnostics, options);

            return InsertConfigurationAfterExecutionContext(reportText, builder.ToString());
        }

        /// <summary>
        /// Processes append service configuration for the hardware monitor configuration report builder component.
        /// </summary>
        /// <param name="reportText">The report text used by the operation.</param>
        /// <param name="serviceOptions">The service options used by the operation.</param>
        /// <returns>The value produced by append service configuration.</returns>
        public static string AppendServiceConfiguration(string reportText, HardwareMonitorServiceOptions serviceOptions)
        {
            return AppendServiceConfiguration(reportText, serviceOptions, null, null);
        }

        /// <summary>
        /// Processes append service configuration for the hardware monitor configuration report builder component.
        /// </summary>
        /// <param name="reportText">The report text used by the operation.</param>
        /// <param name="serviceOptions">The service options used by the operation.</param>
        /// <param name="timingDiagnostics">The timing diagnostics used by the operation.</param>
        /// <param name="options">The report options used by the operation.</param>
        /// <returns>The value produced by append service configuration.</returns>
        public static string AppendServiceConfiguration(
            string reportText,
            HardwareMonitorServiceOptions serviceOptions,
            HardwareMonitorServiceTimingDiagnostics timingDiagnostics,
            HardwareMonitorReportOptions options)
        {
            var builder = new StringBuilder();

            AppendServiceConfiguration(builder, serviceOptions, timingDiagnostics, options);

            return InsertConfigurationAfterExecutionContext(reportText, builder.ToString());
        }

        /// <summary>
        /// Builds client configuration.
        /// </summary>
        /// <param name="connectionOptions">The connection options used by the operation.</param>
        /// <param name="subscriptionOptions">The subscription options used by the operation.</param>
        /// <returns>The constructed client configuration value.</returns>
        public static string BuildClientConfiguration(
            HardwareMonitorConnectionOptions connectionOptions,
            HardwareMonitorSubscriptionOptions subscriptionOptions)
        {
            var builder = new StringBuilder();

            AppendClientConfiguration(builder, connectionOptions, subscriptionOptions, null, null);

            return builder.ToString();
        }

        /// <summary>
        /// Builds service configuration.
        /// </summary>
        /// <param name="serviceOptions">The service options used by the operation.</param>
        /// <returns>The constructed service configuration value.</returns>
        public static string BuildServiceConfiguration(HardwareMonitorServiceOptions serviceOptions)
        {
            var builder = new StringBuilder();

            AppendServiceConfiguration(builder, serviceOptions, null, null);

            return builder.ToString();
        }

        #endregion

        #region Private

        /// <summary>
        /// Processes append client configuration for the hardware monitor configuration report builder component.
        /// </summary>
        /// <param name="builder">The builder used by the operation.</param>
        /// <param name="connectionOptions">The connection options used by the operation.</param>
        /// <param name="subscriptionOptions">The subscription options used by the operation.</param>
        /// <param name="timingDiagnostics">The timing diagnostics used by the operation.</param>
        /// <param name="options">The report options used by the operation.</param>
        private static void AppendClientConfiguration(
            StringBuilder builder,
            HardwareMonitorConnectionOptions connectionOptions,
            HardwareMonitorSubscriptionOptions subscriptionOptions,
            HardwareMonitorClientTimingDiagnostics timingDiagnostics,
            HardwareMonitorReportOptions options)
        {
            builder.AppendLine("HardwareMonitorClientConfiguration");
            StringBuilderUtilities.AppendLine(builder, 1, "ConnectionOptions");

            if (connectionOptions == null)
            {
                StringBuilderUtilities.AppendLine(builder, 2, NullValue);
            }
            else
            {
                // Authentication material must never appear in support reports, even when other connection data is shown.
                StringBuilderUtilities.AppendLine(builder, 2, nameof(connectionOptions.Host                           ) + ": " + FormatText(options?.IncludeComputerName == true ? connectionOptions.Host : null)  );
                StringBuilderUtilities.AppendLine(builder, 2, nameof(connectionOptions.Port                           ) + ": " + connectionOptions.Port.ToString(CultureInfo.InvariantCulture)                     );
                StringBuilderUtilities.AppendLine(builder, 2, nameof(connectionOptions.AuthenticationToken            ) + ": " + RedactSecret(connectionOptions.AuthenticationToken)                               );
                StringBuilderUtilities.AppendLine(builder, 2, nameof(connectionOptions.UseTLS                         ) + ": " + connectionOptions.UseTLS                                                          );
                StringBuilderUtilities.AppendLine(builder, 2, nameof(connectionOptions.AllowUntrustedServerCertificate) + ": " + connectionOptions.AllowUntrustedServerCertificate                                 );
                StringBuilderUtilities.AppendLine(builder, 2, nameof(connectionOptions.MaximumConnectionAttempts      ) + ": " + connectionOptions.MaximumConnectionAttempts.ToString(CultureInfo.InvariantCulture));
            }

            StringBuilderUtilities.AppendLine(builder, 1, "SubscriptionOptions");

            if (subscriptionOptions == null)
            {
                // Keep an explicit null section so omitted options are distinguishable from default values.
                StringBuilderUtilities.AppendLine(builder, 2, NullValue);

                return;
            }

            StringBuilderUtilities.AppendLine(builder, 2, nameof(subscriptionOptions.UpdateMode          ) + ": " + subscriptionOptions.UpdateMode          );
            StringBuilderUtilities.AppendLine(builder, 2, nameof(subscriptionOptions.UpdateInterval      ) + ": " + subscriptionOptions.UpdateInterval      );
            StringBuilderUtilities.AppendLine(builder, 2, "RediscoveryInterval: " + subscriptionOptions.GetEffectiveRediscoveryInterval()                   );
            StringBuilderUtilities.AppendLine(builder, 2, nameof(subscriptionOptions.IncludeHiddenSensors) + ": " + subscriptionOptions.IncludeHiddenSensors);
            StringBuilderUtilities.AppendLine(builder, 2, "HardwareOptions"                                                                                 );

            AppendHardwareOptions(builder, 3, subscriptionOptions.HardwareOptions);

            AppendClientTimingDiagnostics(builder, timingDiagnostics);
        }

        /// <summary>
        /// Processes append client timing diagnostics for the hardware monitor configuration report builder component.
        /// </summary>
        /// <param name="builder">The builder used by the operation.</param>
        /// <param name="diagnostics">The diagnostics used by the operation.</param>
        private static void AppendClientTimingDiagnostics(StringBuilder builder, HardwareMonitorClientTimingDiagnostics diagnostics)
        {
            StringBuilderUtilities.AppendLine(builder, 1, "TimingDiagnostics");

            // Keep client request and delivery phases separate so reports reveal where update time
            // is spent; unavailable measurements remain explicit null values.
            if (diagnostics == null)
            {
                StringBuilderUtilities.AppendLine(builder, 2, NullValue);

                return;
            }

            StringBuilderUtilities.AppendLine(builder, 2, nameof(diagnostics.LastEnsureConnectedDurationMilliseconds          ) + ": " + FormatNullableInt64(diagnostics.LastEnsureConnectedDurationMilliseconds            ));
            StringBuilderUtilities.AppendLine(builder, 2, nameof(diagnostics.LastLocalServiceStartupDurationMilliseconds      ) + ": " + FormatNullableInt64(diagnostics.LastLocalServiceStartupDurationMilliseconds        ));
            StringBuilderUtilities.AppendLine(builder, 2, nameof(diagnostics.LastLocalServiceInitialProbeDurationMilliseconds ) + ": " + FormatNullableInt64(diagnostics.LastLocalServiceInitialProbeDurationMilliseconds   ));
            StringBuilderUtilities.AppendLine(builder, 2, nameof(diagnostics.LastLocalServiceProbeAttemptCount                ) + ": " + diagnostics.LastLocalServiceProbeAttemptCount.ToString(CultureInfo.InvariantCulture));
            StringBuilderUtilities.AppendLine(builder, 2, nameof(diagnostics.LastLocalServiceProbeConnectTimeoutMilliseconds  ) + ": " + FormatNullableInt64(diagnostics.LastLocalServiceProbeConnectTimeoutMilliseconds    ));
            StringBuilderUtilities.AppendLine(builder, 2, nameof(diagnostics.LastLocalServiceProcessStartDurationMilliseconds ) + ": " + FormatNullableInt64(diagnostics.LastLocalServiceProcessStartDurationMilliseconds   ));
            StringBuilderUtilities.AppendLine(builder, 2, nameof(diagnostics.LastLocalServiceReachableWaitDurationMilliseconds) + ": " + FormatNullableInt64(diagnostics.LastLocalServiceReachableWaitDurationMilliseconds  ));
            StringBuilderUtilities.AppendLine(builder, 2, nameof(diagnostics.LastConnectDurationMilliseconds                  ) + ": " + FormatNullableInt64(diagnostics.LastConnectDurationMilliseconds                    ));
            StringBuilderUtilities.AppendLine(builder, 2, nameof(diagnostics.LastTcpConnectDurationMilliseconds               ) + ": " + FormatNullableInt64(diagnostics.LastTcpConnectDurationMilliseconds                 ));
            StringBuilderUtilities.AppendLine(builder, 2, nameof(diagnostics.LastTcpConnectTimeoutMilliseconds                ) + ": " + FormatNullableInt64(diagnostics.LastTcpConnectTimeoutMilliseconds                  ));
            StringBuilderUtilities.AppendLine(builder, 2, nameof(diagnostics.LastHelloRoundTripDurationMilliseconds           ) + ": " + FormatNullableInt64(diagnostics.LastHelloRoundTripDurationMilliseconds             ));
            StringBuilderUtilities.AppendLine(builder, 2, nameof(diagnostics.LastRequestKind                                  ) + ": " + FormatText(diagnostics.LastRequestKind)                                             );
            StringBuilderUtilities.AppendLine(builder, 2, nameof(diagnostics.LastRequestRoundTripDurationMilliseconds         ) + ": " + FormatNullableInt64(diagnostics.LastRequestRoundTripDurationMilliseconds           ));
            StringBuilderUtilities.AppendLine(builder, 2, nameof(diagnostics.LastRequestWriteDurationMilliseconds             ) + ": " + FormatNullableInt64(diagnostics.LastRequestWriteDurationMilliseconds               ));
            StringBuilderUtilities.AppendLine(builder, 2, nameof(diagnostics.LastResponseReadDurationMilliseconds             ) + ": " + FormatNullableInt64(diagnostics.LastResponseReadDurationMilliseconds               ));
            StringBuilderUtilities.AppendLine(builder, 2, nameof(diagnostics.LastProtocolSerializationDurationMilliseconds    ) + ": " + FormatNullableInt64(diagnostics.LastProtocolSerializationDurationMilliseconds      ));
            StringBuilderUtilities.AppendLine(builder, 2, nameof(diagnostics.LastProtocolDeserializationDurationMilliseconds  ) + ": " + FormatNullableInt64(diagnostics.LastProtocolDeserializationDurationMilliseconds    ));
            StringBuilderUtilities.AppendLine(builder, 2, nameof(diagnostics.LastProtocolWriteMessageSizeBytes                ) + ": " + FormatNullableInt64(diagnostics.LastProtocolWriteMessageSizeBytes                  ));
            StringBuilderUtilities.AppendLine(builder, 2, nameof(diagnostics.LastProtocolReadMessageSizeBytes                 ) + ": " + FormatNullableInt64(diagnostics.LastProtocolReadMessageSizeBytes                   ));
            StringBuilderUtilities.AppendLine(builder, 2, nameof(diagnostics.LastSnapshotApplyDurationMilliseconds            ) + ": " + FormatNullableInt64(diagnostics.LastSnapshotApplyDurationMilliseconds              ));
        }

        /// <summary>
        /// Processes append hardware options for the hardware monitor configuration report builder component.
        /// </summary>
        /// <param name="builder">The builder used by the operation.</param>
        /// <param name="indentationLevel">The indentation level used by the operation.</param>
        /// <param name="hardwareOptions">The hardware options used by the operation.</param>
        private static void AppendHardwareOptions(
            StringBuilder builder,
            int indentationLevel,
            HardwareMonitorHardwareOptions hardwareOptions)
        {
            if (hardwareOptions == null)
            {
                StringBuilderUtilities.AppendLine(builder, indentationLevel, NullValue);

                return;
            }

            StringBuilderUtilities.AppendLine(builder, indentationLevel, nameof(hardwareOptions.IncludeACPI                         ) + ": " + hardwareOptions.IncludeACPI                                                              );
            StringBuilderUtilities.AppendLine(builder, indentationLevel, nameof(hardwareOptions.IncludeAuxiliaryControllers         ) + ": " + hardwareOptions.IncludeAuxiliaryControllers                                              );
            StringBuilderUtilities.AppendLine(builder, indentationLevel, nameof(hardwareOptions.IncludeBattery                      ) + ": " + hardwareOptions.IncludeBattery                                                           );
            StringBuilderUtilities.AppendLine(builder, indentationLevel, nameof(hardwareOptions.IncludeChipset                      ) + ": " + hardwareOptions.IncludeChipset                                                           );
            StringBuilderUtilities.AppendLine(builder, indentationLevel, nameof(hardwareOptions.IncludeCooler                       ) + ": " + hardwareOptions.IncludeCooler                                                            );
            StringBuilderUtilities.AppendLine(builder, indentationLevel, nameof(hardwareOptions.IncludeCPU                          ) + ": " + hardwareOptions.IncludeCPU                                                               );
            StringBuilderUtilities.AppendLine(builder, indentationLevel, nameof(hardwareOptions.IncludeDisplay                      ) + ": " + hardwareOptions.IncludeDisplay                                                           );
            StringBuilderUtilities.AppendLine(builder, indentationLevel, nameof(hardwareOptions.IncludeDisplayVCPValues             ) + ": " + hardwareOptions.IncludeDisplayVCPValues                                                  );
            StringBuilderUtilities.AppendLine(builder, indentationLevel, nameof(hardwareOptions.IncludeEmbeddedController           ) + ": " + hardwareOptions.IncludeEmbeddedController                                                );
            StringBuilderUtilities.AppendLine(builder, indentationLevel, nameof(hardwareOptions.IncludeGPU                          ) + ": " + hardwareOptions.IncludeGPU                                                               );
            StringBuilderUtilities.AppendLine(builder, indentationLevel, nameof(hardwareOptions.IncludeMemory                       ) + ": " + hardwareOptions.IncludeMemory                                                            );
            StringBuilderUtilities.AppendLine(builder, indentationLevel, nameof(hardwareOptions.IncludeStorage                      ) + ": " + hardwareOptions.IncludeStorage                                                           );
            StringBuilderUtilities.AppendLine(builder, indentationLevel, nameof(hardwareOptions.IncludeStorageSpaces                ) + ": " + hardwareOptions.IncludeStorageSpaces                                                     );
            StringBuilderUtilities.AppendLine(builder, indentationLevel, nameof(hardwareOptions.ExcludeUsbDevices                   ) + ": " + hardwareOptions.ExcludeUsbDevices                                                        );
            StringBuilderUtilities.AppendLine(builder, indentationLevel, nameof(hardwareOptions.IncludeNetwork                      ) + ": " + hardwareOptions.IncludeNetwork                                                           );
            StringBuilderUtilities.AppendLine(builder, indentationLevel, nameof(hardwareOptions.IncludeOther                        ) + ": " + hardwareOptions.IncludeOther                                                             );
            StringBuilderUtilities.AppendLine(builder, indentationLevel, nameof(hardwareOptions.ExcludeInactiveNetworkAdapters      ) + ": " + hardwareOptions.ExcludeInactiveNetworkAdapters                                           );
            StringBuilderUtilities.AppendLine(builder, indentationLevel, nameof(hardwareOptions.ExcludeVirtualNetworkAdapters       ) + ": " + hardwareOptions.ExcludeVirtualNetworkAdapters                                            );
            StringBuilderUtilities.AppendLine(builder, indentationLevel, nameof(hardwareOptions.ExcludeHiddenOrFilterNetworkAdapters) + ": " + hardwareOptions.ExcludeHiddenOrFilterNetworkAdapters                                     );
            StringBuilderUtilities.AppendLine(builder, indentationLevel, nameof(hardwareOptions.IncludePowerMonitor                 ) + ": " + hardwareOptions.IncludePowerMonitor                                                      );
            StringBuilderUtilities.AppendLine(builder, indentationLevel, nameof(hardwareOptions.IncludePSU                          ) + ": " + hardwareOptions.IncludePSU                                                               );
            StringBuilderUtilities.AppendLine(builder, indentationLevel, nameof(hardwareOptions.IncludeSMBIOS                       ) + ": " + hardwareOptions.IncludeSMBIOS                                                            );
            StringBuilderUtilities.AppendLine(builder, indentationLevel, nameof(hardwareOptions.IncludeSuperIO                      ) + ": " + hardwareOptions.IncludeSuperIO                                                           );
            StringBuilderUtilities.AppendLine(builder, indentationLevel, nameof(hardwareOptions.IncludeUPS                          ) + ": " + hardwareOptions.IncludeUPS                                                               );
            StringBuilderUtilities.AppendLine(builder, indentationLevel, nameof(hardwareOptions.MissingSensorValueRemovalThreshold  ) + ": " + hardwareOptions.MissingSensorValueRemovalThreshold.ToString(CultureInfo.InvariantCulture));
            StringBuilderUtilities.AppendLine(builder, indentationLevel, nameof(hardwareOptions.MissingSensorValueStaleThreshold    ) + ": " + hardwareOptions.MissingSensorValueStaleThreshold  .ToString(CultureInfo.InvariantCulture));
            StringBuilderUtilities.AppendLine(builder, indentationLevel, nameof(hardwareOptions.SmartUpdateCycleInterval            ) + ": " + hardwareOptions.SmartUpdateCycleInterval          .ToString(CultureInfo.InvariantCulture));
            StringBuilderUtilities.AppendLine(builder, indentationLevel, nameof(hardwareOptions.ProbeUnknownMemorySMBusControllers  ) + ": " + hardwareOptions.ProbeUnknownMemorySMBusControllers                                       );
        }

        /// <summary>
        /// Processes append service configuration for the hardware monitor configuration report builder component.
        /// </summary>
        /// <param name="builder">The builder used by the operation.</param>
        /// <param name="serviceOptions">The service options used by the operation.</param>
        /// <param name="timingDiagnostics">The timing diagnostics used by the operation.</param>
        /// <param name="options">The report options used by the operation.</param>
        private static void AppendServiceConfiguration(
            StringBuilder builder,
            HardwareMonitorServiceOptions serviceOptions,
            HardwareMonitorServiceTimingDiagnostics timingDiagnostics,
            HardwareMonitorReportOptions options)
        {
            builder.AppendLine("HardwareMonitorServiceConfiguration");

            if (serviceOptions == null)
            {
                StringBuilderUtilities.AppendLine(builder, 1, NullValue);

                return;
            }

            StringBuilderUtilities.AppendLine(builder, 1, nameof(serviceOptions.Host                     ) + ": " + FormatText(options?.IncludeComputerName == true ? serviceOptions.Host : null) );
            StringBuilderUtilities.AppendLine(builder, 1, nameof(serviceOptions.Port                     ) + ": " + serviceOptions.Port.ToString(CultureInfo.InvariantCulture)                    );
            StringBuilderUtilities.AppendLine(builder, 1, nameof(serviceOptions.Language                 ) + ": " + FormatText(serviceOptions.Language)                                           );
            StringBuilderUtilities.AppendLine(builder, 1, nameof(serviceOptions.LogLevel                 ) + ": " + serviceOptions.LogLevel                                                       );
            StringBuilderUtilities.AppendLine(builder, 1, nameof(serviceOptions.EnableIoctlLogging       ) + ": " + serviceOptions.EnableIoctlLogging                                             );
            StringBuilderUtilities.AppendLine(builder, 1, nameof(serviceOptions.ServiceUpdateInterval    ) + ": " + serviceOptions.ServiceUpdateInterval                                          );

            StringBuilderUtilities.AppendLine(builder, 1, nameof(serviceOptions.HardwareCategoryUpdateIntervals));
            AppendHardwareCategoryUpdateIntervals(builder, 2, serviceOptions.HardwareCategoryUpdateIntervals);

            StringBuilderUtilities.AppendLine(builder, 1, nameof(serviceOptions.RediscoveryInterval      ) + ": " + (serviceOptions.RediscoveryInterval?.ToString() ?? NullValue));
            StringBuilderUtilities.AppendLine(builder, 1, nameof(serviceOptions.BackendID                ) + ": " + FormatText(serviceOptions.BackendID)                         );
            StringBuilderUtilities.AppendLine(builder, 1, nameof(serviceOptions.UpdateWithoutSubscribers ) + ": " + serviceOptions.UpdateWithoutSubscribers                      );
            StringBuilderUtilities.AppendLine(builder, 1, nameof(serviceOptions.InfluencePolicy          ) + ": " + serviceOptions.InfluencePolicy                               );
            StringBuilderUtilities.AppendLine(builder, 1, nameof(serviceOptions.IncludeHiddenSensors     ) + ": " + serviceOptions.IncludeHiddenSensors                          );
            StringBuilderUtilities.AppendLine(builder, 1, nameof(serviceOptions.KeepServiceRunningOnExit ) + ": " + serviceOptions.KeepServiceRunningOnExit                      );
            StringBuilderUtilities.AppendLine(builder, 1, nameof(serviceOptions.StartWithOperatingSystem ) + ": " + serviceOptions.StartWithOperatingSystem                      );
            StringBuilderUtilities.AppendLine(builder, 1, nameof(serviceOptions.ServiceStartupPriority   ) + ": " + serviceOptions.ServiceStartupPriority                        );
            StringBuilderUtilities.AppendLine(builder, 1, nameof(serviceOptions.AllowRemoteConnections   ) + ": " + serviceOptions.AllowRemoteConnections                        );
            StringBuilderUtilities.AppendLine(builder, 1, nameof(serviceOptions.UseTLS                   ) + ": " + serviceOptions.UseTLS                                        );
            StringBuilderUtilities.AppendLine(builder, 1, nameof(serviceOptions.ServerCertificatePath    ) + ": " + FormatText(serviceOptions.ServerCertificatePath)             );
            StringBuilderUtilities.AppendLine(builder, 1, nameof(serviceOptions.ServerCertificatePassword) + ": " + RedactSecret(serviceOptions.ServerCertificatePassword)       );
            StringBuilderUtilities.AppendLine(builder, 1, nameof(serviceOptions.HardwareOptions          )                                                                       );

            AppendHardwareOptions(builder, 2, serviceOptions.HardwareOptions);

            AppendServiceTimingDiagnostics(builder, timingDiagnostics);
        }

        /// <summary>
        /// Appends category-specific hardware update interval overrides.
        /// </summary>
        /// <param name="builder">The destination report builder.</param>
        /// <param name="indentLevel">The report indentation level.</param>
        /// <param name="intervals">The interval overrides to append.</param>
        private static void AppendHardwareCategoryUpdateIntervals(
            StringBuilder builder,
            int indentLevel,
            HardwareCategoryUpdateIntervals intervals)
        {
            intervals = HardwareCategoryUpdateIntervals.CloneOrDefault(intervals);

            foreach (var hardwareKind in HardwareCategoryUpdateIntervals.HardwareKinds)
            {
                StringBuilderUtilities.AppendLine(
                    builder,
                    indentLevel,
                    hardwareKind + ": " + (intervals.GetInterval(hardwareKind)?.ToString() ?? NullValue));
            }
        }

        /// <summary>
        /// Processes append service timing diagnostics for the hardware monitor configuration report builder component.
        /// </summary>
        /// <param name="builder">The builder used by the operation.</param>
        /// <param name="diagnostics">The diagnostics used by the operation.</param>
        private static void AppendServiceTimingDiagnostics(
            StringBuilder builder,
            HardwareMonitorServiceTimingDiagnostics diagnostics)
        {
            StringBuilderUtilities.AppendLine(builder, 1, "TimingDiagnostics");

            // Keep every discovery/refresh phase separate so service reports reveal where polling
            // time is spent; unavailable measurements remain explicit null values.
            if (diagnostics == null)
            {
                StringBuilderUtilities.AppendLine(builder, 2, NullValue);

                return;
            }

            StringBuilderUtilities.AppendLine(builder, 2, nameof(diagnostics.LastDiscoverHardwareDurationMilliseconds       ) + ": " + FormatNullableInt64(diagnostics.LastDiscoverHardwareDurationMilliseconds       ));
            StringBuilderUtilities.AppendLine(builder, 2, nameof(diagnostics.LastPreviousMonitorDisposeDurationMilliseconds ) + ": " + FormatNullableInt64(diagnostics.LastPreviousMonitorDisposeDurationMilliseconds ));
            StringBuilderUtilities.AppendLine(builder, 2, nameof(diagnostics.LastCreateMonitorBuilderDurationMilliseconds   ) + ": " + FormatNullableInt64(diagnostics.LastCreateMonitorBuilderDurationMilliseconds   ));
            StringBuilderUtilities.AppendLine(builder, 2, nameof(diagnostics.LastMonitorOpenDurationMilliseconds            ) + ": " + FormatNullableInt64(diagnostics.LastMonitorOpenDurationMilliseconds            ));
            StringBuilderUtilities.AppendLine(builder, 2, nameof(diagnostics.LastMonitorRefreshDurationMilliseconds         ) + ": " + FormatNullableInt64(diagnostics.LastMonitorRefreshDurationMilliseconds         ));
            StringBuilderUtilities.AppendLine(builder, 2, nameof(diagnostics.LastRefreshHardwareDurationMilliseconds        ) + ": " + FormatNullableInt64(diagnostics.LastRefreshHardwareDurationMilliseconds        ));
            StringBuilderUtilities.AppendLine(builder, 2, nameof(diagnostics.LastSnapshotMappingDurationMilliseconds        ) + ": " + FormatNullableInt64(diagnostics.LastSnapshotMappingDurationMilliseconds        ));
            StringBuilderUtilities.AppendLine(builder, 2, nameof(diagnostics.LastProtocolSerializationDurationMilliseconds  ) + ": " + FormatNullableInt64(diagnostics.LastProtocolSerializationDurationMilliseconds  ));
            StringBuilderUtilities.AppendLine(builder, 2, nameof(diagnostics.LastProtocolDeserializationDurationMilliseconds) + ": " + FormatNullableInt64(diagnostics.LastProtocolDeserializationDurationMilliseconds));
            StringBuilderUtilities.AppendLine(builder, 2, nameof(diagnostics.LastProtocolWriteMessageSizeBytes              ) + ": " + FormatNullableInt64(diagnostics.LastProtocolWriteMessageSizeBytes              ));
            StringBuilderUtilities.AppendLine(builder, 2, nameof(diagnostics.LastProtocolReadMessageSizeBytes               ) + ": " + FormatNullableInt64(diagnostics.LastProtocolReadMessageSizeBytes               ));
            StringBuilderUtilities.AppendLine(builder, 2, nameof(diagnostics.LastGetHardwareReportDurationMilliseconds      ) + ": " + FormatNullableInt64(diagnostics.LastGetHardwareReportDurationMilliseconds      ));
            StringBuilderUtilities.AppendLine(builder, 2, nameof(diagnostics.LastReportBuildDurationMilliseconds            ) + ": " + FormatNullableInt64(diagnostics.LastReportBuildDurationMilliseconds            ));
            StringBuilderUtilities.AppendLine(builder, 2, nameof(diagnostics.DeltaUpdateCount                               ) + ": " + diagnostics.DeltaUpdateCount          .ToString(CultureInfo.InvariantCulture));
            StringBuilderUtilities.AppendLine(builder, 2, nameof(diagnostics.FullSnapshotUpdateCount                        ) + ": " + diagnostics.FullSnapshotUpdateCount   .ToString(CultureInfo.InvariantCulture));
            StringBuilderUtilities.AppendLine(builder, 2, nameof(diagnostics.LastFullSnapshotReason                         ) + ": " + FormatText(diagnostics.LastFullSnapshotReason)                               );
            StringBuilderUtilities.AppendLine(builder, 2, nameof(diagnostics.ManagedHeapSizeBytes                           ) + ": " + diagnostics.ManagedHeapSizeBytes      .ToString(CultureInfo.InvariantCulture));
            StringBuilderUtilities.AppendLine(builder, 2, nameof(diagnostics.ManagedFragmentedBytes                         ) + ": " + diagnostics.ManagedFragmentedBytes    .ToString(CultureInfo.InvariantCulture));
            StringBuilderUtilities.AppendLine(builder, 2, nameof(diagnostics.TotalAllocatedBytes                            ) + ": " + diagnostics.TotalAllocatedBytes       .ToString(CultureInfo.InvariantCulture));
            StringBuilderUtilities.AppendLine(builder, 2, nameof(diagnostics.Generation0CollectionCount                     ) + ": " + diagnostics.Generation0CollectionCount.ToString(CultureInfo.InvariantCulture));
            StringBuilderUtilities.AppendLine(builder, 2, nameof(diagnostics.Generation1CollectionCount                     ) + ": " + diagnostics.Generation1CollectionCount.ToString(CultureInfo.InvariantCulture));
            StringBuilderUtilities.AppendLine(builder, 2, nameof(diagnostics.Generation2CollectionCount                     ) + ": " + diagnostics.Generation2CollectionCount.ToString(CultureInfo.InvariantCulture));
        }

        /// <summary>
        /// Processes append separated for the hardware monitor configuration report builder component.
        /// </summary>
        /// <param name="reportText">The report text used by the operation.</param>
        /// <param name="configurationText">The configuration text used by the operation.</param>
        /// <returns>The value produced by append separated.</returns>
        private static string AppendSeparated(string reportText, string configurationText)
        {
            var builder = new StringBuilder(reportText ?? string.Empty);

            if (builder.Length == 0)
            {
                return configurationText ?? string.Empty;
            }

            var text = builder.ToString();

            if (!text.EndsWith(Environment.NewLine, StringComparison.Ordinal))
            {
                builder.AppendLine();
            }

            builder.AppendLine();

            builder.Append(configurationText ?? string.Empty);

            return builder.ToString();
        }

        /// <summary>
        /// Processes find configuration insertion index for the hardware monitor configuration report builder
        /// component.
        /// </summary>
        /// <param name="lines">The lines used by the operation.</param>
        /// <returns>The value produced by find configuration insertion index.</returns>
        private static int FindConfigurationInsertionIndex(IReadOnlyList<string> lines)
        {
            int executionContextIndex = -1;

            // Configuration belongs after the existing execution-context block but before the first unrelated top-level
            // report section. This keeps repeated enrichment operations stable.
            for (int index = 0; index < lines.Count; ++index)
            {
                if (string.Equals(lines[index], "ExecutionContext", StringComparison.Ordinal))
                {
                    executionContextIndex = index;
                    break;
                }
            }

            if (executionContextIndex < 0)
            {
                return -1;
            }

            var insertionIndex = FindNextTopLevelHeadingIndex(lines, executionContextIndex + 1);

            while (insertionIndex >= 0
                && insertionIndex < lines.Count
                && IsConfigurationHeading(lines[insertionIndex]))
            {
                // Skip configuration sections already present so a newly added block does not split them apart.
                insertionIndex = FindNextTopLevelHeadingIndex(lines, insertionIndex + 1);
            }

            return insertionIndex < 0 ? lines.Count : insertionIndex;
        }

        /// <summary>
        /// Processes find next top level heading index for the hardware monitor configuration report builder component.
        /// </summary>
        /// <param name="lines">The lines used by the operation.</param>
        /// <param name="startIndex">The start index used by the operation.</param>
        /// <returns>The value produced by find next top level heading index.</returns>
        private static int FindNextTopLevelHeadingIndex(IReadOnlyList<string> lines, int startIndex)
        {
            for (int index = Math.Max(0, startIndex); index < lines.Count; ++index)
            {
                if (IsTopLevelHeading(lines[index]))
                {
                    return index;
                }
            }

            return -1;
        }

        /// <summary>
        /// Processes insert configuration after execution context for the hardware monitor configuration report builder
        /// component.
        /// </summary>
        /// <param name="reportText">The report text used by the operation.</param>
        /// <param name="configurationText">The configuration text used by the operation.</param>
        /// <returns>The value produced by insert configuration after execution context.</returns>
        private static string InsertConfigurationAfterExecutionContext(string reportText, string configurationText)
        {
            // Place configuration beside the execution context so reports remain readable while preserving the surrounding diagnostic section order.
            if (string.IsNullOrEmpty(configurationText))
            {
                return reportText ?? string.Empty;
            }

            var lines          = StringUtilities.SplitLines(reportText).ToList();
            var insertionIndex = FindConfigurationInsertionIndex(lines);

            if (insertionIndex < 0)
            {
                return AppendSeparated(reportText, configurationText);
            }

            var configurationLines =
                StringUtilities.SplitLines(configurationText).ToList();

            TrimTrailingEmptyLines(configurationLines);

            if (configurationLines.Count == 0)
            {
                return reportText ?? string.Empty;
            }

            if (insertionIndex > 0 && !string.IsNullOrEmpty(lines[insertionIndex - 1]))
            {
                lines.Insert(insertionIndex, string.Empty);
                ++insertionIndex;
            }

            lines.InsertRange(insertionIndex, configurationLines);

            insertionIndex += configurationLines.Count;

            if (insertionIndex < lines.Count && !string.IsNullOrEmpty(lines[insertionIndex]))
            {
                lines.Insert(insertionIndex, string.Empty);
            }

            return string.Join(Environment.NewLine, lines);
        }

        /// <summary>
        /// Determines whether configuration heading.
        /// </summary>
        /// <param name="line">The line used by the operation.</param>
        /// <returns>
        /// <see langword="true"/> when the requested condition is satisfied; otherwise, <see langword="false"/>.
        /// </returns>
        private static bool IsConfigurationHeading(string line)
        {
            return string.Equals(line, "HardwareMonitorServiceConfiguration", StringComparison.Ordinal)
                || string.Equals(line, "HardwareMonitorClientConfiguration" , StringComparison.Ordinal);
        }

        /// <summary>
        /// Determines whether top level heading.
        /// </summary>
        /// <param name="line">The line used by the operation.</param>
        /// <returns>
        /// <see langword="true"/> when the requested condition is satisfied; otherwise, <see langword="false"/>.
        /// </returns>
        private static bool IsTopLevelHeading(string line)
        {
            return !string.IsNullOrWhiteSpace(line)
                && !char.IsWhiteSpace(line[0]);
        }

        /// <summary>
        /// Processes trim trailing empty lines for the hardware monitor configuration report builder component.
        /// </summary>
        /// <param name="lines">The lines used by the operation.</param>
        private static void TrimTrailingEmptyLines(List<string> lines)
        {
            while (lines.Count > 0 && lines[lines.Count - 1].Length == 0)
            {
                lines.RemoveAt(lines.Count - 1);
            }
        }

        /// <summary>
        /// Formats text.
        /// </summary>
        /// <param name="value">The value to use for format text.</param>
        /// <returns>The formatted text text.</returns>
        private static string FormatText(string value)
        {
            return StringUtilities.FormatNullOrEmpty(value, NullValue, EmptyValue);
        }

        /// <summary>
        /// Formats nullable Int64.
        /// </summary>
        /// <param name="value">The value to use for format nullable Int64.</param>
        /// <returns>The formatted nullable Int64 text.</returns>
        private static string FormatNullableInt64(long? value)
        {
            return StringUtilities.FormatNullableInvariant(value, null, NullValue);
        }

        /// <summary>
        /// Processes redact secret for the hardware monitor configuration report builder component.
        /// </summary>
        /// <param name="value">The value to use for redact secret.</param>
        /// <returns>The value produced by redact secret.</returns>
        private static string RedactSecret(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return EmptyValue;
            }

            return "(redacted, length=" +
                value.Length.ToString(CultureInfo.InvariantCulture) +
                ")";
        }

        #endregion
    }
}

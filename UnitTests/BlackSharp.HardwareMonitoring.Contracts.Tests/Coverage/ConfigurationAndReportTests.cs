// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Reporting;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;
using System.Reflection;

namespace BlackSharp.HardwareMonitoring.Contracts.Tests.Coverage
{
    /// <summary>
    /// Verifies configuration persistence helpers and support-report formatting.
    /// </summary>
    [TestClass]
    public sealed class ConfigurationAndReportTests
    {
        #region Public

        /// <summary>
        /// Verifies that an invalid category selection cannot trigger a report.
        /// </summary>
        [TestMethod]
        public void ReportSelectionRejectsInvalidCategories()
        {
            // Arrange
            var empty     = new HardwareMonitorReportOptions { Categories = [] };
            var duplicate = new HardwareMonitorReportOptions { Categories = [HardwareKind.GPU, HardwareKind.GPU] };
            var unknown   = new HardwareMonitorReportOptions { Categories = [HardwareKind.Unknown] };
            var missing   = new HardwareMonitorReportOptions { Categories = null };

            // Act and assert
            Assert.ThrowsExactly<ArgumentException>(empty    .Validate);
            Assert.ThrowsExactly<ArgumentException>(duplicate.Validate);
            Assert.ThrowsExactly<ArgumentException>(unknown  .Validate);
            Assert.ThrowsExactly<ArgumentException>(missing  .Validate);
        }

        /// <summary>
        /// Verifies that editing a cloned profile cannot change the original connection or hardware options.
        /// </summary>
        [TestMethod]
        public void EditingAClonedProfileLeavesTheOriginalSettingsIntact()
        {
            // Arrange
            var profile = new HardwareMonitorConnectionProfile
            {
                ID                  = "host-1",
                Name                = "Workshop",
                IsEnabled           = false,
                ConnectionOptions   = new HardwareMonitorConnectionOptions { Host = "localhost", UseTLS = true },
                SubscriptionOptions = new HardwareMonitorSubscriptionOptions
                {
                    UpdateMode           = HardwareMonitorUpdateMode.FullSnapshot,
                    UpdateInterval       = TimeSpan.FromSeconds(3),
                    RediscoveryInterval  = TimeSpan.FromSeconds(5),
                    IncludeHiddenSensors = true,
                    HardwareOptions      = new HardwareMonitorHardwareOptions { IncludeCPU = false },
                },
            };

            // Act
            var copy = profile.Clone();

            copy.ConnectionOptions.Host                         = "example.test";
            copy.SubscriptionOptions.HardwareOptions.IncludeCPU = true;

            // Assert
            Assert.AreEqual(profile.ID, copy.ID);
            Assert.AreEqual(profile.Name, copy.Name);
            Assert.IsFalse(copy.IsEnabled);
            Assert.IsTrue(copy.ConnectionOptions.UseTLS);
            Assert.AreEqual("localhost", profile.ConnectionOptions.Host);
            Assert.AreEqual(HardwareMonitorUpdateMode.FullSnapshot, copy.SubscriptionOptions.UpdateMode);
            Assert.AreEqual(TimeSpan.FromSeconds(3), copy.SubscriptionOptions.UpdateInterval);
            Assert.AreEqual(TimeSpan.FromSeconds(5), copy.SubscriptionOptions.RediscoveryInterval);
            Assert.IsTrue(copy.SubscriptionOptions.IncludeHiddenSensors);
            Assert.IsFalse(profile.SubscriptionOptions.HardwareOptions.IncludeCPU);
        }

        /// <summary>
        /// Verifies report fields, secret redaction, null sections and configuration section insertion.
        /// </summary>
        [TestMethod]
        public void ConfigurationReportsContainEveryOptionWithoutExposingSecrets()
        {
            // Arrange
            var connectionOptions = new HardwareMonitorConnectionOptions
            {
                Host                            = "server.example",
                Port                            = 12345,
                AuthenticationToken             = "client-secret",
                UseTLS                          = true,
                AllowUntrustedServerCertificate = true,
                MaximumConnectionAttempts       = 7,
            };

            var subscriptionOptions = new HardwareMonitorSubscriptionOptions
            {
                UpdateMode           = HardwareMonitorUpdateMode.FullSnapshot,
                UpdateInterval       = TimeSpan.FromSeconds(2),
                RediscoveryInterval  = TimeSpan.FromMinutes(1),
                IncludeHiddenSensors = true,
                HardwareOptions      = new HardwareMonitorHardwareOptions(),
            };

            var serviceOptions = new HardwareMonitorServiceOptions
            {
                Host                      = "0.0.0.0",
                Port                      = 54321,
                Language                  = "en-US",
                ServiceUpdateInterval     = TimeSpan.FromSeconds(3),
                RediscoveryInterval       = TimeSpan.FromMinutes(2),
                BackendID                 = "Backend",
                UpdateWithoutSubscribers  = false,
                IncludeHiddenSensors      = true,
                KeepServiceRunningOnExit  = true,
                StartWithOperatingSystem  = true,
                ServiceStartupPriority    = HardwareMonitorServiceStartupPriority.High,
                AllowRemoteConnections    = true,
                UseTLS                    = true,
                ServerCertificatePath     = "certificate.pfx",
                ServerCertificatePassword = "certificate-secret",
                HardwareOptions           = new HardwareMonitorHardwareOptions(),
            };

            var reportOptions = new HardwareMonitorReportOptions { IncludeComputerName = true };

            var clientTiming  = CreatePopulatedDiagnostics<HardwareMonitorClientTimingDiagnostics>();
            var serviceTiming = CreatePopulatedDiagnostics<HardwareMonitorServiceTimingDiagnostics>();

            var report = string.Join(
                Environment.NewLine,
                "ExecutionContext",
                "  Runtime: Test",
                "HardwareMonitorServiceConfiguration",
                "  Existing: True",
                "Hardware",
                "  CPU");

            // Act
            var clientConfiguration = HardwareMonitorConfigurationReportBuilder.BuildClientConfiguration(
                connectionOptions,
                subscriptionOptions);

            var serviceConfiguration = HardwareMonitorConfigurationReportBuilder.BuildServiceConfiguration(serviceOptions);

            var clientReport = HardwareMonitorConfigurationReportBuilder.AppendClientConfiguration(
                report,
                connectionOptions,
                subscriptionOptions,
                clientTiming,
                reportOptions);

            var serviceReport = HardwareMonitorConfigurationReportBuilder.AppendServiceConfiguration(
                report,
                serviceOptions,
                serviceTiming,
                reportOptions);

            // Assert
            StringAssert.Contains(clientConfiguration, "Host: (null)");
            Assert.IsFalse(clientConfiguration.Contains(connectionOptions.Host));
            StringAssert.Contains(clientConfiguration, "(redacted, length=13)");

            StringAssert.DoesNotMatch(clientConfiguration, new System.Text.RegularExpressions.Regex("client-secret"));

            StringAssert.Contains(serviceConfiguration, "Host: (null)");
            Assert.IsFalse(serviceConfiguration.Contains(serviceOptions.Host));

            StringAssert.Contains(serviceConfiguration, "certificate.pfx");
            StringAssert.Contains(serviceConfiguration, "(redacted, length=18)");
            StringAssert.Contains(serviceConfiguration, "ServiceStartupPriority: High");

            StringAssert.DoesNotMatch(serviceConfiguration, new System.Text.RegularExpressions.Regex("certificate-secret"));

            StringAssert.Contains(clientReport, "Host: server.example");
            StringAssert.Contains(serviceReport, "Host: 0.0.0.0");

            Assert.IsFalse(clientReport.Contains(connectionOptions.AuthenticationToken));
            Assert.IsFalse(serviceReport.Contains(serviceOptions.ServerCertificatePassword));

            StringAssert.Contains(clientReport , nameof(HardwareMonitorClientTimingDiagnostics .LastConnectDurationMilliseconds ));
            StringAssert.Contains(clientReport , nameof(HardwareMonitorHardwareOptions         .MissingSensorValueStaleThreshold));
            StringAssert.Contains(serviceReport, nameof(HardwareMonitorServiceTimingDiagnostics.ManagedHeapSizeBytes            ));
            StringAssert.Contains(clientReport , nameof(HardwareMonitorHardwareOptions         .ExcludeUsbDevices               ));
            StringAssert.Contains(serviceReport, nameof(HardwareMonitorHardwareOptions         .ExcludeUsbDevices               ));

            Assert.IsLessThan(clientReport.LastIndexOf("IncludeCPU", StringComparison.Ordinal), clientReport.LastIndexOf("HardwareOptions", StringComparison.Ordinal));
            Assert.IsLessThan(serviceReport.LastIndexOf("HardwareOptions", StringComparison.Ordinal), serviceReport.LastIndexOf("HardwareMonitorServiceConfiguration", StringComparison.Ordinal));

            Assert.AreEqual(
                "HardwareMonitorClientConfiguration" + Environment.NewLine + "  ConnectionOptions" + Environment.NewLine + "    (null)" + Environment.NewLine + "  SubscriptionOptions" + Environment.NewLine + "    (null)" + Environment.NewLine,
                HardwareMonitorConfigurationReportBuilder.BuildClientConfiguration(null, null));

            StringAssert.Contains(HardwareMonitorConfigurationReportBuilder.BuildServiceConfiguration(null), "(null)");
            StringAssert.Contains(
                HardwareMonitorConfigurationReportBuilder.AppendClientConfiguration("Report without newline", connectionOptions, subscriptionOptions),
                "Report without newline" + Environment.NewLine + Environment.NewLine);
            StringAssert.Contains(
                HardwareMonitorConfigurationReportBuilder.AppendServiceConfiguration(null, serviceOptions),
                "HardwareMonitorServiceConfiguration");

            subscriptionOptions = new HardwareMonitorSubscriptionOptions { HardwareOptions = null };

            StringAssert.Contains(
                HardwareMonitorConfigurationReportBuilder.BuildClientConfiguration(connectionOptions, subscriptionOptions),
                "HardwareOptions" + Environment.NewLine + "      (null)");
        }

        /// <summary>
        /// Verifies every configuration path for explicit and default directories.
        /// </summary>
        [TestMethod]
        public void ConfigurationPathsResolveAllKnownFilesAndDirectories()
        {
            // Arrange
            var directory = Path.Combine(Path.GetTempPath(), "BlackSharp", "ConfigurationPaths");

            // Act and assert
            Assert.AreEqual(Path.GetFullPath(directory)                                       , Path.GetDirectoryName(HardwareMonitorConfigurationPaths.GetSettingsPath(directory))           );
            Assert.AreEqual(HardwareMonitorConfigurationPaths.SettingsFileName                , Path.GetFileName(HardwareMonitorConfigurationPaths.GetSettingsPath(directory))                );
            Assert.AreEqual(HardwareMonitorConfigurationPaths.ServiceSettingsFileName         , Path.GetFileName(HardwareMonitorConfigurationPaths.GetServiceSettingsPath(directory))         );
            Assert.AreEqual(HardwareMonitorConfigurationPaths.AppLogsDirectoryName            , Path.GetFileName(HardwareMonitorConfigurationPaths.GetLogDirectory(directory))                );
            Assert.AreEqual(HardwareMonitorConfigurationPaths.HardwareTreeStateFileName       , Path.GetFileName(HardwareMonitorConfigurationPaths.GetHardwareTreeStatePath(directory))       );
            Assert.AreEqual(HardwareMonitorConfigurationPaths.RemoteUpdateStatusFileName      , Path.GetFileName(HardwareMonitorConfigurationPaths.GetRemoteUpdateStatusPath(directory))      );

            Assert.IsTrue(Path.IsPathRooted(HardwareMonitorConfigurationPaths.GetConfigurationDirectory()));
            Assert.IsTrue(Path.IsPathRooted(HardwareMonitorConfigurationPaths.GetSettingsPath(null)));
        }

#if NET8_0_OR_GREATER
        /// <summary>
        /// Verifies that protected service logging persists locally and keeps its destination when the directory is moved.
        /// </summary>
        [TestMethod]
        public void LinuxServiceLogWritersStayInTheOpenedLocalDirectory()
        {
            if (!OperatingSystem.IsLinux())
            {
                return;
            }

            var root = Directory.CreateTempSubdirectory();

            try
            {
                var logDirectory = Path.Combine(HardwareMonitorConfigurationPaths.GetLogDirectory(root.FullName), "Service");
                var movedDirectory = logDirectory + ".moved";
                var alternateDirectory = Directory.CreateDirectory(Path.Combine(root.FullName, "other"));

                using var directory = LinuxServiceLogDirectory.Open(logDirectory);
                LinuxServiceLogDirectory.EnsureChildDirectory(directory, logDirectory, "Hardware");

                var logPath = Path.Combine(LinuxServiceLogDirectory.GetDescriptorPath(directory), "Hardware", "test.log");
                var logger = new BlackSharp.Core.Logging.Logger(logPath);

                Assert.IsTrue(logger.TryWriteRaw("Before move"));

                Directory.Move(logDirectory, movedDirectory);
                Directory.CreateSymbolicLink(logDirectory, alternateDirectory.FullName);

                Assert.IsTrue(logger.TryWriteRaw("After move"));

                Assert.ThrowsExactly<IOException>(() => LinuxServiceLogDirectory.Open(logDirectory).Dispose());

                Assert.IsEmpty(alternateDirectory.GetFileSystemInfos());

                StringAssert.Contains(File.ReadAllText(Path.Combine(movedDirectory, "Hardware", "test.log")), "After move");
            }
            finally
            {
                root.Delete(true);
            }
        }
#endif

        #endregion

        #region Private

        /// <summary>
        /// Creates diagnostics with every writable scalar property populated.
        /// </summary>
        private static T CreatePopulatedDiagnostics<T>()
            where T : new()
        {
            var result = new T();

            foreach (var property in typeof(T).GetProperties(BindingFlags.Instance | BindingFlags.Public))
            {
                if (!property.CanWrite)
                {
                    continue;
                }

                object value;

                if (property.PropertyType == typeof(string))
                {
                    value = "value";
                }
                else if (property.PropertyType == typeof(int))
                {
                    value = 1;
                }
                else if (property.PropertyType == typeof(long))
                {
                    value = 1L;
                }
                else if (property.PropertyType == typeof(long?))
                {
                    value = (long?)1L;
                }
                else
                {
                    value = null;
                }

                property.SetValue(result, value);
                Assert.AreEqual(value, property.GetValue(result), property.Name);
            }

            return result;
        }

        #endregion
    }
}

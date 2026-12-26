// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Logging;
using BlackSharp.Driver.Logging;
using BlackSharp.Driver.Services.Linux;
using BlackSharp.Hardware.Abstractions.Enums;
using BlackSharp.Hardware.Abstractions.Logging;
using BlackSharp.Hardware.Localization;
using BlackSharp.Hardware.Reporting;
using BlackSharp.HardwareMonitoring.Backend.BlackSharp.Backends;
using BlackSharp.HardwareMonitoring.Backend.BlackSharp.Factories;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;
using BlackSharp.HardwareMonitoring.Service.Backends;
using System.Globalization;
using HardwareMonitorEngine = BlackSharp.Hardware.HardwareMonitor;
using PlatformOperatingSystem = BlackSharp.Core.Platform.OperatingSystem;
using StorageFacade = BlackSharp.Hardware.Storage.Storage;

namespace BlackSharp.HardwareMonitoring.Backend.BlackSharp.Tests
{
    /// <summary>
    /// Verifies the BlackSharp backend lifecycle and configuration.
    /// </summary>
    [TestClass]
    [DoNotParallelize]
    public sealed class BlackSharpHardwareMonitorBackendTests
    {
        #region Fields

        /// <summary>
        /// The temporary configuration and log directory for the current test.
        /// </summary>
        private string _testDirectory;

        /// <summary>
        /// The hardware log directory active at test setup.
        /// </summary>
        private string _originalHardwareLogDirectory;

        /// <summary>
        /// The hardware log severity active at test setup.
        /// </summary>
        private LogLevel _originalHardwareLogLevel;

        /// <summary>
        /// The driver log file active at test setup.
        /// </summary>
        private string _originalDriverLogFilePath;

        /// <summary>
        /// The driver log severity active at test setup.
        /// </summary>
        private LogLevel _originalDriverLogLevel;

        /// <summary>
        /// The driver I/O control logging setting active at test setup.
        /// </summary>
        private bool _originalDriverIoctlLoggingEnabled;

        #endregion

        #region Public

        /// <summary>
        /// Saves the current log settings and assigns test-specific log paths.
        /// </summary>
        [TestInitialize]
        public void InitializeLogging()
        {
            var hardwareLogger = HardwareAssemblyLogging.GetLogger("BlackSharp.Hardware");

            _originalHardwareLogDirectory      = Path.GetDirectoryName(hardwareLogger.FilePath);
            _originalHardwareLogLevel          = hardwareLogger.LogLevel;
            _originalDriverLogFilePath         = DriverLog.Logger.FilePath;
            _originalDriverLogLevel            = DriverLog.LogLevel;
            _originalDriverIoctlLoggingEnabled = DriverLog.IoctlLoggingEnabled;

            _testDirectory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));

            Directory.CreateDirectory(_testDirectory);

            HardwareAssemblyLogging.ConfigureLogDirectory(Path.Combine(_testDirectory, HardwareAssemblyLogging.LogDirectoryName));
            DriverLog.ConfigureFilePath(Path.Combine(_testDirectory, DriverLog.LogFileName));
        }

        /// <summary>
        /// Restores the saved log settings and removes the test directory.
        /// </summary>
        [TestCleanup]
        public void CleanupLogging()
        {
            HardwareAssemblyLogging.ConfigureLogDirectory(_originalHardwareLogDirectory);
            HardwareAssemblyLogging.SetLogLevel(_originalHardwareLogLevel);

            DriverLog.ConfigureFilePath(_originalDriverLogFilePath);

            DriverLog.LogLevel            = _originalDriverLogLevel;
            DriverLog.IoctlLoggingEnabled = _originalDriverIoctlLoggingEnabled;

            if (Directory.Exists(_testDirectory))
            {
                Directory.Delete(_testDirectory, recursive: true);
            }
        }

        /// <summary>
        /// Verifies that the backend applies the service culture to hardware translations.
        /// </summary>
        [TestMethod]
        public void SetCultureAppliesTheServiceCultureToHardwareTranslations()
        {
            // Arrange
            using var backend = new BlackSharpHardwareMonitorBackend();
            IHardwareMonitorCultureBackend cultureBackend = backend;

            var originalCulture = HardwareLocalization.Culture;
            var serviceCulture  = CultureInfo.GetCultureInfo("de-DE");

            try
            {
                // Act
                cultureBackend.SetCulture(serviceCulture);

                // Assert
                Assert.AreSame(serviceCulture, HardwareLocalization.CurrentCulture);
                Assert.ThrowsExactly<ArgumentNullException>(() => cultureBackend.SetCulture(null));
            }
            finally
            {
                HardwareLocalization.Culture = originalCulture;
            }
        }

        /// <summary>
        /// Verifies that each known hardware assembly has a stable, distinct log file and a live severity threshold.
        /// </summary>
        [TestMethod]
        public void HardwareLogsHaveDistinctFilesAndFollowServiceLevel()
        {
            // Arrange
            var assemblies = new[]
            {
                "ACPI", "AuxiliaryControllers", "Battery", "Chipset", "Cooler", "CPU", "Display",
                "EmbeddedController", "GPU", "Memory", "Network", "PowerMonitor", "PSU", "SMBIOS",
                "Storage", "SuperIO", "UPS",
            };

            var fileNames = assemblies.Select(name => HardwareAssemblyLogging.GetFileName("BlackSharp.Hardware." + name)).ToArray();

            var options   = new HardwareMonitorServiceOptions
            {
                ConfigurationPath = Path.Combine(_testDirectory, HardwareMonitorConfigurationPaths.ServiceSettingsFileName),
                LogLevel          = LogLevel.Error,
            };

            // Act
            using var backend = new BlackSharpHardwareMonitorBackend(options);

            var cpuLogger     = HardwareAssemblyLogging.GetLogger("BlackSharp.Hardware.CPU");
            var storageLogger = HardwareAssemblyLogging.GetLogger("BlackSharp.Hardware.Storage");

            backend.SetLogLevel(LogLevel.Debug);

            // Assert
            Assert.AreEqual(assemblies.Length, fileNames.Distinct(StringComparer.Ordinal).Count());

            Assert.IsFalse(fileNames.Contains(HardwareAssemblyLogging.Hardware));

            Assert.AreEqual(DriverLog.LogFileName, Path.GetFileName(DriverLog.Logger.FilePath));
            Assert.AreEqual(DriverLog.IoctlLogFileName, Path.GetFileName(DriverLog.IoctlLogger.FilePath));
            Assert.AreEqual(Path.GetDirectoryName(DriverLog.Logger.FilePath), Path.GetDirectoryName(DriverLog.IoctlLogger.FilePath));
            Assert.AreEqual(5L * 1024 * 1024, DriverLog.IoctlLogger.MaximumFileSizeBytes);
            Assert.AreEqual(3, DriverLog.IoctlLogger.RetainedFileCount);
            Assert.AreEqual(HardwareAssemblyLogging.LogDirectoryName, Path.GetFileName(Path.GetDirectoryName(cpuLogger.FilePath)));
            Assert.AreEqual(Path.GetDirectoryName(DriverLog.Logger.FilePath), Path.GetDirectoryName(Path.GetDirectoryName(cpuLogger.FilePath)));

            Assert.AreNotSame(cpuLogger, storageLogger);

            Assert.AreEqual(HardwareAssemblyLogging.CPU, Path.GetFileName(cpuLogger.FilePath));
            Assert.AreEqual(HardwareAssemblyLogging.Storage, Path.GetFileName(storageLogger.FilePath));
            Assert.AreEqual(LogLevel.Debug, cpuLogger.LogLevel);
            Assert.AreEqual(LogLevel.Debug, storageLogger.LogLevel);
            Assert.AreEqual(LogLevel.Debug, DriverLog.LogLevel);
            Assert.AreEqual(LogLevel.Debug, options.LogLevel);

            Assert.IsFalse(DriverLog.IoctlLoggingEnabled);

            backend.SetIoctlLoggingEnabled(true);

            Assert.IsTrue(options.EnableIoctlLogging);
            Assert.IsTrue(DriverLog.IoctlLoggingEnabled);

            backend.SetIoctlLoggingEnabled(false);

            Assert.IsFalse(options.EnableIoctlLogging);
            Assert.IsFalse(DriverLog.IoctlLoggingEnabled);

            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => backend.SetLogLevel((LogLevel)int.MaxValue));
        }

        /// <summary>
        /// Verifies factory configuration, interval validation and update delivery accounting.
        /// </summary>
        [TestMethod]
        public void FactoryAndConfigurationExposeExpectedBehavior()
        {
            // Arrange
            var factory = new BlackSharpHardwareMonitorBackendFactory();
            var options = new HardwareMonitorServiceOptions
            {
                ConfigurationPath    = Path.Combine(_testDirectory, HardwareMonitorConfigurationPaths.ServiceSettingsFileName),
                HardwareOptions      = CreateDisabledOptions(),
                IncludeHiddenSensors = true,
                RediscoveryInterval  = TimeSpan.FromSeconds(10),
            };

            // Act
            using var backend = (BlackSharpHardwareMonitorBackend)factory.Create(options);

            // Assert
            Assert.AreEqual(BlackSharpHardwareMonitorBackend.BackendID, factory.ID);

            Assert.ThrowsExactly<ArgumentNullException>(() => factory.Create(null));

            Assert.AreEqual(BlackSharpHardwareMonitorBackend.BackendID, backend.ID                 );
            Assert.AreEqual(TimeSpan.FromSeconds(10)                  , backend.RediscoveryInterval);

            Assert.IsTrue(backend.IncludeHiddenSensors);

            Assert.AreNotSame(options.HardwareOptions, backend.HardwareOptions);

            backend.RecordHardwareUpdateDelivery(true);
            backend.RecordHardwareUpdateDelivery(false, "requested");
            backend.RecordHardwareUpdateDelivery(false);

            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => backend.RediscoveryInterval = TimeSpan.FromMilliseconds(1));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => backend.RediscoveryInterval = TimeSpan.FromDays(365));
            Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => backend.RediscoveryInterval = TimeSpan.FromTicks(-1));
        }

        /// <summary>
        /// Verifies that a CPU report applies the requested identities to the native collector.
        /// </summary>
        [TestMethod]
        public async Task ReportSelectionReachesNativeCollector()
        {
            // Arrange
            var host = new TestMonitorHost();

            using var backend = new BlackSharpHardwareMonitorBackend(null, host)
            {
                HardwareOptions = CreateDisabledOptions(),
            };

            var options = new HardwareMonitorReportOptions
            {
                Categories      = [HardwareKind.CPU],
                IncludeUserName = true,
                ReportKind      = HardwareMonitorReportKind.Extended,
            };

            // Act
            var report = await backend.GetHardwareReportAsync(options, CancellationToken.None);
            var native = host.ReportOptions.Single();

            // Assert
            CollectionAssert.AreEqual(new[] { HardwareType.CPU }, native.HardwareTypes);

            Assert.IsTrue(native.IncludeUserName);
            Assert.IsFalse(native.IncludeComputerName);
            Assert.IsFalse(native.IncludeSMBIOSData);
            Assert.IsFalse(native.IncludeSMBusDiagnostics);

            Assert.Contains("UserName: ", report.ReportText);
            Assert.IsFalse(report.ReportText.Contains("MachineName: "));
            Assert.AreNotSame(backend.CurrentSnapshot, report.Snapshot);
        }

        /// <summary>
        /// Verifies that selected descendants survive the removal of their parent from the exported snapshot.
        /// </summary>
        [TestMethod]
        public void ReportSnapshotExcludesUnselectedDevices()
        {
            // Arrange
            var gpu = new HardwareModel { HardwareID = "gpu", HardwareKind = HardwareKind.GPU };
            var cpu = new HardwareModel { HardwareID = "cpu", HardwareKind = HardwareKind.CPU };

            var board = new HardwareModel
            {
                HardwareID   = "board",
                HardwareKind = HardwareKind.Other,
                SubHardware  = [cpu, gpu],
            };

            var snapshot = new HardwareMonitorSnapshot
            {
                Hardware        = [board],
                SMBusCandidates = [new SMBusCandidateModel()],
            };

            var options = new HardwareMonitorReportOptions { Categories = [HardwareKind.GPU] };

            // Act
            var selected = HardwareReportSnapshot.Select(snapshot, options, new HardwareReportOptions());

            // Assert
            Assert.AreEqual("gpu", selected.Hardware.Single().HardwareID);
            Assert.IsEmpty(selected.SMBusCandidates);
            Assert.HasCount(2, snapshot.Hardware.Single().SubHardware);
        }

        /// <summary>
        /// Verifies discovery, refresh, report selection, Linux installation failure handling and disposal with no registered providers.
        /// </summary>
        [TestMethod]
        public async Task EmptyMonitorCompletesEntireLifecycleAsync()
        {
            // Arrange
            var host = new TestMonitorHost();

            using var backend = new BlackSharpHardwareMonitorBackend(null, host)
            {
                HardwareOptions     = CreateDisabledOptions(),
                RediscoveryInterval = TimeSpan.Zero,
            };

            // Assert the initial state before opening the engine.
            Assert.AreSame(HardwareMonitorSnapshot.Empty, backend.CurrentSnapshot);

            // Act
            var discovered   = await backend.DiscoverHardwareAsync(CancellationToken.None);
            var rediscovered = await backend.DiscoverHardwareAsync(CancellationToken.None);
            var refreshed    = await backend.RefreshHardwareAsync(CancellationToken.None);
            var report       = await backend.GetHardwareReportAsync(HardwareMonitorReportKind.Standard, CancellationToken.None);
            var extended     = await backend.GetHardwareReportAsync(HardwareMonitorReportKind.Extended, CancellationToken.None);

            // Assert
            Assert.IsNotNull(discovered);

            Assert.IsEmpty(discovered.Hardware);
            Assert.IsEmpty(refreshed.Hardware);

            Assert.AreEqual(PlatformOperatingSystem.IsLinux() ? 1 : 0, host.LinuxInstallationAttempts);

            if (PlatformOperatingSystem.IsLinux())
            {
                Assert.Contains("Simulated DKMS failure.", discovered.DriverError);
            }

            Assert.IsTrue(discovered.ProviderDiagnostics.Any(diagnostic => diagnostic.Name == "GPU" && diagnostic.IsDisabled));
            Assert.IsTrue(refreshed .ProviderDiagnostics.Any(diagnostic => diagnostic.Name == "GPU" && diagnostic.IsDisabled));

            Assert.IsTrue(rediscovered.SnapshotRevision > discovered.SnapshotRevision);
            Assert.IsTrue(refreshed.SnapshotRevision > rediscovered.SnapshotRevision);

            Assert.IsFalse(string.IsNullOrWhiteSpace(report.ReportText));
            Assert.IsFalse(string.IsNullOrWhiteSpace(extended.ReportText));

            Assert.AreEqual(HardwareMonitorReportKind.Standard, report.ReportKind  );
            Assert.AreEqual(HardwareMonitorReportKind.Extended, extended.ReportKind);

            CollectionAssert.AreEqual(new[] { false, true }, host.ReportOptions.Select(options => options.IncludeSMBIOSData).ToArray());

            Assert.IsTrue(host.ReportOptions.All(options => options.IncludeSMBusDiagnostics && !options.IncludeComputerName && !options.IncludeUserName));

            Assert.AreSame(backend.CurrentSnapshot, extended.Snapshot);

            var missingHardware        = await backend.TrySetAutomaticFanControlAsync(string.Empty, "control", CancellationToken.None);
            var missingControl         = await backend.TrySetManualFanDutyPercentAsync("hardware", string.Empty, 150, CancellationToken.None);
            var monitorHardwareMissing = await backend.TrySetAutomaticFanControlAsync("missing", "control", CancellationToken.None);

            Assert.IsFalse(missingHardware.IsSuccess);
            Assert.IsFalse(missingControl.IsSuccess);
            Assert.IsFalse(monitorHardwareMissing.IsSuccess);

            backend.Dispose();
            backend.Dispose();

            await Assert.ThrowsExactlyAsync<ObjectDisposedException>(
                () => backend.RefreshHardwareAsync(CancellationToken.None));
        }

        /// <summary>
        /// Checks that report generation and refresh succeed as the backend's first operation.
        /// The backend can also create a monitor builder from the supplied configuration.
        /// </summary>
        [TestMethod]
        public async Task InitialOperationsAndCompleteBuilderConfigurationAreSupportedAsync()
        {
            // Act and assert
            using (var reportBackend = new BlackSharpHardwareMonitorBackend
            {
                HardwareOptions = CreateDisabledOptions(),
            })
            {
                var report = await reportBackend.GetHardwareReportAsync(
                    HardwareMonitorReportKind.Standard,
                    CancellationToken.None);

                Assert.IsFalse(string.IsNullOrWhiteSpace(report.ReportText));

                reportBackend.RediscoveryInterval = TimeSpan.FromSeconds(15);

                Assert.AreEqual(TimeSpan.FromSeconds(15), reportBackend.RediscoveryInterval);
            }

            using (var refreshBackend = new BlackSharpHardwareMonitorBackend
            {
                HardwareOptions = CreateDisabledOptions(),
            })
            {
                var snapshot = await refreshBackend.RefreshHardwareAsync(CancellationToken.None);

                Assert.IsNotNull(snapshot);
            }

            using var builderBackend = new BlackSharpHardwareMonitorBackend();

            var builder = builderBackend.CreateMonitorBuilder(new HardwareMonitorHardwareOptions
            {
                ExcludeInactiveNetworkAdapters       = false,
                ExcludeVirtualNetworkAdapters        = false,
                ExcludeHiddenOrFilterNetworkAdapters = false,
                SmartUpdateCycleInterval             = 0,
            }, true);

            Assert.IsNotNull(builder);
        }

        /// <summary>
        /// Verifies building provider registrations does not change the storage filter before a provider is created.
        /// </summary>
        /// <param name="excluded">The value supplied by the service configuration.</param>
        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void BuilderDefersUsbExclusionUntilProviderCreation(bool excluded)
        {
            // Arrange
            var previousSetting = StorageFacade.ExcludeUsbDevices;
            using var backend = new BlackSharpHardwareMonitorBackend();

            try
            {
                StorageFacade.ExcludeUsbDevices = !excluded;

                // Act
                var builder = backend.CreateMonitorBuilder(new HardwareMonitorHardwareOptions
                {
                    ExcludeUsbDevices = excluded
                }, false);

                // Assert
                Assert.IsNotNull(builder);

                Assert.AreEqual(!excluded, StorageFacade.ExcludeUsbDevices);
            }
            finally
            {
                StorageFacade.ExcludeUsbDevices = previousSetting;
            }
        }

        /// <summary>
        /// Verifies that a fan request does not open an uninitialized monitor.
        /// </summary>
        [TestMethod]
        public async Task FanCommandsRequireAnOpenMonitor()
        {
            // Arrange
            var host = new TestMonitorHost();

            using var backend = new BlackSharpHardwareMonitorBackend(null, host);

            // Act
            var result = await backend.TrySetManualFanDutyPercentAsync("device", "fan", 35, CancellationToken.None);

            // Assert
            Assert.IsFalse(result.IsSuccess);
            Assert.AreEqual("Hardware monitor is not open.", result.Message);
            Assert.AreSame(HardwareMonitorSnapshot.Empty, backend.CurrentSnapshot);
            Assert.AreEqual(0, host.LinuxInstallationAttempts);
        }

        #endregion

        #region Private

        /// <summary>
        /// Creates options with an empty platform hardware provider set.
        /// </summary>
        private static HardwareMonitorHardwareOptions CreateDisabledOptions()
        {
            return new HardwareMonitorHardwareOptions
            {
                IncludeACPI                 = false,
                IncludeAuxiliaryControllers = false,
                IncludeBattery              = false,
                IncludeChipset              = false,
                IncludeCooler               = false,
                IncludeCPU                  = false,
                IncludeDisplay              = false,
                IncludeDisplayVCPValues     = false,
                IncludeEmbeddedController   = false,
                IncludeGPU                  = false,
                IncludeMemory               = false,
                IncludeNetwork              = false,
                IncludeOther                = false,
                IncludePowerMonitor         = false,
                IncludePSU                  = false,
                IncludeSMBIOS               = false,
                IncludeStorage              = false,
                IncludeStorageSpaces        = false,
                IncludeSuperIO              = false,
                IncludeUPS                  = false,
            };
        }

        #endregion

        #region Nested Types

        /// <summary>
        /// Simulates an installation failure and builds reports from the empty monitor.
        /// </summary>
        private sealed class TestMonitorHost : IBlackSharpMonitorHost
        {
            #region Properties

            /// <summary>
            /// Gets the number of Linux installation requests.
            /// </summary>
            internal int LinuxInstallationAttempts { get; private set; }

            /// <summary>
            /// Gets the options requested for each report.
            /// </summary>
            internal List<HardwareReportOptions> ReportOptions { get; } = new();

            #endregion

            #region Public

            /// <inheritdoc/>
            public Task<LinuxDkmsInstallationResult> EnsureLinuxDriverInstalledAsync(CancellationToken cancellationToken)
            {
                ++LinuxInstallationAttempts;

                return Task.FromException<LinuxDkmsInstallationResult>(new IOException("Simulated DKMS failure."));
            }

            /// <inheritdoc/>
            public Task<string> ReadMonitorReportAsync(
                HardwareMonitorEngine monitor,
                HardwareReportOptions options,
                bool refresh,
                CancellationToken cancellationToken)
            {
                ReportOptions.Add(options);

                // Render a report with only the diagnostics available to the empty monitor.
                var reportOptions = new HardwareReportOptions
                {
                    HardwareTypes           = options.HardwareTypes,
                    IncludeSMBusDiagnostics = options.IncludeSMBusDiagnostics,
                    IncludeComputerName     = options.IncludeComputerName,
                    IncludeUserName         = options.IncludeUserName,
                };

                return refresh
                     ? monitor.RefreshAndGetReportAsync(reportOptions, cancellationToken)
                     : monitor.GetReportAsync          (reportOptions, cancellationToken);
            }

            #endregion
        }

        #endregion
    }
}

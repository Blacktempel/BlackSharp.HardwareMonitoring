// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Logging;
using BlackSharp.Driver.Logging;
using BlackSharp.Driver.Services.Linux;
using BlackSharp.Hardware.Abstractions.Interfaces;
using BlackSharp.Hardware.Abstractions.Logging;
using BlackSharp.Hardware.Abstractions.Models;
using BlackSharp.Hardware.Localization;
using BlackSharp.Hardware.Models;
using BlackSharp.HardwareMonitoring.Backend.BlackSharp.Backends;
using BlackSharp.HardwareMonitoring.Backend.BlackSharp.Factories;
using BlackSharp.HardwareMonitoring.Backend.BlackSharp.Mapping;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;
using System.Globalization;
using HardwareControlType = BlackSharp.Hardware.Abstractions.Enums.ControlType;
using HardwareFanControlMode = BlackSharp.Hardware.Abstractions.Enums.FanControlMode;
using HardwareInformationKind = BlackSharp.Hardware.Abstractions.Enums.HardwareInformationKind;
using HardwareMonitorEngine = BlackSharp.Hardware.HardwareMonitor;
using HardwareSensorType = BlackSharp.Hardware.Abstractions.Enums.SensorType;
using HardwareStateKind = BlackSharp.Hardware.Abstractions.Enums.HardwareStateKind;
using HardwareStorageAuthenticityStatus = BlackSharp.Hardware.Storage.Smart.StorageAuthenticityStatus;
using HardwareStorageAuthenticityStatusExtensions = BlackSharp.Hardware.Storage.Extensions.StorageAuthenticityStatusExtensions;
using HardwareType = BlackSharp.Hardware.Abstractions.Enums.HardwareType;
using PlatformOperatingSystem = BlackSharp.Core.Platform.OperatingSystem;
using StorageFacade = BlackSharp.Hardware.Storage.Storage;

namespace BlackSharp.HardwareMonitoring.Backend.BlackSharp.Tests
{
    /// <summary>
    /// Verifies the BlackSharp backend lifecycle and transport-model projection.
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
        /// Verifies that the wire category survives projection back to the hardware refresh selector.
        /// </summary>
        /// <param name="hardwareKind">The category sent through the monitoring protocol.</param>
        /// <param name="hardwareType">The corresponding hardware refresh category.</param>
        [TestMethod]
        [DataRow(HardwareKind.ACPI               , HardwareType.ACPI               )]
        [DataRow(HardwareKind.AuxiliaryController, HardwareType.AuxiliaryController)]
        [DataRow(HardwareKind.Battery            , HardwareType.Battery            )]
        [DataRow(HardwareKind.Chipset            , HardwareType.Chipset            )]
        [DataRow(HardwareKind.Cooling            , HardwareType.Cooling            )]
        [DataRow(HardwareKind.CPU                , HardwareType.CPU                )]
        [DataRow(HardwareKind.Display            , HardwareType.Display            )]
        [DataRow(HardwareKind.EmbeddedController , HardwareType.EmbeddedController )]
        [DataRow(HardwareKind.Firmware           , HardwareType.Firmware           )]
        [DataRow(HardwareKind.GPU                , HardwareType.GPU                )]
        [DataRow(HardwareKind.Memory             , HardwareType.Memory             )]
        [DataRow(HardwareKind.Network            , HardwareType.Network            )]
        [DataRow(HardwareKind.PowerMonitor       , HardwareType.PowerMonitor       )]
        [DataRow(HardwareKind.PSU                , HardwareType.PSU                )]
        [DataRow(HardwareKind.Storage            , HardwareType.Storage            )]
        [DataRow(HardwareKind.SuperIO            , HardwareType.SuperIO            )]
        [DataRow(HardwareKind.UPS                , HardwareType.UPS                )]
        [DataRow(HardwareKind.Other              , HardwareType.Other              )]
        [DataRow(HardwareKind.Unknown            , HardwareType.Unknown            )]
        public void HardwareCategoryMapsInBothDirections(HardwareKind hardwareKind, HardwareType hardwareType)
        {
            // Act
            var projected  = BlackSharpHardwareMonitorModelMapper.MapHardwareKind(hardwareType);
            var roundTrip  = BlackSharpHardwareMonitorModelMapper.MapHardwareType(projected);

            // Assert
            Assert.AreEqual(hardwareKind, projected);
            Assert.AreEqual(hardwareType, roundTrip);
        }

        /// <summary>
        /// Verifies that the backend maps native authenticity findings to the corresponding contract status.
        /// </summary>
        /// <param name="nativeStatus">The native storage finding.</param>
        /// <param name="expectedStatus">The corresponding telemetry finding.</param>
        [TestMethod]
        [DataRow(HardwareStorageAuthenticityStatus.Unavailable       , StorageAuthenticityStatus.Unavailable       )]
        [DataRow(HardwareStorageAuthenticityStatus.NoDiscrepancy     , StorageAuthenticityStatus.NoDiscrepancy     )]
        [DataRow(HardwareStorageAuthenticityStatus.ControllerMismatch, StorageAuthenticityStatus.ControllerMismatch)]
        [DataRow(HardwareStorageAuthenticityStatus.IdentityMismatch  , StorageAuthenticityStatus.IdentityMismatch  )]
        [DataRow(HardwareStorageAuthenticityStatus.KnownFirmware     , StorageAuthenticityStatus.KnownFirmware     )]
        public void MapState_MapsStorageAuthenticityFinding(HardwareStorageAuthenticityStatus nativeStatus, StorageAuthenticityStatus expectedStatus)
        {
            // Arrange
            var stateID  = "storage/example" + StorageAuthenticityStatusExtensions.StateIDSuffix;
            var rawValue = HardwareStorageAuthenticityStatusExtensions.ToRawValue(nativeStatus);
            var state    = new HardwareState(stateID, "Authenticity check", HardwareStateKind.Enumeration, "Result", rawValue);

            // Act
            var mapped = BlackSharpHardwareMonitorStateMapper.MapState(state, null);
            var reused = BlackSharpHardwareMonitorStateMapper.MapState(state, mapped);

            // Assert
            Assert.AreEqual(expectedStatus.ToRawValue(), mapped.RawValue);
            Assert.AreEqual(state.Value, mapped.Value);

            Assert.AreSame(mapped, reused);
        }

        /// <summary>
        /// Verifies that unsupported authenticity values map to unavailable.
        /// </summary>
        [TestMethod]
        public void MapState_MapsOnlyRecognizedAuthenticityStates()
        {
            // Arrange
            var authenticity = new HardwareState("storage/example" + StorageAuthenticityStatusExtensions.StateIDSuffix,
                "Authenticity check", HardwareStateKind.Enumeration, "Result", "99");

            var other        = new HardwareState("storage/example/State/Example",
                "Example", HardwareStateKind.Enumeration, "Result", "99");

            // Act
            var mappedAuthenticity = BlackSharpHardwareMonitorStateMapper.MapState(authenticity, null);
            var mappedOther        = BlackSharpHardwareMonitorStateMapper.MapState(other, null);

            // Assert
            Assert.AreEqual(StorageAuthenticityStatus.Unavailable.ToRawValue(), mappedAuthenticity.RawValue);
            Assert.AreEqual(other.RawValue, mappedOther.RawValue);
        }

        /// <summary>
        /// Verifies that the backend preserves stale state when the sensor value remains absent.
        /// </summary>
        [TestMethod]
        public void MapSensor_UpdatesStaleStateWithoutAValueChange()
        {
            // Arrange
            const int DefaultMissingSensorValueStaleThreshold = SensorLifecycleOptions.DefaultMissingSensorValueStaleThreshold;

            var sensor = new TestSensor(HardwareSensorType.Temperature) { Value = null, LastValidValue = 12.5 };
            var timestamp = DateTime.UtcNow;
            var available = BlackSharpHardwareMonitorSensorMapper.MapSensor(sensor, timestamp, null, DefaultMissingSensorValueStaleThreshold);

            // Act
            sensor.IsStale = true;

            var stale = BlackSharpHardwareMonitorSensorMapper.MapSensor(sensor, timestamp.AddSeconds(1), available, DefaultMissingSensorValueStaleThreshold);

            // Assert
            Assert.IsFalse(available.IsStale);
            Assert.IsTrue(stale.IsStale);

            Assert.AreNotSame(available, stale);

            Assert.AreEqual(12.5, stale.LastValidValue);
            Assert.AreEqual(25, stale.StaleAfterMissingValues);

            sensor.IsStale = false;

            var recovered = BlackSharpHardwareMonitorSensorMapper.MapSensor(sensor, timestamp.AddSeconds(2), stale, DefaultMissingSensorValueStaleThreshold);

            Assert.IsFalse(recovered.IsStale);
        }

        /// <summary>
        /// Verifies that sensors outside a lifecycle collection use the configured stale threshold.
        /// </summary>
        [TestMethod]
        public void MapSensor_TracksMissingReadingsForDirectSensors()
        {
            // Arrange
            const int DefaultMissingSensorValueStaleThreshold = SensorLifecycleOptions.DefaultMissingSensorValueStaleThreshold;

            var sensor = new DirectTestSensor { Value = 41.0 };
            var previous = BlackSharpHardwareMonitorSensorMapper.MapSensor(sensor, DateTime.UtcNow, null, DefaultMissingSensorValueStaleThreshold);

            sensor.Value = null;

            // Act and assert
            for (int missingSample = 1; missingSample < DefaultMissingSensorValueStaleThreshold; ++missingSample)
            {
                previous = BlackSharpHardwareMonitorSensorMapper.MapSensor(sensor, DateTime.UtcNow, previous, DefaultMissingSensorValueStaleThreshold);

                Assert.IsFalse(previous.IsStale);

                Assert.AreEqual(missingSample, previous.MissingValueStreak);

                Assert.IsFalse(previous.Value.HasValue);

                Assert.AreEqual(41.0, previous.LastValidValue);
            }

            var stale = BlackSharpHardwareMonitorSensorMapper.MapSensor(sensor, DateTime.UtcNow, previous, DefaultMissingSensorValueStaleThreshold);

            Assert.IsTrue(stale.IsStale);

            Assert.AreEqual(DefaultMissingSensorValueStaleThreshold, stale.MissingValueStreak);

            Assert.AreSame(stale, BlackSharpHardwareMonitorSensorMapper.MapSensor(sensor, DateTime.UtcNow, stale, DefaultMissingSensorValueStaleThreshold));

            sensor.Value = 42.0;

            var recovered = BlackSharpHardwareMonitorSensorMapper.MapSensor(sensor, DateTime.UtcNow, stale, DefaultMissingSensorValueStaleThreshold);

            Assert.IsFalse(recovered.IsStale);

            Assert.AreEqual(0, recovered.MissingValueStreak);
            Assert.AreEqual(42.0, recovered.Value);

            Assert.IsNull(recovered.LastValidValue);
        }

        /// <summary>
        /// Verifies that a zero stale threshold keeps the last reading and disables stale marking.
        /// </summary>
        [TestMethod]
        public void MapSensor_ZeroStaleThresholdNeverMarksDirectSensorStale()
        {
            // Arrange
            var sensor = new DirectTestSensor { Value = 41.0 };
            var previous = BlackSharpHardwareMonitorSensorMapper.MapSensor(sensor, DateTime.UtcNow, null, 0);

            sensor.Value = null;

            // Act
            for (int index = 0; index < 60; ++index)
            {
                previous = BlackSharpHardwareMonitorSensorMapper.MapSensor(sensor, DateTime.UtcNow, previous, 0);
            }

            // Assert
            Assert.IsFalse(previous.IsStale);

            Assert.AreEqual(41.0, previous.LastValidValue);
            Assert.AreEqual(0, previous.StaleAfterMissingValues);
            Assert.AreEqual(0, previous.MissingValueStreak);
        }

        /// <summary>
        /// Verifies that reordered sensors retain their own values and new sensors do not inherit another sensor's value.
        /// </summary>
        [TestMethod]
        public void MapSensorCollection_MatchesPreviousReadingsBySensorID()
        {
            // Arrange
            var first  = new DirectTestSensor { ID = "first" , Value = 10.0 };
            var second = new DirectTestSensor { ID = "second", Value = 20.0 };
            var third  = new DirectTestSensor { ID = "third" };

            var previous = BlackSharpHardwareMonitorSensorMapper.MapSensorCollection(
                new ISensor[] { first, second }, DateTime.UtcNow, null, 50);

            first .Value = null;
            second.Value = null;

            // Act
            var reordered = BlackSharpHardwareMonitorSensorMapper.MapSensorCollection(
                new ISensor[] { second, first, third }, DateTime.UtcNow, previous, 50);

            // Assert
            Assert.AreEqual(20.0, reordered[0].LastValidValue);
            Assert.AreEqual(10.0, reordered[1].LastValidValue);

            Assert.IsNull(reordered[2].LastValidValue);

            Assert.IsFalse(reordered[2].IsStale);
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

            CollectionAssert.AreEqual(new[] { false, true }, host.IncludeSMBIOSRequests);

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
        /// Verifies projection of every published hardware enum and immutable model reuse.
        /// </summary>
        [TestMethod]
        public void MappingProjectsAllKindsAndReusesUnchangedModels()
        {
            // Arrange
            var mapper = new BlackSharpHardwareMonitorModelMapper();

            var timestamp      = DateTime.UtcNow;
            var staleThreshold = HardwareMonitorHardwareOptions.DefaultMissingSensorValueStaleThreshold;

            var information = GetEnumValues<HardwareInformationKind>()
                .Select(kind => (IHardwareInformation)new TestInformation(kind))
                .ToArray();

            var states = GetEnumValues<HardwareStateKind>()
                .Select(kind => (IHardwareState)new TestState(kind))
                .ToArray();

            var sensors = GetEnumValues<HardwareSensorType>()
                .Select(kind => (ISensor)new TestSensor(kind))
                .ToArray();

            var controls = GetEnumValues<HardwareControlType>()
                .Select(kind => (IControl)new TestControl(kind))
                .Concat(GetEnumValues<HardwareFanControlMode>()
                    .Select(mode => (IControl)new TestFanControl(mode)))
                .ToArray();

            var hardware = GetEnumValues<HardwareType>()
                .Select((kind, index) => (IHardware)new TestHardware(
                    "hardware-" + index,
                    kind,
                    index == 0 ? information : Array.Empty<IHardwareInformation>(),
                    index == 0 ? sensors : Array.Empty<ISensor>(),
                    index == 0 ? controls : Array.Empty<IControl>(),
                    index == 0 ? states : Array.Empty<IHardwareState>()))
                .ToArray();

            // Act and assert
            var first  = mapper.MapHardwareCollection(hardware, timestamp, null, staleThreshold);
            var second = mapper.MapHardwareCollection(hardware, timestamp.AddSeconds(1), first, staleThreshold);

            Assert.AreEqual(hardware.Length, first.Count);

            Assert.AreSame(first, second);

            Assert.AreEqual(information.Length, first[0].Information.Count);
            Assert.AreEqual(states.Length     , first[0].State.Count      );
            Assert.AreEqual(sensors.Length    , first[0].Sensors.Count    );
            Assert.AreEqual(controls.Length   , first[0].Controls.Count   );

            var reordered       = Enumerable.Reverse<IHardware>(hardware).ToArray();
            var reorderedModels = mapper.MapHardwareCollection(reordered, timestamp, first, staleThreshold);

            Assert.AreEqual(reordered.Length                   , reorderedModels.Count        );
            Assert.AreEqual("hardware-" + (hardware.Length - 1), reorderedModels[0].HardwareID);

            var parent = new TestHardware("parent", HardwareType.CPU);
            var child  = new TestHardware("child" , HardwareType.Other);
            parent.SubHardwareItems = new IHardware[] { child };

            Assert.AreSame(child, BlackSharpHardwareMonitorBackend.FindHardware(new[] { parent }, "CHILD"));
        }

        /// <summary>
        /// Verifies that mapping rejects missing hardware, sensor or control IDs.
        /// Healthy hardware remains present in the mapped collection.
        /// </summary>
        /// <param name="id">The missing identifier supplied by each test object.</param>
        [TestMethod]
        [DataRow(null)]
        [DataRow("")]
        [DataRow(" \t")]
        public void MappingRejectsMissingIDsAndRetainsHealthyHardware(string id)
        {
            // Arrange
            const int StaleThreshold = 2;

            var mapper    = new BlackSharpHardwareMonitorModelMapper();
            var timestamp = DateTime.UtcNow;

            var sensor    = new TestSensor(HardwareSensorType.Temperature, id);
            var control   = new TestFanControl(HardwareFanControlMode.Automatic) { ID = id };
            var missing   = new TestHardware(id, HardwareType.Other);

            var unhealthySensor  = new TestHardware("missing-sensor-id" , HardwareType.Other, sensors: new[] { sensor });
            var unhealthyControl = new TestHardware("missing-control-id", HardwareType.Other, controls: new[] { control });
            var healthy          = new TestHardware("healthy"           , HardwareType.Other);

            // Act
            var mapped = mapper.MapHardwareCollection(
                new[] { missing, unhealthySensor, unhealthyControl, healthy }, timestamp, null, StaleThreshold);

            var foundHardware = BlackSharpHardwareMonitorBackend.FindHardware(new[] { missing }, id);
            var foundControl  = BlackSharpHardwareMonitorBackend.FindFanControl(unhealthyControl, id);

            // Assert
            Assert.Throws<InvalidOperationException>(() => mapper.MapHardware(missing, timestamp, null, StaleThreshold));
            Assert.Throws<InvalidOperationException>(() => BlackSharpHardwareMonitorSensorMapper.MapSensor(sensor, timestamp, null, StaleThreshold));
            Assert.Throws<InvalidOperationException>(() => BlackSharpHardwareMonitorControlMapper.MapControl(control, null));

            Assert.AreEqual(healthy.ID, mapped.Single().HardwareID);

            Assert.IsNull(foundHardware);
            Assert.IsNull(foundControl);
        }

        /// <summary>
        /// Checks that mapping drops unavailable children or states and reuses the models of unchanged entries.
        /// </summary>
        [TestMethod]
        public void MappingDropsUnavailableEntriesAndReusesUnchangedChildren()
        {
            // Arrange
            const int staleThreshold = 2;

            var timestamp = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            var mapper    = new BlackSharpHardwareMonitorModelMapper();
            var retained  = new TestHardware("retained", HardwareType.Other);
            var removed   = new TestHardware("removed", HardwareType.Other);
            var first     = new TestState(HardwareStateKind.Text);
            var second    = new TestState(HardwareStateKind.Boolean);
            var hardware  = new TestHardware("root", HardwareType.Firmware, state: new[] { first, second })
            {
                SubHardwareItems = new[] { retained, removed },
            };
            var previous = mapper.MapHardware(hardware, timestamp, null, staleThreshold);

            hardware.SubHardwareItems = new IHardware[] { retained };

            // Act
            var shortened = mapper.MapHardware(hardware, timestamp.AddSeconds(1), previous, staleThreshold);

            hardware.SubHardwareItems = new IHardware[] { retained, null };

            var withNullChild = mapper.MapHardware(hardware, timestamp.AddSeconds(2), previous, staleThreshold);
            var shortState    = BlackSharpHardwareMonitorStateMapper.MapStateCollection(new[] { first }, previous.State);
            var withNullState = BlackSharpHardwareMonitorStateMapper.MapStateCollection(new IHardwareState[] { first, null }, previous.State);

            // Assert
            Assert.AreSame(previous.SubHardware[0], shortened.SubHardware.Single());
            Assert.AreSame(previous.SubHardware[0], withNullChild.SubHardware.Single());
            Assert.AreSame(previous.State[0], shortState.Single());
            Assert.AreSame(previous.State[0], withNullState.Single());
        }

        /// <summary>
        /// Verifies that a provider's unreadable entry does not hide other children or retain stale hardware.
        /// </summary>
        [TestMethod]
        public void MappingSkipsUnreadableHardwareWithoutDroppingHealthySiblings()
        {
            // Arrange
            const int staleThreshold = 2;

            var timestamp = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            var mapper    = new BlackSharpHardwareMonitorModelMapper();
            var first     = new TestHardware("first" , HardwareType.Other);
            var removed   = new TestHardware("failed", HardwareType.Other);
            var last      = new TestHardware("last"  , HardwareType.Other);
            var entries   = new[] { first, removed, last };
            var previous  = mapper.MapHardwareCollection(entries, timestamp, null, staleThreshold);

            removed.ControlReadFailure = new IOException("Simulated provider communication failure.");

            // Act
            var result = mapper.MapHardwareCollection(entries, timestamp.AddSeconds(1), previous, staleThreshold);

            // Assert
            Assert.HasCount(2, result);
            Assert.AreSame(previous[0], result[0]);
            Assert.AreSame(previous[2], result[1]);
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

        /// <summary>
        /// Checks that a revision change remaps the affected descendants.
        /// An unchanged root retains its previous missing-value count without rereading the sensor.
        /// </summary>
        [TestMethod]
        public void MapVersionedHardwareCollection_MapsChangedSubtreeAndSkipsUnchangedReadings()
        {
            // Arrange
            const int StaleThreshold = 2;

            var mapper    = new BlackSharpHardwareMonitorModelMapper();
            var timestamp = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

            var cpuSensor     = new DirectTestSensor { Value = 46D };
            var storageSensor = new DirectTestSensor { Value = 41D };
            var fan           = new TestFanControl(HardwareFanControlMode.Automatic) { CurrentDutyPercent = 35D };
            var state         = new TestState(HardwareStateKind.Text);

            var child   = new TestHardware("child"  , HardwareType.Other, null, new[] { cpuSensor }, new[] { fan }, new[] { state });
            var cpu     = new TestHardware("cpu"    , HardwareType.CPU) { SubHardwareItems = new[] { child } };
            var storage = new TestHardware("storage", HardwareType.Storage, null, new[] { storageSensor });

            var initial = mapper.MapVersionedHardwareCollection(
                new[] { new HardwareRefreshEntry(cpu, 1), new HardwareRefreshEntry(storage, 1) }, timestamp, null, StaleThreshold);

            storageSensor.Value = null;

            var previous = mapper.MapVersionedHardwareCollection(
                new[] { new HardwareRefreshEntry(cpu, 1), new HardwareRefreshEntry(storage, 2) }, timestamp.AddSeconds(1), initial, StaleThreshold);

            var storageReadCount = storageSensor.ValueReadCount;

            cpuSensor.Value        = 51D;
            fan.CurrentDutyPercent = 45D;
            state.Value            = "Updated";

            // Act
            var current = mapper.MapVersionedHardwareCollection(
                new[] { new HardwareRefreshEntry(cpu, 3), new HardwareRefreshEntry(storage, 2) }, timestamp.AddSeconds(2), previous, StaleThreshold);

            // Assert
            var mappedChild = current[0].SubHardware.Single();

            Assert.AreEqual(51D, mappedChild.Sensors.Single().Value);
            Assert.AreEqual(45D, mappedChild.Controls.Single().CurrentDutyPercent);
            Assert.AreEqual("Updated", mappedChild.State.Single().Value);

            Assert.AreSame(previous[1], current[1]);
            Assert.AreEqual(storageReadCount, storageSensor.ValueReadCount);

            var missing = current[1].Sensors.Single();

            Assert.AreEqual(1, missing.MissingValueStreak);

            Assert.IsFalse(missing.IsStale);
        }

        /// <summary>
        /// Verifies full mapping with an unchanged revision after a direct sensor receives a new value.
        /// </summary>
        [TestMethod]
        public void MapVersionedHardwareCollection_ForceFullMappingReadsUnchangedRevision()
        {
            // Arrange
            const int StaleThreshold = 2;

            var mapper    = new BlackSharpHardwareMonitorModelMapper();
            var timestamp = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            var sensor    = new DirectTestSensor { Value = 41D };
            var device    = new TestHardware("storage", HardwareType.Storage, null, new[] { sensor });

            var entries   = new[] { new HardwareRefreshEntry(device, 1) };
            var previous  = mapper.MapVersionedHardwareCollection(entries, timestamp, null, StaleThreshold);

            sensor.Value = 42D;

            // Act
            var current = mapper.MapVersionedHardwareCollection(entries, timestamp.AddSeconds(1), previous, StaleThreshold, true);

            // Assert
            Assert.AreEqual(42D, current.Single().Sensors.Single().Value);
        }

        /// <summary>
        /// Verifies that a new culture updates names on an unchanged revision.
        /// The mapped identities and readings remain intact.
        /// </summary>
        [TestMethod]
        public void MapVersionedHardwareCollection_CultureChangePreservesIdentityAndReadings()
        {
            // Arrange
            const int StaleThreshold = 2;

            var originalCulture = HardwareLocalization.Culture;
            var mapper          = new BlackSharpHardwareMonitorModelMapper();
            var timestamp       = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

            var sensor          = new DirectTestSensor { ID = "temperature", Value = 41D };
            var information     = new TestInformation(HardwareInformationKind.Version);
            var device          = new TestHardware("storage", HardwareType.Storage, new[] { information }, new[] { sensor });

            var entries         = new[] { new HardwareRefreshEntry(device, 1) };

            try
            {
                HardwareLocalization.Culture = CultureInfo.GetCultureInfo("en-US");

                var previous = mapper.MapVersionedHardwareCollection(entries, timestamp, null, StaleThreshold);
                var original = previous.Single();
                var reading  = original.Sensors.Single();
                var reads    = sensor.ValueReadCount;

                // Act
                HardwareLocalization.Culture = CultureInfo.GetCultureInfo("de-DE");
                device.Name                  = "Gerät";
                device.Model                 = "Gerätemodell";
                sensor.Name                  = "Temperatur";
                sensor.Value                 = null;
                information.Name             = "Firmware-Version";

                var current = mapper.MapVersionedHardwareCollection(entries, timestamp.AddSeconds(5), previous, StaleThreshold).Single();

                // Assert
                Assert.AreEqual("Gerät", current.Name);
                Assert.AreEqual("Gerätemodell", current.Model);
                Assert.AreEqual("Firmware-Version", current.Information.Single().Name);
                Assert.AreEqual(original.HardwareID, current.HardwareID);

                var localizedReading = current.Sensors.Single();
                Assert.AreEqual("Temperatur", localizedReading.Name);
                Assert.AreEqual(reading.SensorID, localizedReading.SensorID);
                Assert.AreEqual(reading.Value, localizedReading.Value);
                Assert.AreEqual(reading.TimestampUtc, localizedReading.TimestampUtc);
                Assert.AreEqual(reading.MissingValueStreak, localizedReading.MissingValueStreak);
                Assert.AreEqual(reads, sensor.ValueReadCount);
            }
            finally
            {
                HardwareLocalization.Culture = originalCulture;
            }
        }

        /// <summary>
        /// Verifies that changed topology maps new roots even when their revisions match the previous roots.
        /// </summary>
        [TestMethod]
        public void MapVersionedHardwareCollection_MapsReplacementsAndRetainsReorderedRoots()
        {
            // Arrange
            const int StaleThreshold = 2;

            var mapper    = new BlackSharpHardwareMonitorModelMapper();
            var timestamp = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            var sensor    = new DirectTestSensor { Value = 41D };

            var original = new TestHardware("storage", HardwareType.Storage, null, new[] { sensor });
            var retained = new TestHardware("cpu"    , HardwareType.CPU);
            var removed  = new TestHardware("removed", HardwareType.Other);

            var previous = mapper.MapVersionedHardwareCollection(
                new[] { new HardwareRefreshEntry(original, 1), new HardwareRefreshEntry(retained, 1), new HardwareRefreshEntry(removed, 1) },
                timestamp, null, StaleThreshold);

            var replacement = new TestHardware(original.ID, HardwareType.Storage, null, new[] { new DirectTestSensor { Value = 44D } });
            var added       = new TestHardware("added"    , HardwareType.Other);

            // Act
            var current = mapper.MapVersionedHardwareCollection(
                new[] { new HardwareRefreshEntry(retained, 1), new HardwareRefreshEntry(replacement, 1), new HardwareRefreshEntry(added, 1) },
                timestamp.AddSeconds(1), previous, StaleThreshold);

            // Assert
            CollectionAssert.AreEqual(new[] { retained.ID, replacement.ID, added.ID }, current.Select(item => item.HardwareID).ToArray());

            Assert.AreSame(previous[1], current[0]);

            Assert.AreEqual(44D, current[1].Sensors.Single().Value);
        }

        /// <summary>
        /// Verifies fan projection and lookup using the control ID.
        /// </summary>
        [TestMethod]
        public void FanControlMappingTracksCapabilitiesAndChanges()
        {
            // Arrange
            var fan = new TestFanControl(HardwareFanControlMode.Automatic)
            {
                ID                  = "fan-1",
                SupportedModes      = GetEnumValues<HardwareFanControlMode>(),
                CurrentDutyPercent  = 42,
                CanSetManualDuty    = true,
                CanSetAutomaticMode = true,
                CanSetCurvePoints   = true,
                CanSetConfiguration = true,
                CanWrite            = true,
                IsWriteRestricted   = true,
                WriteSafetyNote     = "experimental",
            };

            var hardware = new TestHardware("hardware", HardwareType.Cooling)
            {
                ControlItems = new IControl[] { new TestControl(HardwareControlType.Other), fan },
            };

            // Act and assert
            var first = BlackSharpHardwareMonitorControlMapper.MapControl(fan, null);
            var same  = BlackSharpHardwareMonitorControlMapper.MapControl(fan, first);

            Assert.AreSame(first, same);
            Assert.AreSame(fan, BlackSharpHardwareMonitorBackend.FindFanControl(hardware, first.ControlID));

            Assert.IsTrue(first.IsFanControl);

            Assert.AreEqual(GetEnumValues<HardwareFanControlMode>().Length, first.SupportedModes.Count);

            fan.CurrentDutyPercent = 43;
            var changed = BlackSharpHardwareMonitorControlMapper.MapControl(fan, first);

            Assert.AreNotSame(first, changed);

            Assert.IsNull(BlackSharpHardwareMonitorBackend.FindFanControl(hardware, "missing"));
            Assert.IsNull(BlackSharpHardwareMonitorBackend.FindHardware(new[] { hardware }, "missing"));

            var generic      = new TestControl(HardwareControlType.Voltage);
            var genericModel = BlackSharpHardwareMonitorControlMapper.MapControl(generic, null);

            Assert.IsFalse(genericModel.IsFanControl);

            Assert.AreSame(genericModel, BlackSharpHardwareMonitorControlMapper.MapControl(generic, genericModel));
        }

        /// <summary>
        /// Checks that the mapped fan control retains its manual target when measured duty is unavailable.
        /// Changing or clearing the target produces a new control model.
        /// </summary>
        [TestMethod]
        public void FanControlMappingPreservesManualTargetsWithoutMeasuredDuty()
        {
            // Arrange
            var fan = new TestFanControl(HardwareFanControlMode.ManualDuty)
            {
                ManualDutyPercent = 33,
            };

            // Act
            var first = BlackSharpHardwareMonitorControlMapper.MapControl(fan, null);
            var same  = BlackSharpHardwareMonitorControlMapper.MapControl(fan, first);

            fan.ManualDutyPercent = 64;

            var changed = BlackSharpHardwareMonitorControlMapper.MapControl(fan, first);

            fan.ManualDutyPercent = null;

            var cleared = BlackSharpHardwareMonitorControlMapper.MapControl(fan, changed);

            // Assert
            Assert.IsNull(first.CurrentDutyPercent);

            Assert.AreEqual(33D, first.ManualDutyPercent);

            Assert.AreSame(first, same);
            Assert.AreNotSame(first, changed);

            Assert.AreEqual(64D, changed.ManualDutyPercent);

            Assert.AreNotSame(changed, cleared);

            Assert.IsNull(cleared.ManualDutyPercent);
        }

        #endregion

        #region Private

        /// <summary>
        /// Gets all values of an enum on every target framework.
        /// </summary>
        /// <typeparam name="TEnum">The enum type.</typeparam>
        /// <returns>All declared enum values.</returns>
        private static TEnum[] GetEnumValues<TEnum>()
            where TEnum : struct
        {
            return (TEnum[]) Enum.GetValues(typeof(TEnum));
        }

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
            /// Gets the raw SMBIOS option requested for each report.
            /// </summary>
            internal List<bool> IncludeSMBIOSRequests { get; } = new();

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
                bool includeSMBIOSData,
                bool refresh,
                CancellationToken cancellationToken)
            {
                IncludeSMBIOSRequests.Add(includeSMBIOSData);

                // Format the engine report with no raw firmware data.
                return refresh
                     ? monitor.RefreshAndGetReportAsync(false, cancellationToken)
                     : monitor.GetReportAsync(false, cancellationToken);
            }

            #endregion
        }

        sealed class TestHardware : IHardware, IHardwareStateProvider
        {
            #region Constructor

            public TestHardware(
                string id,
                HardwareType hardwareType,
                IReadOnlyList<IHardwareInformation> information = null,
                IReadOnlyList<ISensor> sensors = null,
                IReadOnlyList<IControl> controls = null,
                IReadOnlyList<IHardwareState> state = null)
            {
                ID           = id;
                HardwareType = hardwareType;
                Information  = information ?? Array.Empty<IHardwareInformation>();
                Sensors      = sensors ?? Array.Empty<ISensor>();
                ControlItems = controls ?? Array.Empty<IControl>();
                State        = state ?? Array.Empty<IHardwareState>();
            }

            #endregion

            #region Properties

            public string ID { get; }

            public string Name { get; set; } = "Hardware";

            public HardwareType HardwareType { get; }

            public string Manufacturer { get; set; } = "Manufacturer";

            public string Model { get; set; } = "Model";

            public string SerialNumber { get; set; } = "Serial";

            public IReadOnlyList<IHardwareInformation> Information { get; }

            public IReadOnlyList<ISensor> Sensors { get; }

            /// <summary>
            /// Gets or sets a failure reported when the monitor reads controls.
            /// </summary>
            internal IOException ControlReadFailure { get; set; }

            /// <inheritdoc/>
            public IReadOnlyList<IControl> Controls => ControlReadFailure == null ? ControlItems : throw ControlReadFailure;

            public IReadOnlyList<IControl> ControlItems { get; set; }

            public IReadOnlyList<IHardware> SubHardware => SubHardwareItems;

            public IReadOnlyList<IHardware> SubHardwareItems { get; set; } = Array.Empty<IHardware>();

            public IReadOnlyList<IHardwareState> State { get; }

            #endregion

            #region Public

            public void Refresh() { }

            #endregion
        }

        /// <summary>
        /// Provides a directly published sensor for fallback lifecycle tests.
        /// </summary>
        sealed class DirectTestSensor : ISensor
        {
            #region Fields

            private double? _value;

            #endregion

            #region Properties

            /// <inheritdoc/>
            public string ID { get; set; } = "direct-sensor";

            /// <inheritdoc/>
            public string Name { get; set; } = "Direct sensor";

            /// <inheritdoc/>
            public HardwareSensorType SensorType { get; } = HardwareSensorType.Temperature;

            /// <inheritdoc/>
            public double? Value
            {
                get
                {
                    ++ValueReadCount;

                    return _value;
                }

                set { _value = value; }
            }

            /// <summary>
            /// Gets the number of reads of the sensor value.
            /// </summary>
            public int ValueReadCount { get; private set; }

            /// <inheritdoc/>
            public string Unit { get; } = "°C";

            #endregion
        }

        sealed class TestSensor : ISensor, ISensorLifecycleState
        {
            #region Constructor

            public TestSensor(HardwareSensorType type, string id = "sensor")
            {
                SensorType = type;
                ID         = id;
            }

            #endregion

            #region Properties

            public string ID { get; }

            public string Name { get; set; } = "Sensor";

            public HardwareSensorType SensorType { get; }

            public double? Value { get; set; } = 12.5;

            public bool IsStale { get; set; }

            public double? LastValidValue { get; set; }

            public int StaleAfterMissingValues { get; set; } = 25;

            public string Unit { get; set; } = "unit";

            #endregion
        }

        class TestControl : IControl
        {
            #region Constructor

            public TestControl(HardwareControlType type, string id = "control")
            {
                ControlType = type;
                ID          = id;
            }

            #endregion

            #region Properties

            public string ID { get; set; }

            public string Name { get; set; } = "Control";

            public HardwareControlType ControlType { get; }

            public bool CanWrite { get; set; }

            public bool IsWriteRestricted { get; set; }

            public string WriteSafetyNote { get; set; } = string.Empty;

            #endregion
        }

        sealed class TestFanControl : TestControl, IFanControl
        {
            #region Constructor

            public TestFanControl(HardwareFanControlMode mode)
                : base(HardwareControlType.Fan, "fan")
            {
                CurrentMode = mode;
            }

            #endregion

            #region Properties

            public string SensorID { get; set; } = "sensor";

            public double? CurrentDutyPercent { get; set; }

            /// <inheritdoc/>
            public double? ManualDutyPercent { get; set; }

            public HardwareFanControlMode CurrentMode { get; }

            public IReadOnlyList<HardwareFanControlMode> SupportedModes { get; set; } = Array.Empty<HardwareFanControlMode>();

            public bool CanSetManualDuty { get; set; }

            public bool CanSetAutomaticMode { get; set; }

            public bool CanSetCurvePoints { get; set; }

            public bool CanSetConfiguration { get; set; }

            #endregion
        }

        sealed class TestInformation : IHardwareInformation
        {
            #region Constructor

            public TestInformation(HardwareInformationKind kind)
            {
                InformationKind = kind;
            }

            #endregion

            #region Properties

            public string ID => "information" + (int)InformationKind;

            public string Name { get; set; } = "Information";

            public string Category => "Category";

            public HardwareInformationKind InformationKind { get; }

            public string Value => "Value";

            public string RawValue => "Raw";

            public IReadOnlyList<IHardwareInformation> Children => Array.Empty<IHardwareInformation>();

            #endregion
        }

        sealed class TestState : IHardwareState
        {
            #region Constructor

            public TestState(HardwareStateKind kind)
            {
                StateKind = kind;
            }

            #endregion

            #region Properties

            public string ID => "state" + (int)StateKind;

            public string Name => "State";

            public HardwareStateKind StateKind { get; }

            /// <inheritdoc/>
            public string Value { get; set; } = "Value";

            public string RawValue => "Raw";

            public IReadOnlyList<IHardwareState> Children => Array.Empty<IHardwareState>();

            #endregion
        }

        #endregion
    }
}

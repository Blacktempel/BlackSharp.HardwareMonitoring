// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Extensions;
using BlackSharp.Core.Logging;
using BlackSharp.Driver.Configuration;
using BlackSharp.Driver.Interop.Enums;
using BlackSharp.Driver.Logging;
using BlackSharp.Driver.Services.Linux;
using BlackSharp.Hardware;
using BlackSharp.Hardware.Abstractions.Interfaces;
using BlackSharp.Hardware.Abstractions.Logging;
using BlackSharp.Hardware.ACPI.Reader;
using BlackSharp.Hardware.Constants;
using BlackSharp.Hardware.Localization;
using BlackSharp.Hardware.Reporting;
using BlackSharp.HardwareMonitoring.Backend.BlackSharp.Factories;
using BlackSharp.HardwareMonitoring.Backend.BlackSharp.Mapping;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Reporting;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;
using BlackSharp.HardwareMonitoring.Service.Backends;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using HardwareMonitorEngine = BlackSharp.Hardware.HardwareMonitor;
using MonitorHardwareKind = BlackSharp.HardwareMonitoring.Contracts.Telemetry.HardwareKind;
using PlatformOperatingSystem = BlackSharp.Core.Platform.OperatingSystem;

namespace BlackSharp.HardwareMonitoring.Backend.BlackSharp.Backends
{
    /// <summary>
    /// Provides the black sharp hardware monitor backend implementation used by the hardware monitoring system.
    /// </summary>
    public sealed class BlackSharpHardwareMonitorBackend :
        IHardwareMonitorBackend,
        IHardwareMonitorCultureBackend,
        IHardwareMonitorLoggingBackend,
        IHardwareMonitorIoctlLoggingBackend,
        IHardwareMonitorLocalizedSnapshotBackend
    {
        #region Constructor

        /// <summary>
        /// Initializes a new instance of the <see cref="BlackSharpHardwareMonitorBackend"/> class.
        /// </summary>
        public BlackSharpHardwareMonitorBackend()
            : this(null)
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="BlackSharpHardwareMonitorBackend"/> class.
        /// </summary>
        /// <param name="serviceOptions">The service options used by the operation.</param>
        public BlackSharpHardwareMonitorBackend(HardwareMonitorServiceOptions serviceOptions)
            : this(serviceOptions, new BlackSharpMonitorHost())
        {
        }

        /// <summary>
        /// Initializes a backend with the supplied host operations.
        /// </summary>
        /// <param name="serviceOptions">The service options, or null for a standalone backend.</param>
        /// <param name="host">Provides Linux driver installation and hardware report operations.</param>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="host"/> is <see langword="null"/>.</exception>
        internal BlackSharpHardwareMonitorBackend(
            HardwareMonitorServiceOptions serviceOptions,
            IBlackSharpMonitorHost host)
        {
            _serviceOptions = serviceOptions;
            _host           = host ?? throw new ArgumentNullException(nameof(host));

            if (serviceOptions != null)
            {
                var configurationDirectory = string.IsNullOrWhiteSpace(serviceOptions.ConfigurationPath)
                    ? HardwareMonitorConfigurationPaths.GetConfigurationDirectory()
                    : Path.GetDirectoryName(serviceOptions.ConfigurationPath);

                _logDirectory = HardwareMonitorConfigurationPaths.GetServiceLogDirectory(
                    configurationDirectory, HardwareAssemblyLogging.LogDirectoryName);

                HardwareAssemblyLogging.ConfigureLogDirectory(Path.Combine(_logDirectory, HardwareAssemblyLogging.LogDirectoryName));
                HardwareAssemblyLogging.SetLogLevel(serviceOptions.LogLevel);

                _backendLogger = new Logger(Path.Combine(_logDirectory, BackendLogFileName), serviceOptions.LogLevel);

                DriverLog.ConfigureFilePath(Path.Combine(_logDirectory, DriverLog.LogFileName));

                DriverLog.LogLevel            = serviceOptions.LogLevel;
                DriverLog.IoctlLoggingEnabled = serviceOptions.EnableIoctlLogging;
            }
        }

        #endregion

        #region Fields

        /// <summary>
        /// Identifies the BlackSharp hardware-monitoring backend.
        /// </summary>
        public const string BackendID = "BlackSharp";

        /// <summary>
        /// Names diagnostics emitted by the monitoring backend itself.
        /// </summary>
        private const string BackendLogFileName = "backend-blacksharp.log";

        /// <summary>
        /// Identifies the BlackSharp.Driver assembly running on the service host.
        /// </summary>
        private static readonly string s_driverAssemblyVersion =
            typeof(DriverOptions).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            ?? typeof(DriverOptions).Assembly.GetName().Version?.ToString()
            ?? string.Empty;

        /// <summary>
        /// Holds the hash generated for the driver.
        /// </summary>
        private static readonly string s_driverHash = PlatformOperatingSystem.IsWindows()
            ? new DriverOptions().ExpectedDriverHash ?? string.Empty
            : string.Empty;

        /// <summary>
        /// Stores the monitor semaphore state associated with this instance.
        /// </summary>
        private readonly SemaphoreSlim                                  _monitorSemaphore = new(1, 1);

        /// <summary>
        /// Stores the log directory for service-hosted diagnostics.
        /// </summary>
        private readonly string                                         _logDirectory;

        /// <summary>
        /// Stores the file-backed logger for backend diagnostics.
        /// </summary>
        private readonly Logger                                         _backendLogger;

        /// <summary>
        /// Stores the service options state associated with this instance.
        /// </summary>
        private readonly HardwareMonitorServiceOptions                  _serviceOptions;

        /// <summary>
        /// Stores the host operations used for Linux driver checks and hardware reports.
        /// </summary>
        private readonly IBlackSharpMonitorHost                         _host;

        /// <summary>
        /// Stores the timing diagnostics state associated with this instance.
        /// </summary>
        private readonly HardwareMonitorServiceTimingDiagnostics        _timingDiagnostics = new();

        /// <summary>
        /// Stores the active hardware options state associated with this instance.
        /// </summary>
        private HardwareMonitorHardwareOptions                          _activeHardwareOptions;

        /// <summary>
        /// Stores the active include hidden sensors state associated with this instance.
        /// </summary>
        private bool                                                    _activeIncludeHiddenSensors;

        /// <summary>
        /// Stores the most recently published hardware snapshot.
        /// </summary>
        private HardwareMonitorSnapshot                                 _currentSnapshot          = HardwareMonitorSnapshot.Empty;

        /// <summary>
        /// Defines the expected size of delta update count.
        /// </summary>
        private long                                                    _deltaUpdateCount;

        /// <summary>
        /// Stores the disposed state associated with this instance.
        /// </summary>
        private bool                                                    _disposed;

        /// <summary>
        /// Stores whether the embedded Linux DKMS installation was attempted for this backend instance.
        /// </summary>
        private bool                                                    _linuxDkmsInstallationAttempted;

        /// <summary>
        /// Stores a non-fatal Linux DKMS installation error for transport in hardware snapshots.
        /// </summary>
        private string                                                  _linuxDkmsInstallationError = string.Empty;

        /// <summary>
        /// Defines the expected size of full snapshot update count.
        /// </summary>
        private long                                                    _fullSnapshotUpdateCount;

        /// <summary>
        /// Maps hardware objects while retaining metadata for the active monitor instance.
        /// </summary>
        private BlackSharpHardwareMonitorModelMapper                    _modelMapper = new();

        /// <summary>
        /// Stores the last full snapshot reason state associated with this instance.
        /// </summary>
        private string                                                  _lastFullSnapshotReason = string.Empty;

        /// <summary>
        /// Stores the monitor state associated with this instance.
        /// </summary>
        private HardwareMonitorEngine                                   _monitor;

        /// <summary>
        /// Tracks the monitor instance whose passive SMBus inventory was last mapped.
        /// </summary>
        private HardwareMonitorEngine                                   _smbusInventoryMonitor;

        /// <summary>
        /// Caches PCI candidates because normal sensor refreshes need no PCI rescan.
        /// </summary>
        private IReadOnlyList<SMBusCandidateModel>                      _smbusCandidates = Array.Empty<SMBusCandidateModel>();
        /// <summary>
        /// Stores the configured hardware rediscovery interval in ticks.
        /// </summary>
        private long                                                    _rediscoveryIntervalTicks =
            HardwareMonitorEngine.DefaultRediscoveryInterval.Ticks;

        /// <summary>
        /// Stores the snapshot revision state associated with this instance.
        /// </summary>
        private long                                                    _snapshotRevision;

#endregion

        #region Properties

        /// <inheritdoc/>
        public HardwareMonitorSnapshot CurrentSnapshot => _currentSnapshot;

        /// <inheritdoc/>
        public string ID => BackendID;

        /// <inheritdoc/>
        public HardwareMonitorHardwareOptions HardwareOptions { get; set; } = new();

        /// <inheritdoc/>
        public bool IncludeHiddenSensors { get; set; }

        /// <inheritdoc/>
        public TimeSpan RediscoveryInterval
        {
            get => TimeSpan.FromTicks(Interlocked.Read(ref _rediscoveryIntervalTicks));
            set
            {
                ValidateRediscoveryInterval(value);

                Interlocked.Exchange(ref _rediscoveryIntervalTicks, value.Ticks);

                var monitor = _monitor;

                if (monitor != null)
                {
                    monitor.RediscoveryInterval = value;
                }
            }
        }

        #endregion

        #region Public

        /// <inheritdoc/>
        public async Task<HardwareMonitorSnapshot> DiscoverHardwareAsync(CancellationToken cancellationToken)
        {
            ThrowIfDisposed();

            await _monitorSemaphore.WaitAsync(cancellationToken).ConfigureAwait(false);

            var totalStopwatch = Stopwatch.StartNew();

            try
            {
                ThrowIfDisposed();

                await EnsureLinuxDkmsDriverAsync(cancellationToken).ConfigureAwait(false);

                var hardwareOptions      = HardwareMonitorHardwareOptions.CloneOrDefault(HardwareOptions);
                var includeHiddenSensors = IncludeHiddenSensors;

                if (_monitor != null
                 && HardwareMonitorHardwareOptions.AreEquivalent(_activeHardwareOptions, hardwareOptions)
                 && _activeIncludeHiddenSensors == includeHiddenSensors)
                {
                    _timingDiagnostics.LastPreviousMonitorDisposeDurationMilliseconds = 0;
                    _timingDiagnostics.LastCreateMonitorBuilderDurationMilliseconds    = 0;
                    _timingDiagnostics.LastMonitorOpenDurationMilliseconds             = 0;

                    await _monitor.RefreshAsync(cancellationToken).ConfigureAwait(false);

                    _timingDiagnostics.LastMonitorRefreshDurationMilliseconds =
                        _monitor.LastRefreshDurationMilliseconds;

                    return UpdateCurrentSnapshot();
                }

                var previousMonitor = _monitor;

                _monitor               = null;
                _activeHardwareOptions = null;
                _modelMapper           = new BlackSharpHardwareMonitorModelMapper();

                var disposeStopwatch = Stopwatch.StartNew();

                previousMonitor?.Dispose();

                disposeStopwatch.Stop();

                _timingDiagnostics.LastPreviousMonitorDisposeDurationMilliseconds =
                    TimeSpanExtensions.ToDurationMilliseconds(disposeStopwatch.Elapsed);

                HardwareMonitorEngine monitor = null;

                // One unavailable platform backend must not prevent the remaining hardware providers from starting.
                try
                {
                    var builderStopwatch = Stopwatch.StartNew();
                    var builder          = CreateMonitorBuilder(hardwareOptions, includeHiddenSensors);

                    builderStopwatch.Stop();

                    _timingDiagnostics.LastCreateMonitorBuilderDurationMilliseconds =
                        TimeSpanExtensions.ToDurationMilliseconds(builderStopwatch.Elapsed);

                    var openStopwatch = Stopwatch.StartNew();

                    monitor = await builder
                        .OpenAsync(cancellationToken)
                        .ConfigureAwait(false);

                    openStopwatch.Stop();

                    _timingDiagnostics.LastMonitorOpenDurationMilliseconds =
                        TimeSpanExtensions.ToDurationMilliseconds(openStopwatch.Elapsed);
                    _timingDiagnostics.LastMonitorRefreshDurationMilliseconds = null;

                    monitor.RediscoveryInterval = RediscoveryInterval;

                    _monitor                    = monitor;
                    _activeHardwareOptions      = hardwareOptions;
                    _activeIncludeHiddenSensors = includeHiddenSensors;

                    return UpdateCurrentSnapshot();
                }
                catch
                {
                    monitor?.Dispose();
                    throw;
                }
            }
            finally
            {
                totalStopwatch.Stop();

                _timingDiagnostics.LastDiscoverHardwareDurationMilliseconds =
                    TimeSpanExtensions.ToDurationMilliseconds(totalStopwatch.Elapsed);

                _monitorSemaphore.Release();
            }
        }

        /// <inheritdoc/>
        public Task<ACPITableSnapshot> GetACPITablesAsync(CancellationToken cancellationToken)
        {
            ThrowIfDisposed();

            return Task.Run(() =>
            {
                cancellationToken.ThrowIfCancellationRequested();

                var result = ACPITableReader.ReadAll();

                cancellationToken.ThrowIfCancellationRequested();

                return new ACPITableSnapshot
                {
                    Tables = result.Tables.Select(table => new ACPITableSnapshotEntry
                    {
                        Name      = table.Name,
                        Signature = table.Signature,
                        Length    = table.Data.Length,
                        Data      = table.Data,
                    }).ToArray(),
                    Issues = result.Issues.Select(issue => new ACPITableSnapshotIssue
                    {
                        Name   = issue.Name,
                        Reason = issue.Reason.ToString(),
                    }).ToArray(),
                };
            }, cancellationToken);
        }

        /// <inheritdoc/>
        public Task<HardwareMonitorReportResult> GetHardwareReportAsync(
            HardwareMonitorReportKind reportKind,
            CancellationToken cancellationToken)
        {
            return GetHardwareReportAsync(new HardwareMonitorReportOptions { ReportKind = reportKind }, cancellationToken);
        }

        /// <inheritdoc/>
        public async Task<HardwareMonitorReportResult> GetHardwareReportAsync(
            HardwareMonitorReportOptions options,
            CancellationToken cancellationToken)
        {
            ThrowIfDisposed();

            options.Validate();

            // Serialize report generation with refresh and fan-control operations because they share one monitor instance.
            await _monitorSemaphore.WaitAsync(cancellationToken).ConfigureAwait(false);

            var totalStopwatch = Stopwatch.StartNew();

            try
            {
                ThrowIfDisposed();

                var refresh = _monitor != null;

                if (!refresh)
                {
                    var hardwareOptions      = HardwareMonitorHardwareOptions.CloneOrDefault(HardwareOptions);
                    var includeHiddenSensors = IncludeHiddenSensors;
                    var builderStopwatch     = Stopwatch.StartNew();
                    var builder              = CreateMonitorBuilder(hardwareOptions, includeHiddenSensors);

                    builderStopwatch.Stop();

                    _timingDiagnostics.LastCreateMonitorBuilderDurationMilliseconds =
                        TimeSpanExtensions.ToDurationMilliseconds(builderStopwatch.Elapsed);

                    var openStopwatch = Stopwatch.StartNew();

                    _monitor = await builder
                        .OpenAsync(cancellationToken)
                        .ConfigureAwait(false);

                    _monitor.RediscoveryInterval = RediscoveryInterval;
                    _activeHardwareOptions       = hardwareOptions;
                    _activeIncludeHiddenSensors  = includeHiddenSensors;

                    openStopwatch.Stop();

                    _timingDiagnostics.LastMonitorOpenDurationMilliseconds =
                        TimeSpanExtensions.ToDurationMilliseconds(openStopwatch.Elapsed);
                    _timingDiagnostics.LastMonitorRefreshDurationMilliseconds = null;
                }

                var reportOptions = new HardwareReportOptions
                {
                    HardwareTypes           = options.IncludesAllCategories
                                            ? null
                                            : options.Categories.Select(BlackSharpHardwareMonitorModelMapper.MapHardwareType).ToArray(),
                    IncludeComputerName     = options.IncludeComputerName,
                    IncludeUserName         = options.IncludeUserName,
                    IncludeSMBIOSData       = options.ReportKind == HardwareMonitorReportKind.Extended
                                           && options.Categories.Contains(MonitorHardwareKind.Firmware),
                    IncludeSMBusDiagnostics = options.Categories.Contains(MonitorHardwareKind.Memory)
                                           || options.Categories.Contains(MonitorHardwareKind.SuperIO),
                };

                var reportText = await _host.ReadMonitorReportAsync(
                    _monitor,
                    reportOptions,
                    refresh,
                    cancellationToken).ConfigureAwait(false);

                if (refresh)
                {
                    _timingDiagnostics.LastMonitorRefreshDurationMilliseconds = _monitor.LastRefreshDurationMilliseconds;
                }

                _timingDiagnostics.LastReportBuildDurationMilliseconds = _monitor.LastReportBuildDurationMilliseconds;

                UpdateCurrentSnapshot();

                _timingDiagnostics.LastGetHardwareReportDurationMilliseconds =
                    TimeSpanExtensions.ToDurationMilliseconds(totalStopwatch.Elapsed);

                UpdateProtocolTimingDiagnostics();

                var configuration = HardwareMonitorConfigurationReportBuilder.AppendServiceConfiguration(
                    reportText,
                    _serviceOptions,
                    _timingDiagnostics,
                    options);

                return new HardwareMonitorReportResult
                {
                    ReportText = reportOptions.MaskIdentities(configuration),
                    ReportKind = options.ReportKind,
                    Snapshot   = HardwareReportSnapshot.Select(_currentSnapshot, options, reportOptions),
                };
            }
            finally
            {
                totalStopwatch.Stop();

                _timingDiagnostics.LastGetHardwareReportDurationMilliseconds =
                    TimeSpanExtensions.ToDurationMilliseconds(totalStopwatch.Elapsed);

                _monitorSemaphore.Release();
            }
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;

            _monitorSemaphore.Wait();

            try
            {
                _monitor?.Dispose();

                _monitor               = null;
                _activeHardwareOptions = null;
                _currentSnapshot       = HardwareMonitorSnapshot.Empty;
                _modelMapper           = new BlackSharpHardwareMonitorModelMapper();
            }
            finally
            {
                _monitorSemaphore.Release();

                _monitorSemaphore.Dispose();
            }
        }

        /// <inheritdoc/>
        /// <exception cref="ArgumentNullException"><paramref name="culture"/> is <see langword="null"/>.</exception>
        public void SetCulture(CultureInfo culture)
        {
            HardwareLocalization.Culture = culture ?? throw new ArgumentNullException(nameof(culture));
        }

        /// <inheritdoc/>
        public void SetLogLevel(LogLevel level)
        {
            if (!Enum.IsDefined(typeof(LogLevel), level))
            {
                throw new ArgumentOutOfRangeException(nameof(level));
            }

            if (_serviceOptions != null)
            {
                _serviceOptions.LogLevel = level;
            }

            if (_backendLogger != null)
            {
                _backendLogger.LogLevel = level;
            }

            DriverLog.LogLevel = level;

            HardwareAssemblyLogging.SetLogLevel(level);
        }

        /// <inheritdoc/>
        public void SetIoctlLoggingEnabled(bool enabled)
        {
            if (_serviceOptions != null)
            {
                _serviceOptions.EnableIoctlLogging = enabled;
            }

            DriverLog.IoctlLoggingEnabled = enabled;
        }

        /// <inheritdoc/>
        public Task<HardwareMonitorSnapshot> RefreshHardwareAsync(CancellationToken cancellationToken)
        {
            return RefreshHardwareCoreAsync(null, cancellationToken);
        }

        /// <inheritdoc/>
        public async Task<HardwareMonitorSnapshot> RefreshLocalizedSnapshotAsync(CancellationToken cancellationToken)
        {
            ThrowIfDisposed();

            await _monitorSemaphore.WaitAsync(cancellationToken).ConfigureAwait(false);

            try
            {
                ThrowIfDisposed();

                return _monitor == null
                     ? _currentSnapshot
                     : UpdateCurrentSnapshot(true, true);
            }
            finally
            {
                _monitorSemaphore.Release();
            }
        }

        /// <inheritdoc/>
        public Task<HardwareMonitorSnapshot> RefreshHardwareAsync(
            IReadOnlyCollection<MonitorHardwareKind> hardwareKinds,
            CancellationToken cancellationToken)
        {
            if (hardwareKinds == null)
            {
                throw new ArgumentNullException(nameof(hardwareKinds));
            }

            return RefreshHardwareCoreAsync(hardwareKinds, cancellationToken);
        }

        /// <summary>
        /// Refreshes all hardware or a selected set of hardware categories under the monitor-wide lock.
        /// </summary>
        /// <param name="hardwareKinds">The selected categories, or <see langword="null"/> to refresh everything.</param>
        /// <param name="cancellationToken">A token that signals when the operation should be canceled.</param>
        /// <returns>The complete hardware snapshot after the refresh.</returns>
        private async Task<HardwareMonitorSnapshot> RefreshHardwareCoreAsync(
            IReadOnlyCollection<MonitorHardwareKind> hardwareKinds,
            CancellationToken cancellationToken)
        {
            ThrowIfDisposed();

            // Refresh and map the snapshot under the monitor-wide lock so consumers never observe a partially updated tree.
            await _monitorSemaphore.WaitAsync(cancellationToken).ConfigureAwait(false);

            var totalStopwatch = Stopwatch.StartNew();

            try
            {
                ThrowIfDisposed();

                if (_monitor == null)
                {
                    var hardwareOptions      = HardwareMonitorHardwareOptions.CloneOrDefault(HardwareOptions);
                    var includeHiddenSensors = IncludeHiddenSensors;
                    var builderStopwatch     = Stopwatch.StartNew();
                    var builder              = CreateMonitorBuilder(hardwareOptions, includeHiddenSensors);

                    builderStopwatch.Stop();

                    _timingDiagnostics.LastCreateMonitorBuilderDurationMilliseconds =
                        TimeSpanExtensions.ToDurationMilliseconds(builderStopwatch.Elapsed);

                    var openStopwatch = Stopwatch.StartNew();

                    _monitor = await builder
                        .OpenAsync(cancellationToken)
                        .ConfigureAwait(false);

                    _monitor.RediscoveryInterval = RediscoveryInterval;
                    _activeHardwareOptions      = hardwareOptions;
                    _activeIncludeHiddenSensors = includeHiddenSensors;

                    openStopwatch.Stop();

                    _timingDiagnostics.LastMonitorOpenDurationMilliseconds =
                        TimeSpanExtensions.ToDurationMilliseconds(openStopwatch.Elapsed);
                    _timingDiagnostics.LastMonitorRefreshDurationMilliseconds = null;
                }
                else
                {
                    if (hardwareKinds == null)
                    {
                        await _monitor.RefreshAsync(cancellationToken).ConfigureAwait(false);
                    }
                    else
                    {
                        await _monitor.RefreshAsync(
                            hardwareKinds.Select(BlackSharpHardwareMonitorModelMapper.MapHardwareType).ToArray(),
                            cancellationToken).ConfigureAwait(false);
                    }

                    _timingDiagnostics.LastMonitorRefreshDurationMilliseconds =
                        _monitor.LastRefreshDurationMilliseconds;
                }

                return UpdateCurrentSnapshot(hardwareKinds == null);
            }
            finally
            {
                totalStopwatch.Stop();

                _timingDiagnostics.LastRefreshHardwareDurationMilliseconds =
                    TimeSpanExtensions.ToDurationMilliseconds(totalStopwatch.Elapsed);

                _monitorSemaphore.Release();
            }
        }

        /// <inheritdoc/>
        public Task<HardwareMonitorCommandResult> TrySetAutomaticFanControlAsync(
            string hardwareID,
            string controlID,
            CancellationToken cancellationToken)
        {
            return ExecuteFanControlCommandAsync(
                hardwareID,
                controlID,
                null,
                cancellationToken);
        }

        /// <inheritdoc/>
        public Task<HardwareMonitorCommandResult> TrySetManualFanDutyPercentAsync(
            string hardwareID,
            string controlID,
            int dutyPercent,
            CancellationToken cancellationToken)
        {
            dutyPercent = Math.Min(Math.Max(dutyPercent, 0), 100);

            return ExecuteFanControlCommandAsync(
                hardwareID,
                controlID,
                dutyPercent,
                cancellationToken);
        }

        /// <inheritdoc/>
        public void RecordHardwareUpdateDelivery(bool isDelta, string fullSnapshotReason = null)
        {
            if (isDelta)
            {
                Interlocked.Increment(ref _deltaUpdateCount);

                return;
            }

            Interlocked.Increment(ref _fullSnapshotUpdateCount);
            Volatile.Write(ref _lastFullSnapshotReason, fullSnapshotReason ?? string.Empty);
        }

        #endregion

        #region Internal

        /// <summary>
        /// Creates a monitor builder using the active logging and rediscovery settings.
        /// </summary>
        /// <param name="hardwareOptions">The hardware options used by the operation.</param>
        /// <param name="includeHiddenSensors">Whether hidden sensors should be included.</param>
        /// <returns>A configured monitor builder.</returns>
        internal HardwareMonitorBuilder CreateMonitorBuilder(
            HardwareMonitorHardwareOptions hardwareOptions,
            bool includeHiddenSensors)
        {
            return BlackSharpHardwareMonitorBuilderFactory.Create(
                hardwareOptions,
                includeHiddenSensors,
                _logDirectory,
                RediscoveryInterval);
        }

        /// <summary>
        /// Validates rediscovery interval.
        /// </summary>
        /// <param name="interval">The interval used by the operation.</param>
        /// <exception cref="ArgumentOutOfRangeException">
        /// Thrown when <paramref name="interval"/> is outside the supported range.
        /// </exception>
        internal static void ValidateRediscoveryInterval(TimeSpan interval)
        {
            if (interval < TimeSpan.Zero
             || interval > HardwareMonitorEngine.MaximumRediscoveryInterval
             || (interval > TimeSpan.Zero
              && interval < HardwareMonitorEngine.MinimumRediscoveryInterval))
            {
                throw new ArgumentOutOfRangeException(nameof(interval));
            }
        }

        /// <summary>
        /// Finds a fan control by its provider-supplied ID.
        /// </summary>
        /// <param name="hardware">The hardware that owns the controls.</param>
        /// <param name="controlID">The control identifier.</param>
        /// <returns>The matching fan control, or <see langword="null"/> if the ID is blank or absent.</returns>
        internal static IFanControl FindFanControl(IHardware hardware, string controlID)
        {
            if (string.IsNullOrWhiteSpace(controlID))
            {
                return null;
            }

            // Compare each fan control's provider ID with the requested ID.
            foreach (var control in hardware.Controls.OfType<IFanControl>())
            {
                if (StringComparer.OrdinalIgnoreCase.Equals(control.ID, controlID))
                {
                    return control;
                }
            }

            return null;
        }

        /// <summary>
        /// Finds a hardware item by its provider-supplied ID.
        /// </summary>
        /// <param name="hardwareItems">The root hardware items to search.</param>
        /// <param name="hardwareID">The hardware identifier.</param>
        /// <returns>The matching hardware item, or <see langword="null"/> if the ID is blank or absent.</returns>
        internal static IHardware FindHardware(IEnumerable<IHardware> hardwareItems, string hardwareID)
        {
            if (string.IsNullOrWhiteSpace(hardwareID))
            {
                return null;
            }

            // Compare each hardware item's provider ID with the requested ID, then recursively search sub-hardware.
            foreach (var hardware in hardwareItems)
            {
                if (StringComparer.OrdinalIgnoreCase.Equals(hardware.ID, hardwareID))
                {
                    return hardware;
                }

                var child = FindHardware(hardware.SubHardware, hardwareID);

                if (child != null)
                {
                    return child;
                }
            }

            return null;
        }

        #endregion

        #region Private

        /// <summary>
        /// Applies fan control to a live hardware node and refreshes the service snapshot on success.
        /// </summary>
        /// <param name="hardwareID">The hardware identifier.</param>
        /// <param name="controlID">The control identifier.</param>
        /// <param name="manualDutyPercent">The manual duty, or <see langword="null"/> for automatic mode.</param>
        /// <param name="cancellationToken">A token that signals when the operation should be canceled.</param>
        /// <returns>The result returned by fan control command async.</returns>
        private async Task<HardwareMonitorCommandResult> ExecuteFanControlCommandAsync(
            string hardwareID,
            string controlID,
            int? manualDutyPercent,
            CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(hardwareID))
            {
                return HardwareMonitorCommandResult.Failed("HardwareID is required.");
            }

            if (string.IsNullOrWhiteSpace(controlID))
            {
                return HardwareMonitorCommandResult.Failed("ControlID is required.");
            }

            ThrowIfDisposed();

            // Resolve both hardware and control from the current snapshot while holding the monitor-wide operation lock.
            await _monitorSemaphore.WaitAsync(cancellationToken).ConfigureAwait(false);

            try
            {
                ThrowIfDisposed();

                if (_monitor == null)
                {
                    return HardwareMonitorCommandResult.Failed("Hardware monitor is not open.");
                }

                var hardware = FindHardware(_monitor.Hardware, hardwareID);

                if (hardware == null)
                {
                    return HardwareMonitorCommandResult.Failed("Hardware was not found.");
                }

                var control = FindFanControl(hardware, controlID);

                if (control == null)
                {
                    return HardwareMonitorCommandResult.Failed("Fan control was not found.");
                }

                var success = manualDutyPercent.HasValue
                    ? await _monitor.TrySetManualFanDutyPercentAsync(hardware, control, manualDutyPercent.Value, cancellationToken).ConfigureAwait(false)
                    : await _monitor.TrySetAutomaticFanControlAsync(hardware, control, cancellationToken).ConfigureAwait(false);

                if (!success)
                {
                    return HardwareMonitorCommandResult.Failed(manualDutyPercent.HasValue
                        ? "Manual control write failed."
                        : "Automatic control write failed.");
                }

                UpdateCurrentSnapshot();

                return HardwareMonitorCommandResult.Successful();
            }
            finally
            {
                _monitorSemaphore.Release();
            }
        }

        /// <summary>
        /// Updates protocol timing diagnostics.
        /// </summary>
        private void UpdateProtocolTimingDiagnostics()
        {
            _timingDiagnostics.LastProtocolSerializationDurationMilliseconds   = HardwareMonitorProtocolStream.LastSerializationDurationMilliseconds;
            _timingDiagnostics.LastProtocolDeserializationDurationMilliseconds = HardwareMonitorProtocolStream.LastDeserializationDurationMilliseconds;
            _timingDiagnostics.LastProtocolWriteMessageSizeBytes               = HardwareMonitorProtocolStream.LastWriteMessageSizeBytes;
            _timingDiagnostics.LastProtocolReadMessageSizeBytes                = HardwareMonitorProtocolStream.LastReadMessageSizeBytes;
            _timingDiagnostics.DeltaUpdateCount                                = Interlocked.Read(ref _deltaUpdateCount);
            _timingDiagnostics.FullSnapshotUpdateCount                         = Interlocked.Read(ref _fullSnapshotUpdateCount);
            _timingDiagnostics.LastFullSnapshotReason                          = Volatile.Read(ref _lastFullSnapshotReason);

#if NET5_0_OR_GREATER
            var memoryInfo = GC.GetGCMemoryInfo();

            _timingDiagnostics.ManagedHeapSizeBytes   = memoryInfo.HeapSizeBytes;
            _timingDiagnostics.ManagedFragmentedBytes = memoryInfo.FragmentedBytes;
            _timingDiagnostics.TotalAllocatedBytes    = GC.GetTotalAllocatedBytes(false);
#else
            _timingDiagnostics.ManagedHeapSizeBytes   = GC.GetTotalMemory(false);
            _timingDiagnostics.ManagedFragmentedBytes = 0;
            _timingDiagnostics.TotalAllocatedBytes    = 0;
#endif

            _timingDiagnostics.Generation0CollectionCount = GC.CollectionCount(0);
            _timingDiagnostics.Generation1CollectionCount = GC.CollectionCount(1);
            _timingDiagnostics.Generation2CollectionCount = GC.CollectionCount(2);
        }

        /// <summary>
        /// Processes throw if disposed for the black sharp hardware monitor backend component.
        /// </summary>
        /// <exception cref="ObjectDisposedException">
        /// Thrown when the operation is attempted after the object has been disposed.
        /// </exception>
        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(BlackSharpHardwareMonitorBackend));
            }
        }

        /// <summary>
        /// Ensures the embedded Linux DKMS driver once and keeps other providers available.
        /// </summary>
        /// <param name="cancellationToken">A token that signals when the operation should be canceled.</param>
        private async Task EnsureLinuxDkmsDriverAsync(CancellationToken cancellationToken)
        {
            if (_linuxDkmsInstallationAttempted || !PlatformOperatingSystem.IsLinux())
            {
                return;
            }

            _linuxDkmsInstallationAttempted = true;

            try
            {
                var result = await _host.EnsureLinuxDriverInstalledAsync(cancellationToken)
                    .ConfigureAwait(false);

                _linuxDkmsInstallationError = result.IsSuccess
                    ? string.Empty
                    : result.Error;

                _backendLogger?.Log(
                    result.IsSuccess ? LogLevel.Info : LogLevel.Error,
                    nameof(LinuxDkmsDriverInstaller),
                    result.IsSuccess ? "Linux DKMS driver is available." : "Linux DKMS driver installation did not succeed: " + result.Error);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception exception)
            {
                _linuxDkmsInstallationError = "Linux DKMS driver installation failed: " + exception.Message;

                _backendLogger?.Log(LogLevel.Error, nameof(LinuxDkmsDriverInstaller),
                    "Linux DKMS driver installation failed.", exception);
            }
        }

        /// <summary>
        /// Combines independent driver failures into one snapshot-compatible status value.
        /// </summary>
        private static string CombineDriverErrors(string installationError, string driverError)
        {
            if (string.IsNullOrWhiteSpace(installationError))
            {
                return driverError ?? string.Empty;
            }

            return string.IsNullOrWhiteSpace(driverError)
                 ? installationError
                 : installationError + Environment.NewLine + driverError;
        }

        /// <summary>
        /// Publishes the latest hardware snapshot, reusing branches that were not refreshed during a partial update.
        /// </summary>
        /// <param name="forceFullMapping">Whether to map all branches regardless of their refresh revisions.</param>
        /// <param name="preserveReadings">Whether to retain existing readings and the snapshot timestamp.</param>
        /// <returns>The current snapshot.</returns>
        private HardwareMonitorSnapshot UpdateCurrentSnapshot(bool forceFullMapping = true, bool preserveReadings = false)
        {
            var stopwatch    = Stopwatch.StartNew();
            var timestampUtc = preserveReadings ? _currentSnapshot.TimestampUtc : DateTime.UtcNow;

            if (_monitor == null)
            {
                _smbusInventoryMonitor = null;
                _smbusCandidates       = Array.Empty<SMBusCandidateModel>();
            }
            else if (!preserveReadings && !ReferenceEquals(_smbusInventoryMonitor, _monitor))
            {
                try
                {
                    _smbusCandidates = _monitor.GetSMBusCandidateResults()
                        .Select(candidate => new SMBusCandidateModel
                        {
                            VendorID    = candidate.Descriptor.VendorID,
                            DeviceID    = candidate.Descriptor.DeviceID,
                            PCIAddress  = candidate.PCIAddress,
                            IsVerified  = candidate.Descriptor.Type != SMBusType.Unknown,
                        })
                        .ToArray();

                    _smbusInventoryMonitor = _monitor;
                }
                catch (Exception ex)
                {
                    // Inventory is diagnostic metadata; a failed scan must not prevent sensor updates.
                    _smbusCandidates = Array.Empty<SMBusCandidateModel>();

                    _backendLogger?.Log(LogLevel.Warn, nameof(BlackSharpHardwareMonitorBackend),
                        "SMBus inventory scan failed; sensor updates will continue.", ex);
                }
            }

            var hardware = _modelMapper.MapVersionedHardwareCollection(
                    _monitor?.GetHardwareRefreshSnapshot(),
                    timestampUtc,
                    _currentSnapshot.Hardware,
                    (_activeHardwareOptions ?? HardwareOptions)?.MissingSensorValueStaleThreshold
                        ?? HardwareMonitorHardwareOptions.DefaultMissingSensorValueStaleThreshold,
                    forceFullMapping,
                    preserveReadings);

            _currentSnapshot = new HardwareMonitorSnapshot
            {
                SnapshotRevision                 = ++_snapshotRevision,
                SensorUpdateDurationMilliseconds = preserveReadings
                    ? _currentSnapshot.SensorUpdateDurationMilliseconds
                    : _timingDiagnostics.LastMonitorRefreshDurationMilliseconds,
                Hardware                         = hardware,
                SMBusCandidates                  = _smbusCandidates,
                ProviderDiagnostics              = CreateProviderDiagnostics(),
                DriverError                      = CombineDriverErrors(_linuxDkmsInstallationError, _monitor?.DriverError),
                DriverAssemblyVersion            = s_driverAssemblyVersion,
                DriverHash                       = s_driverHash,
                TimestampUtc                     = timestampUtc,
            };

            stopwatch.Stop();

            _timingDiagnostics.LastSnapshotMappingDurationMilliseconds = TimeSpanExtensions.ToDurationMilliseconds(stopwatch.Elapsed);

            var logger = HardwareAssemblyLogging.GetLogger(typeof(HardwareMonitorEngine).Assembly.GetName().Name);

            if (logger.LogLevel == LogLevel.Trace)
            {
                logger.Log(LogLevel.Trace, nameof(BlackSharpHardwareMonitorBackend),
                    $"Snapshot mapped: revision={_currentSnapshot.SnapshotRevision}, hardware={_currentSnapshot.Hardware.Count}, SMBusCandidates={_smbusCandidates.Count}.");
            }

            return _currentSnapshot;
        }

        /// <summary>
        /// Combines registered provider results with hardware categories disabled in service options.
        /// </summary>
        /// <returns>The current provider and disabled-category results.</returns>
        private IReadOnlyList<ProviderDiscoveryStatusModel> CreateProviderDiagnostics()
        {
            var diagnostics = _monitor?.GetProviderDiagnostics()
                .Select(diagnostic => new ProviderDiscoveryStatusModel
                {
                    Name                    = diagnostic.Name,
                    WasSkipped              = diagnostic.WasSkipped,
                    InitializationSucceeded = diagnostic.InitializationSucceeded,
                    DiscoverySucceeded      = diagnostic.DiscoverySucceeded,
                    HardwareCount           = diagnostic.HardwareCount,
                    Error                   = diagnostic.Error,
                    LastAttemptUtc          = diagnostic.LastAttemptUtc,
                }).ToList() ?? new List<ProviderDiscoveryStatusModel>();

            var options = _activeHardwareOptions ?? HardwareOptions;

            if (options == null)
            {
                return diagnostics;
            }

            AddDisabledProvider(diagnostics, options.IncludeACPI                , HardwareMonitorProviderNames.ACPI                );
            AddDisabledProvider(diagnostics, options.IncludeAuxiliaryControllers, HardwareMonitorProviderNames.AuxiliaryControllers);
            AddDisabledProvider(diagnostics, options.IncludeBattery             , HardwareMonitorProviderNames.Battery             );
            AddDisabledProvider(diagnostics, options.IncludeChipset             , HardwareMonitorProviderNames.Chipset             );
            AddDisabledProvider(diagnostics, options.IncludeCooler              , HardwareMonitorProviderNames.Cooler              );
            AddDisabledProvider(diagnostics, options.IncludeCPU                 , HardwareMonitorProviderNames.CPU                 );
            AddDisabledProvider(diagnostics, options.IncludeDisplay             , HardwareMonitorProviderNames.Display             );
            AddDisabledProvider(diagnostics, options.IncludeEmbeddedController  , HardwareMonitorProviderNames.EmbeddedController  );
            AddDisabledProvider(diagnostics, options.IncludeGPU                 , HardwareMonitorProviderNames.GPU                 );
            AddDisabledProvider(diagnostics, options.IncludeMemory              , HardwareMonitorProviderNames.Memory              );
            AddDisabledProvider(diagnostics, options.IncludeNetwork             , HardwareMonitorProviderNames.Network             );
            AddDisabledProvider(diagnostics, options.IncludeOther               , HardwareMonitorProviderNames.Other               );
            AddDisabledProvider(diagnostics, options.IncludePowerMonitor        , HardwareMonitorProviderNames.PowerMonitor        );
            AddDisabledProvider(diagnostics, options.IncludePSU                 , HardwareMonitorProviderNames.PSU                 );
            AddDisabledProvider(diagnostics, options.IncludeSMBIOS              , HardwareMonitorProviderNames.SMBIOS              );
            AddDisabledProvider(diagnostics, options.IncludeStorage             , HardwareMonitorProviderNames.Storage             );
            AddDisabledProvider(diagnostics, options.IncludeSuperIO             , HardwareMonitorProviderNames.SuperIO             );
            AddDisabledProvider(diagnostics, options.IncludeUPS                 , HardwareMonitorProviderNames.UPS                 );

            return diagnostics;
        }

        /// <summary>
        /// Adds a neutral result for a disabled hardware category.
        /// </summary>
        /// <param name="diagnostics">The result collection.</param>
        /// <param name="enabled">Whether the category is enabled.</param>
        /// <param name="name">The category identifier.</param>
        private static void AddDisabledProvider(
            List<ProviderDiscoveryStatusModel> diagnostics,
            bool enabled,
            string name)
        {
            if (!enabled)
            {
                diagnostics.Add(new ProviderDiscoveryStatusModel
                {
                    Name       = name,
                    IsDisabled = true,
                });
            }
        }

        #endregion
    }
}

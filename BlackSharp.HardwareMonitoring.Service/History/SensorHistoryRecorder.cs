// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Logging;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Export;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;
using BlackSharp.HardwareMonitoring.DataAccess.Interfaces;
using BlackSharp.HardwareMonitoring.DataAccess.Models;
using BlackSharp.HardwareMonitoring.Service.Hosting;
using System.Diagnostics;
using System.Threading.Channels;

namespace BlackSharp.HardwareMonitoring.Service.History
{
    /// <summary>
    /// Samples service snapshots and queues observation batches for background storage.
    /// </summary>
    public sealed class SensorHistoryRecorder : IDisposable
    {
        #region Constructor

        /// <summary>
        /// Copies recording settings, creates the observation queue and starts the writer task.
        /// </summary>
        /// <param name="options">The initial recording options.</param>
        /// <param name="serviceUpdateInterval">The service's normal hardware update interval.</param>
        /// <param name="repositoryFactory">The selected storage provider.</param>
        /// <param name="configurationDirectory">The service configuration directory.</param>
        /// <param name="logger">The service diagnostic logger.</param>
        public SensorHistoryRecorder(
            SensorHistoryRecordingOptions options,
            TimeSpan serviceUpdateInterval,
            ISensorHistoryRepositoryFactory repositoryFactory,
            string configurationDirectory,
            ILogger logger)
        {
            _options                = CopyOptions(options);
            _serviceUpdateInterval  = serviceUpdateInterval;
            _repositoryFactory      = repositoryFactory      ?? throw new ArgumentNullException(nameof(repositoryFactory));
            _configurationDirectory = configurationDirectory ?? throw new ArgumentNullException(nameof(configurationDirectory));
            _logger                 = logger;

            _queue = Channel.CreateBounded<RecordedSensorSample[]>(new BoundedChannelOptions(128)
            {
                SingleReader = true,
                SingleWriter = true,
                FullMode     = BoundedChannelFullMode.Wait,
            });

            _writerTask = Task.Run(WriteLoopAsync);
        }

        #endregion

        #region Fields

        /// <summary>
        /// Provides a stable UTC timestamp for metadata.
        /// </summary>
        private static readonly DateTime s_metadataTimestampUtc = new(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        /// <summary>
        /// Coordinates option updates and monotonic sampling decisions.
        /// </summary>
        private readonly object _synchronizationRoot = new();

        /// <summary>
        /// Serializes repository initialization.
        /// </summary>
        private readonly SemaphoreSlim _repositoryInitialization = new(1, 1);

        /// <summary>
        /// Contains pending batches of sensor observations.
        /// </summary>
        private readonly Channel<RecordedSensorSample[]> _queue;

        /// <summary>
        /// Creates sensor-history repositories.
        /// </summary>
        private readonly ISensorHistoryRepositoryFactory _repositoryFactory;

        /// <summary>
        /// Contains the service configuration directory path.
        /// </summary>
        private readonly string _configurationDirectory;

        /// <summary>
        /// Records storage-error diagnostics.
        /// </summary>
        private readonly ILogger _logger;

        /// <summary>
        /// Measures sampling intervals independently of wall-clock changes.
        /// </summary>
        private readonly Stopwatch _samplingClock = Stopwatch.StartNew();

        /// <summary>
        /// Represents the background queue-processing task.
        /// </summary>
        private readonly Task _writerTask;

        /// <summary>
        /// Contains the current recording and retention settings.
        /// </summary>
        private SensorHistoryRecordingOptions _options;

        /// <summary>
        /// Contains the current service update interval.
        /// </summary>
        private TimeSpan _serviceUpdateInterval;

        /// <summary>
        /// Contains the elapsed-time threshold for the next sample.
        /// </summary>
        private TimeSpan _nextSampleElapsed;

        /// <summary>
        /// Contains the UTC timestamp of the latest successful retention cleanup.
        /// </summary>
        private DateTime _lastCleanupUtc;

        /// <summary>
        /// Contains the UTC timestamp of the latest storage-error log entry.
        /// </summary>
        private DateTime _lastErrorLogUtc;

        /// <summary>
        /// Contains the initialized sensor-history repository.
        /// </summary>
        private ISensorHistoryRepository _repository;

        /// <summary>
        /// Contains the latest source-system description and hardware metadata snapshot.
        /// </summary>
        private SensorHistoryDatabaseMetadata _latestMetadata;

        #endregion

        #region Public

        /// <summary>
        /// Replaces the recording settings and resets the sampling schedule.
        /// </summary>
        /// <param name="options">The new recording settings.</param>
        public void UpdateOptions(SensorHistoryRecordingOptions options)
        {
            lock (_synchronizationRoot)
            {
                _options           = CopyOptions(options);
                _nextSampleElapsed = TimeSpan.Zero;
            }
        }

        /// <summary>
        /// Updates the service interval and resets sampling when recording follows that interval.
        /// </summary>
        /// <param name="interval">The current normal service update interval.</param>
        public void UpdateServiceUpdateInterval(TimeSpan interval)
        {
            lock (_synchronizationRoot)
            {
                _serviceUpdateInterval = interval;

                if (_options.FollowServiceUpdateInterval)
                {
                    _nextSampleElapsed = TimeSpan.Zero;
                }
            }
        }

        /// <summary>
        /// Queues snapshot sensor values when recording is enabled and the sampling interval has elapsed.
        /// </summary>
        /// <param name="snapshot">The current complete hardware snapshot.</param>
        public void Record(HardwareMonitorSnapshot snapshot) => Record(snapshot, null, null);

        /// <summary>
        /// Reads a historical series from the active provider with the requested sample limit.
        /// </summary>
        /// <param name="hardwareID">The owning hardware identifier.</param>
        /// <param name="sensorID">The sensor identifier.</param>
        /// <param name="startUtc">The inclusive interval beginning.</param>
        /// <param name="endUtc">The inclusive interval end.</param>
        /// <param name="maximumSamples">The requested response bound.</param>
        /// <param name="cancellationToken">Cancels the query.</param>
        /// <returns>The stored observations.</returns>
        public async Task<IReadOnlyList<RecordedSensorSample>> ReadAsync(
            string hardwareID,
            string sensorID,
            DateTime startUtc,
            DateTime endUtc,
            int maximumSamples,
            CancellationToken cancellationToken)
        {
            if (maximumSamples < HardwareMonitorProtocolDefaults.MinimumRecordedHistorySamples
             || maximumSamples > HardwareMonitorProtocolDefaults.MaximumRecordedHistorySamples)
            {
                throw new ArgumentOutOfRangeException(nameof(maximumSamples));
            }

            SensorHistoryRecordingOptions options;

            lock (_synchronizationRoot)
            {
                options = CopyOptions(_options);
            }

            if (!options.Enabled
             && _repository == null
             && !_repositoryFactory.HasExistingStore(options, _configurationDirectory))
            {
                return Array.Empty<RecordedSensorSample>();
            }

            var repository = await GetRepositoryAsync(cancellationToken).ConfigureAwait(false);

            return await repository.ReadAsync(
                hardwareID,
                sensorID,
                startUtc,
                endUtc,
                maximumSamples,
                cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Completes the recording queue and waits for the background writer to finish.
        /// </summary>
        /// <returns>A task that completes when the background writer finishes.</returns>
        public async Task StopAsync()
        {
            _queue.Writer.TryComplete();
            await _writerTask.ConfigureAwait(false);
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            _queue.Writer.TryComplete();

            _repository?.Dispose();
            _repositoryInitialization.Dispose();
        }

        #endregion

        #region Internal

        /// <summary>
        /// Applies the sampling schedule and queues eligible sensor observations.
        /// </summary>
        /// <param name="snapshot">The current hardware snapshot.</param>
        /// <param name="samplingElapsed">The supplied elapsed time, or null to read the clock.</param>
        /// <param name="observedUtc">The supplied observation time, or null to read the current UTC time.</param>
        internal void Record(HardwareMonitorSnapshot snapshot, TimeSpan? samplingElapsed, DateTime? observedUtc)
        {
            if (snapshot == null)
            {
                return;
            }

            lock (_synchronizationRoot)
            {
                var elapsed = samplingElapsed ?? _samplingClock.Elapsed;

                if (!_options.Enabled || elapsed < _nextSampleElapsed)
                {
                    return;
                }

                _nextSampleElapsed = elapsed + (_options.FollowServiceUpdateInterval
                    ? _serviceUpdateInterval
                    : _options.SamplingInterval);
            }

            var timestampUtc = observedUtc ?? DateTime.UtcNow;
            var samples      = new List<RecordedSensorSample>();

            // Collect samples from each hardware branch at the observation time.
            foreach (var hardware in snapshot.Hardware ?? Array.Empty<HardwareModel>())
            {
                AddHardware(samples, hardware, timestampUtc);
            }

            lock (_synchronizationRoot)
            {
                _latestMetadata = new SensorHistoryDatabaseMetadata
                {
                    SourceDisplayName     = Environment.MachineName,
                    SourceOperatingSystem = OperatingSystemDescriptionProvider.GetDescription(),
                    Snapshot              = CreateMetadataSnapshot(snapshot),
                };
            }

            if (samples.Count != 0 && !_queue.Writer.TryWrite(samples.ToArray()))
            {
                LogFailure("The sensor-history write queue is full; one sampled snapshot was skipped.", null);
            }
        }

        #endregion

        #region Private

        /// <summary>
        /// Creates a snapshot of hardware definitions and driver identifiers.
        /// </summary>
        /// <param name="snapshot">The current service snapshot.</param>
        /// <returns>A snapshot containing hardware definitions, driver identifiers, and an epoch timestamp.</returns>
        private static HardwareMonitorSnapshot CreateMetadataSnapshot(HardwareMonitorSnapshot snapshot)
        {
            return new HardwareMonitorSnapshot
            {
                Hardware              = (snapshot.Hardware ?? Array.Empty<HardwareModel>())
                    .Where(hardware => hardware != null)
                    .Select(CreateMetadataHardware)
                    .ToArray(),
                DriverAssemblyVersion = snapshot.DriverAssemblyVersion,
                DriverHash            = snapshot.DriverHash,
                ProviderDiagnostics   = snapshot.ProviderDiagnostics,
                TimestampUtc          = s_metadataTimestampUtc,
            };
        }

        /// <summary>
        /// Creates a hardware subtree containing identity, information, and sensor definitions.
        /// </summary>
        /// <param name="hardware">The current hardware node.</param>
        /// <returns>The copied hardware subtree.</returns>
        private static HardwareModel CreateMetadataHardware(HardwareModel hardware)
        {
            return new HardwareModel
            {
                HardwareID   = hardware.HardwareID,
                Name         = hardware.Name,
                HardwareKind = hardware.HardwareKind,
                Manufacturer = hardware.Manufacturer,
                Model        = hardware.Model,
                SerialNumber = hardware.SerialNumber,
                Information  = hardware.Information ?? Array.Empty<InformationModel>(),
                Sensors      = (hardware.Sensors ?? Array.Empty<SensorModel>())
                    .Where(sensor => sensor != null)
                    .Select(sensor => new SensorModel
                    {
                        SensorID                = sensor.SensorID,
                        Name                    = sensor.Name,
                        SensorKind              = sensor.SensorKind,
                        Unit                    = sensor.Unit,
                        StaleAfterMissingValues = sensor.StaleAfterMissingValues,
                        TimestampUtc            = s_metadataTimestampUtc,
                    }).ToArray(),
                SubHardware = (hardware.SubHardware ?? Array.Empty<HardwareModel>())
                    .Where(child => child != null)
                    .Select(CreateMetadataHardware)
                    .ToArray(),
            };
        }

        /// <summary>
        /// Creates a copy of the supplied recording options.
        /// </summary>
        /// <param name="options">The source options.</param>
        /// <returns>An independent set of recording options.</returns>
        private static SensorHistoryRecordingOptions CopyOptions(SensorHistoryRecordingOptions options)
        {
            options ??= new SensorHistoryRecordingOptions();

            return new SensorHistoryRecordingOptions
            {
                Enabled                     = options.Enabled,
                ProviderID                  = options.ProviderID,
                FollowServiceUpdateInterval = options.FollowServiceUpdateInterval,
                SamplingInterval            = options.SamplingInterval,
                Retention                   = options.Retention,
                SQLiteDatabasePath          = options.SQLiteDatabasePath,
            };
        }

        /// <summary>
        /// Appends the current values of a hardware node and its children.
        /// </summary>
        /// <param name="samples">The destination batch.</param>
        /// <param name="hardware">The hardware node.</param>
        /// <param name="timestampUtc">The service observation time.</param>
        private static void AddHardware(List<RecordedSensorSample> samples, HardwareModel hardware, DateTime timestampUtc)
        {
            if (hardware == null)
            {
                return;
            }

            foreach (var sensor in hardware.Sensors ?? Array.Empty<SensorModel>())
            {
                if (sensor == null || string.IsNullOrWhiteSpace(hardware.HardwareID) || string.IsNullOrWhiteSpace(sensor.SensorID))
                {
                    continue;
                }

                var value = sensor.Value;

                samples.Add(new RecordedSensorSample(
                    hardware.HardwareID,
                    sensor.SensorID,
                    timestampUtc,
                    value.HasValue && !double.IsNaN(value.Value) && !double.IsInfinity(value.Value)
                        ? value.Value
                        : null));
            }

            foreach (var child in hardware.SubHardware ?? Array.Empty<HardwareModel>())
            {
                AddHardware(samples, child, timestampUtc);
            }
        }

        /// <summary>
        /// Returns the cached repository, creating and initializing it when needed.
        /// </summary>
        /// <param name="cancellationToken">Cancels initialization.</param>
        /// <returns>The initialized repository.</returns>
        private async Task<ISensorHistoryRepository> GetRepositoryAsync(CancellationToken cancellationToken)
        {
            await _repositoryInitialization.WaitAsync(cancellationToken).ConfigureAwait(false);

            try
            {
                if (_repository == null)
                {
                    var candidate = _repositoryFactory.Create(_options, _configurationDirectory);

                    try
                    {
                        await candidate.InitializeAsync(cancellationToken).ConfigureAwait(false);
                        _repository = candidate;
                    }
                    catch
                    {
                        candidate.Dispose();
                        throw;
                    }
                }

                return _repository;
            }
            finally
            {
                _repositoryInitialization.Release();
            }
        }

        /// <summary>
        /// Writes queued samples and removes expired observations at regular intervals.
        /// </summary>
        /// <returns>A task that completes when the background writer stops.</returns>
        private async Task WriteLoopAsync()
        {
            while (await _queue.Reader.WaitToReadAsync().ConfigureAwait(false))
            {
                while (_queue.Reader.TryRead(out var samples))
                {
                    try
                    {
                        var repository = await GetRepositoryAsync(CancellationToken.None).ConfigureAwait(false);

                        SensorHistoryDatabaseMetadata metadata;

                        lock (_synchronizationRoot)
                        {
                            metadata = _latestMetadata;
                        }

                        await repository.SaveMetadataAsync(metadata, CancellationToken.None).ConfigureAwait(false);
                        await repository.AppendAsync(samples, CancellationToken.None).ConfigureAwait(false);

                        var nowUtc = DateTime.UtcNow;

                        if (nowUtc - _lastCleanupUtc >= TimeSpan.FromHours(1))
                        {
                            TimeSpan retention;

                            lock (_synchronizationRoot)
                            {
                                retention = _options.Retention;
                            }

                            await repository.DeleteBeforeAsync(nowUtc - retention, CancellationToken.None).ConfigureAwait(false);

                            _lastCleanupUtc = nowUtc;
                        }
                    }
                    catch (Exception exception)
                    {
                        LogFailure("Persistent sensor-history storage failed.", exception);
                    }
                }
            }
        }

        /// <summary>
        /// Reports storage failures at most once per minute.
        /// </summary>
        /// <param name="message">The diagnostic message.</param>
        /// <param name="exception">The storage error, if available.</param>
        private void LogFailure(string message, Exception exception)
        {
            var nowUtc = DateTime.UtcNow;

            lock (_synchronizationRoot)
            {
                if (nowUtc - _lastErrorLogUtc < TimeSpan.FromMinutes(1))
                {
                    return;
                }

                _lastErrorLogUtc = nowUtc;
            }

            _logger?.Log(LogLevel.Error, nameof(SensorHistoryRecorder), message, exception);
        }

        #endregion
    }
}

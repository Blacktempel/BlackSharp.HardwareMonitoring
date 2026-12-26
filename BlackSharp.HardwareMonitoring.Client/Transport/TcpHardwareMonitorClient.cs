// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Extensions;
using BlackSharp.HardwareMonitoring.Client.Compatibility;
using BlackSharp.HardwareMonitoring.Client.History;
using BlackSharp.HardwareMonitoring.Client.Services;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Export;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Protocol.Messages;
using BlackSharp.HardwareMonitoring.Contracts.Reporting;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net.Security;
using System.Net.Sockets;

namespace BlackSharp.HardwareMonitoring.Client.Transport
{
    /// <summary>
    /// Connects to a monitoring service and receives hardware snapshots over TCP.
    /// </summary>
    public sealed class TcpHardwareMonitorClient :
        IConfigurableHardwareMonitorClient,
        IHardwareMonitorAdministrationClient,
        IHardwareMonitorCapabilitiesClient,
        IHardwareMonitorLatencyClient,
        IHardwareMonitorProcessDiagnosticsClient,
        IHardwareMonitorServiceInformationClient,
        IRecordedSensorHistoryClient,
        IHardwareMonitorSensorWarningClient
    {
        #region Constructor

        /// <summary>
        /// Initializes a new instance of the <see cref="TcpHardwareMonitorClient"/> class.
        /// </summary>
        /// <param name="connectionOptions">The service address, security settings, and authentication token.</param>
        /// <param name="localServiceManager">The manager for the local monitoring service.</param>
        /// <param name="subscriptionOptions">The initial hardware update subscription.</param>
        /// <exception cref="ArgumentNullException">
        /// Thrown when <paramref name="connectionOptions"/> is <see langword="null"/>.
        /// </exception>
        public TcpHardwareMonitorClient(
            HardwareMonitorConnectionOptions connectionOptions,
            IHardwareMonitorLocalServiceManager localServiceManager,
            HardwareMonitorSubscriptionOptions subscriptionOptions)
            : this(connectionOptions, localServiceManager, subscriptionOptions, s_snapshotClock)
        {
        }

        /// <summary>
        /// Initializes a client with a clock for measuring snapshot age.
        /// </summary>
        /// <param name="connectionOptions">The service endpoint and authentication options.</param>
        /// <param name="localServiceManager">The optional local service manager.</param>
        /// <param name="subscriptionOptions">The initial snapshot delivery options.</param>
        /// <param name="snapshotClock">The clock for measuring snapshot age.</param>
        /// <exception cref="ArgumentNullException">
        /// Thrown when <paramref name="connectionOptions"/> or <paramref name="snapshotClock"/> is <see langword="null"/>.
        /// </exception>
        internal TcpHardwareMonitorClient(
            HardwareMonitorConnectionOptions connectionOptions,
            IHardwareMonitorLocalServiceManager localServiceManager,
            HardwareMonitorSubscriptionOptions subscriptionOptions,
            SnapshotClock snapshotClock)
        {
            _connectionOptions   = connectionOptions?.Clone() ?? throw new ArgumentNullException(nameof(connectionOptions));
            _localServiceManager = localServiceManager;
            _subscriptionOptions = subscriptionOptions ?? new HardwareMonitorSubscriptionOptions();
            _snapshotClock       = snapshotClock ?? throw new ArgumentNullException(nameof(snapshotClock));

            HardwareOptions      = HardwareMonitorHardwareOptions.CloneOrDefault(_subscriptionOptions.HardwareOptions);
            IncludeHiddenSensors = _subscriptionOptions.IncludeHiddenSensors;
            UpdateInterval       = _subscriptionOptions.UpdateInterval;
            RediscoveryInterval  = _subscriptionOptions.RediscoveryInterval;
        }

        #endregion

        #region Fields

        /// <summary>
        /// Defines the maximum duration allowed for protocol request timeout.
        /// </summary>
        private static readonly TimeSpan s_protocolRequestTimeout = TimeSpan.FromMinutes(2);

        /// <summary>
        /// Supplies timestamps for snapshots received by the client.
        /// </summary>
        private static readonly SnapshotClock s_snapshotClock = new();

        /// <summary>
        /// Allows three delivery or polling intervals between hardware snapshots.
        /// </summary>
        private const int SnapshotTimeoutIntervals = 3;

        /// <summary>
        /// Starts the local service when the selected connection is locally managed.
        /// </summary>
        private readonly IHardwareMonitorLocalServiceManager     _localServiceManager;

        /// <summary>
        /// Serializes connection establishment across concurrent requests.
        /// </summary>
        private readonly SemaphoreSlim                           _connectionSemaphore = new(1, 1);

        /// <summary>
        /// Serializes protocol writes to the active stream.
        /// </summary>
        private readonly SemaphoreSlim                           _writeSemaphore      = new(1, 1);

        /// <summary>
        /// Matches in-flight protocol requests with their responses.
        /// </summary>
        private readonly ConcurrentDictionary<long, TaskCompletionSource<HardwareMonitorProtocolMessage>>
            _pendingRequests = new();

        /// <summary>
        /// Guards the active stream, its subscription, pending requests and snapshot delivery state.
        /// </summary>
        private readonly object                                  _connectionStateLock = new();

        /// <summary>
        /// Supplies the clock readings used to measure snapshot age.
        /// </summary>
        private readonly SnapshotClock                           _snapshotClock;

        /// <summary>
        /// Captures connection and request timing measurements.
        /// </summary>
        private readonly HardwareMonitorClientTimingDiagnostics  _timingDiagnostics = new();

        /// <summary>
        /// Tracks the delivery interval acknowledged by the active subscription.
        /// </summary>
        private TimeSpan                                           _appliedDeliveryInterval;

        /// <summary>
        /// Tracks the update mode acknowledged by the active subscription.
        /// </summary>
        private HardwareMonitorUpdateMode                          _appliedUpdateMode;
        private HardwareMonitorProtocolCapabilities                _capabilities;

        /// <summary>
        /// Cancels the reader loop when the active connection closes.
        /// </summary>
        private CancellationTokenSource                            _connectionCancellationTokenSource;

        /// <summary>
        /// Identifies the established local endpoint whose reconnects use the transport directly.
        /// </summary>
        private HardwareMonitorConnectionOptions                   _connectedLocalEndpoint;

        /// <summary>
        /// Holds the service endpoint, transport security, and credentials.
        /// </summary>
        private HardwareMonitorConnectionOptions                   _connectionOptions;
        private volatile HardwareMonitorSnapshot                   _currentSnapshot = HardwareMonitorSnapshot.Empty;

        /// <summary>
        /// Contains active warning identifiers from the latest service update.
        /// </summary>
        private string[]                                           _activeSensorWarningRuleIDs = Array.Empty<string>();

        /// <summary>
        /// Stores the category-specific service update interval overrides.
        /// </summary>
        private HardwareCategoryUpdateIntervals                    _hardwareCategoryUpdateIntervals = new();

        /// <summary>
        /// Tracks whether client resources have been released.
        /// </summary>
        private volatile bool                                      _disposed;

        /// <summary>
        /// Records the clock reading for the most recently received snapshot.
        /// </summary>
        private TimeSpan                                           _lastSnapshotTimestamp;

        /// <summary>
        /// Completes callers waiting for the active stream's next hardware snapshot.
        /// </summary>
        private TaskCompletionSource<HardwareMonitorSnapshot>      _nextSnapshotUpdateCompletion;

        /// <summary>
        /// Tracks the active protocol reader loop.
        /// </summary>
        private Task                                               _readerTask;

        /// <summary>
        /// Supplies increasing identifiers for protocol requests.
        /// </summary>
        private long                                               _requestID;

        /// <summary>
        /// Holds the service's last advertised hardware update interval in ticks.
        /// </summary>
        private long                                               _serviceUpdateIntervalTicks =
            HardwareMonitorProtocolDefaults.DefaultServiceUpdateInterval.Ticks;

        /// <summary>
        /// Counts published snapshot updates for waiting callers.
        /// </summary>
        private long                                               _snapshotUpdateSequence;

        /// <summary>
        /// Carries authenticated protocol messages for the active connection.
        /// </summary>
        private Stream                                             _stream;

        /// <summary>
        /// Tracks whether update delivery is active on the current connection.
        /// </summary>
        private bool                                               _subscribed;

        /// <summary>
        /// Holds the requested update mode and hardware subscription settings.
        /// </summary>
        private HardwareMonitorSubscriptionOptions                 _subscriptionOptions;

        /// <summary>
        /// Owns the TCP socket of the active service connection.
        /// </summary>
        private TcpClient                                          _tcpClient;

        #endregion

        #region Properties

        /// <inheritdoc/>
        public HardwareMonitorSnapshot CurrentSnapshot => _currentSnapshot;

        /// <inheritdoc/>
        public IReadOnlyList<string> ActiveSensorWarningRuleIDs => Volatile.Read(ref _activeSensorWarningRuleIDs);

        /// <summary>
        /// Gets or sets the optional in-memory history receiving every transport update.
        /// </summary>
        public SensorHistoryStore SensorHistory { get; set; }

        /// <inheritdoc/>
        public HardwareMonitorProtocolCapabilities Capabilities => _capabilities;

        /// <inheritdoc/>
        public HardwareMonitorAccessRole AccessRole => _capabilities?.AccessRole ?? HardwareMonitorAccessRole.None;

        /// <inheritdoc/>
        public HardwareMonitorPermissions Permissions => _capabilities?.Permissions ?? HardwareMonitorPermissions.None;

        /// <inheritdoc/>
        public string ServiceOperatingSystem => _capabilities?.ServiceOperatingSystem ?? string.Empty;

        /// <inheritdoc/>
        public TimeSpan ServiceUpdateInterval => TimeSpan.FromTicks(Interlocked.Read(ref _serviceUpdateIntervalTicks));

        /// <inheritdoc/>
        public HardwareCategoryUpdateIntervals HardwareCategoryUpdateIntervals
        {
            get
            {
                lock (_connectionStateLock)
                {
                    return _hardwareCategoryUpdateIntervals?.Clone() ?? new HardwareCategoryUpdateIntervals();
                }
            }
        }

        /// <inheritdoc/>
        public HardwareMonitorConnectionOptions ConnectionOptions => _connectionOptions.Clone();

        /// <inheritdoc/>
        public HardwareMonitorHardwareOptions HardwareOptions { get; set; }

        /// <inheritdoc/>
        public bool IncludeHiddenSensors { get; set; }

        /// <inheritdoc/>
        public TimeSpan UpdateInterval { get; set; }

        /// <inheritdoc/>
        public TimeSpan? RediscoveryInterval { get; set; }

        #endregion

        #region Public

        /// <inheritdoc/>
        public void ApplyConnectionOptions(HardwareMonitorConnectionOptions connectionOptions)
        {
            ThrowIfDisposed();

            _connectionOptions = connectionOptions?.Clone()
                ?? throw new ArgumentNullException(nameof(connectionOptions));

            Disconnect(new IOException("Connection options changed."));
        }

        /// <inheritdoc/>
        public Task<HardwareMonitorSnapshot> DiscoverHardwareAsync(CancellationToken cancellationToken)
        {
            return ReadSnapshotAsync(true, cancellationToken);
        }

        /// <inheritdoc/>
        public Task<HardwareMonitorSnapshot> RefreshHardwareAsync(CancellationToken cancellationToken)
        {
            return ReadSnapshotAsync(false, cancellationToken);
        }

        /// <inheritdoc/>
        public async Task<long> MeasureRoundTripDurationAsync(CancellationToken cancellationToken)
        {
            var stopwatch = Stopwatch.StartNew();

            await SendRequestAsync<PongProtocolMessage>(
                new PingProtocolMessage(), cancellationToken).ConfigureAwait(false);

            stopwatch.Stop();

            return TimeSpanExtensions.ToDurationMilliseconds(stopwatch.Elapsed);
        }

        /// <inheritdoc/>
        /// <exception cref="IOException">There is no active connection to the service.</exception>
        /// <exception cref="NotSupportedException">The service did not advertise process CPU sampling.</exception>
        /// <exception cref="InvalidDataException">The service returned invalid CPU counters.</exception>
        public async Task<HardwareMonitorProcessCpuSample> GetServiceProcessCpuSampleAsync(
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            Stream stream;

            // Associate the capability check with the same connection used for the request.
            lock (_connectionStateLock)
            {
                stream = _stream ?? throw new IOException("The protocol connection is not active.");

                if (_capabilities?.SupportsServiceProcessCpuSampling != true)
                {
                    throw new NotSupportedException("The monitoring service does not support process CPU sampling.");
                }
            }

            var response = await SendRequestAsync<ServiceProcessCpuSampleProtocolMessage>(
                new GetServiceProcessCpuSampleProtocolMessage(),
                cancellationToken,
                stream,
                preserveConnectionOnResponseFailure: true).ConfigureAwait(false);

            if (response.Sample is not { TotalProcessorTimeTicks: >= 0, ElapsedTimeTicks: >= 0, ProcessorCount: > 0 } sample)
            {
                throw new InvalidDataException("The monitoring service returned an invalid process CPU sample.");
            }

            return sample;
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
            options.Validate();

            var response = await SendRequestAsync<HardwareReportProtocolMessage>(
                new GetHardwareReportProtocolMessage { ReportKind = options.ReportKind, Options = options },
                cancellationToken).ConfigureAwait(false);

            if (!response.SelectionApplied || response.ReportKind != options.ReportKind)
            {
                throw new InvalidDataException("The service did not confirm the requested hardware report options.");
            }

            if (response.Snapshot == null)
            {
                throw new InvalidDataException("The service returned a hardware report without its matching snapshot.");
            }

            return new HardwareMonitorReportResult
            {
                ReportText = HardwareMonitorConfigurationReportBuilder.AppendClientConfiguration(
                    response.ReportText ?? string.Empty,
                    _connectionOptions,
                    CreateSubscriptionOptions(),
                    CreateTimingDiagnostics(),
                    options),
                ReportKind = response.ReportKind,
                Snapshot   = response.Snapshot,
            };
        }

        /// <inheritdoc/>
        public async Task<ACPITableSnapshot> GetACPITablesAsync(CancellationToken cancellationToken)
        {
            var manifest = await SendRequestAsync<ACPITableSnapshotProtocolMessage>(
                new GetACPITableSnapshotProtocolMessage(),
                cancellationToken).ConfigureAwait(false);

            if (manifest.ACPITables?.Tables == null
             || manifest.ACPITables.Issues == null
             || string.IsNullOrWhiteSpace(manifest.ACPISnapshotID))
            {
                throw new InvalidDataException("The service returned an invalid ACPI table manifest.");
            }

            var  descriptors = manifest.ACPITables.Tables;
            long totalBytes = 0L;

            // Validate the ACPI table descriptors and transfer limits.
            foreach (var descriptor in descriptors)
            {
                if (descriptor == null
                 || descriptor.Length < 0
                 || descriptor.Length > HardwareMonitorProtocolDefaults.MaximumACPITableBytes)
                {
                    throw new InvalidDataException("The service returned an invalid ACPI table length.");
                }

                totalBytes += descriptor.Length;
            }

            if (totalBytes > HardwareMonitorProtocolDefaults.MaximumACPISnapshotBytes)
            {
                throw new InvalidDataException("The ACPI table snapshot exceeds the client limit.");
            }

            var tables = new ACPITableSnapshotEntry[descriptors.Length];

            // Request and assemble the chunks of each ACPI table.
            for (int index = 0; index < descriptors.Length; ++index)
            {
                var descriptor = descriptors[index];

                var data = new byte[descriptor.Length];

                int offset = 0;

                while (offset < data.Length)
                {
                    var response = await SendRequestAsync<ACPITableChunkProtocolMessage>(
                        new GetACPITableChunkProtocolMessage
                        {
                            ACPISnapshotID  = manifest.ACPISnapshotID,
                            ACPITableIndex  = index,
                            ACPITableOffset = offset,
                        },
                        cancellationToken).ConfigureAwait(false);

                    var chunk = response.ACPITableBytes;

                    if (response.ACPISnapshotID  != manifest.ACPISnapshotID
                     || response.ACPITableIndex  != index
                     || response.ACPITableOffset != offset
                     || chunk == null
                     || chunk.Length == 0
                     || chunk.Length > HardwareMonitorProtocolDefaults.ACPITableChunkSize
                     || chunk.Length > data.Length - offset)
                    {
                        throw new InvalidDataException("The service returned an invalid ACPI table chunk.");
                    }

                    Array.Copy(chunk, 0, data, offset, chunk.Length);

                    offset += chunk.Length;
                }

                tables[index] = new ACPITableSnapshotEntry
                {
                    Name      = descriptor.Name,
                    Signature = descriptor.Signature,
                    Length    = descriptor.Length,
                    Data      = data,
                };
            }

            return new ACPITableSnapshot
            {
                Tables = tables,
                Issues = manifest.ACPITables.Issues,
            };
        }

        /// <inheritdoc/>
        public async Task<HardwareMonitorCommandResult> TrySetAutomaticFanControlAsync(
            string hardwareID,
            string controlID,
            CancellationToken cancellationToken)
        {
            var response = await SendRequestAsync<CommandResultProtocolMessage>(
                new SetAutomaticFanControlProtocolMessage
                {
                    HardwareID = hardwareID,
                    ControlID  = controlID,
                },
                cancellationToken).ConfigureAwait(false);

            return response.Result ?? HardwareMonitorCommandResult.Failed(string.Empty);
        }

        /// <inheritdoc/>
        public async Task<HardwareMonitorCommandResult> TrySetManualFanDutyPercentAsync(
            string hardwareID,
            string controlID,
            int dutyPercent,
            CancellationToken cancellationToken)
        {
            var response = await SendRequestAsync<CommandResultProtocolMessage>(
                new SetManualFanDutyPercentProtocolMessage
                {
                    HardwareID  = hardwareID,
                    ControlID   = controlID,
                    DutyPercent = dutyPercent,
                },
                cancellationToken).ConfigureAwait(false);

            return response.Result ?? HardwareMonitorCommandResult.Failed(string.Empty);
        }

        /// <inheritdoc/>
        public async Task SetServiceUpdateIntervalAsync(TimeSpan interval, CancellationToken cancellationToken)
        {
            await SendRequestAsync<CommandResultProtocolMessage>(
                new SetServiceUpdateIntervalProtocolMessage { ServiceUpdateInterval = interval },
                cancellationToken).ConfigureAwait(false);
            Interlocked.Exchange(ref _serviceUpdateIntervalTicks, interval.Ticks);
        }

        /// <inheritdoc/>
        public async Task SetHardwareCategoryUpdateIntervalsAsync(
            HardwareCategoryUpdateIntervals intervals,
            CancellationToken cancellationToken)
        {
            if (intervals == null)
            {
                throw new ArgumentNullException(nameof(intervals));
            }

            await SendRequestAsync<CommandResultProtocolMessage>(
                new SetHardwareCategoryUpdateIntervalsProtocolMessage { HardwareCategoryUpdateIntervals = intervals },
                cancellationToken).ConfigureAwait(false);

            UpdateHardwareCategoryUpdateIntervals(intervals);
        }

        /// <inheritdoc/>
        public async Task UpdateHardwareMonitoringAsync(
            HardwareMonitorSubscriptionOptions options,
            CancellationToken cancellationToken)
        {
            await SendRequestAsync<CommandResultProtocolMessage>(
                new UpdateHardwareMonitoringProtocolMessage { SubscriptionOptions = options },
                cancellationToken)
                .ConfigureAwait(false);
        }

        /// <inheritdoc/>
        public async Task<HardwareMonitorServiceConfigurationResult> GetServiceConfigurationAsync(
            CancellationToken cancellationToken)
        {
            var response = await SendRequestAsync<ServiceConfigurationProtocolMessage>(
                new GetServiceConfigurationProtocolMessage(), cancellationToken).ConfigureAwait(false);

            return new HardwareMonitorServiceConfigurationResult
            {
                Configuration = response.ServiceConfiguration,
                Credentials   = response.CredentialInfos
                    ?? Array.Empty<HardwareMonitorCredentialInfo>(),
            };
        }

        /// <inheritdoc/>
        public async Task<IReadOnlyList<SensorWarningRule>> GetSensorWarningRulesAsync(CancellationToken cancellationToken)
        {
            var response = await SendRequestAsync<SensorWarningRulesProtocolMessage>(
                new GetSensorWarningRulesProtocolMessage(), cancellationToken).ConfigureAwait(false);

            Volatile.Write(ref _activeSensorWarningRuleIDs,
                response.ActiveSensorWarningRuleIDs?.ToArray() ?? Array.Empty<string>());

            return response.SensorWarningRules?.Select(rule => rule.Clone()).ToArray()
                ?? Array.Empty<SensorWarningRule>();
        }

        /// <inheritdoc/>
        public async Task UpsertSensorWarningRuleAsync(SensorWarningRule rule, CancellationToken cancellationToken)
        {
            if (rule == null)
            {
                throw new ArgumentNullException(nameof(rule));
            }

            await SendRequestAsync<CommandResultProtocolMessage>(
                new UpsertSensorWarningRuleProtocolMessage { SensorWarningRule = rule.Clone() },
                cancellationToken).ConfigureAwait(false);
        }

        /// <inheritdoc/>
        public async Task RemoveSensorWarningRuleAsync(string ruleID, CancellationToken cancellationToken)
        {
            await SendRequestAsync<CommandResultProtocolMessage>(
                new RemoveSensorWarningRuleProtocolMessage { SensorWarningRuleIDToRemove = ruleID },
                cancellationToken).ConfigureAwait(false);
        }

        /// <inheritdoc/>
        public async Task<IReadOnlyList<SensorHistoryPoint>> GetRecordedSensorHistoryAsync(
            string hardwareID,
            string sensorID,
            DateTime startUtc,
            DateTime endUtc,
            int maximumSamples,
            CancellationToken cancellationToken)
        {
            var response = await SendRequestAsync<RecordedSensorHistoryProtocolMessage>(
                new GetRecordedSensorHistoryProtocolMessage
                {
                    HardwareID            = hardwareID,
                    SensorID              = sensorID,
                    HistoryStartUtc       = startUtc,
                    HistoryEndUtc         = endUtc,
                    HistoryMaximumSamples = maximumSamples,
                },
                cancellationToken).ConfigureAwait(false);

            return response.RecordedHistory ?? Array.Empty<SensorHistoryPoint>();
        }

        /// <inheritdoc/>
        public async Task UpdateServiceConfigurationAsync(
            HardwareMonitorServiceConfiguration configuration,
            CancellationToken cancellationToken)
        {
            await SendRequestAsync<CommandResultProtocolMessage>(
                new UpdateServiceConfigurationProtocolMessage { ServiceConfiguration = configuration },
                cancellationToken).ConfigureAwait(false);

            if (configuration != null)
            {
                Interlocked.Exchange(ref _serviceUpdateIntervalTicks, configuration.ServiceUpdateInterval.Ticks);

                UpdateHardwareCategoryUpdateIntervals(configuration.HardwareCategoryUpdateIntervals);
            }
        }

        /// <inheritdoc/>
        public async Task UpdateCredentialsAsync(
            IReadOnlyList<HardwareMonitorCredentialUpdate> credentials,
            CancellationToken cancellationToken)
        {
            await SendRequestAsync<CommandResultProtocolMessage>(
                new UpdateCredentialsProtocolMessage { CredentialUpdates = credentials },
                cancellationToken).ConfigureAwait(false);
        }

        /// <inheritdoc/>
        public async Task UpdateServiceConfigurationAndCredentialsAsync(
            HardwareMonitorServiceConfiguration configuration,
            IReadOnlyList<HardwareMonitorCredentialUpdate> credentials,
            CancellationToken cancellationToken)
        {
            await SendRequestAsync<CommandResultProtocolMessage>(
                new UpdateServiceConfigurationAndCredentialsProtocolMessage
                {
                    ServiceConfiguration = configuration,
                    CredentialUpdates    = credentials,
                },
                cancellationToken).ConfigureAwait(false);

            if (configuration != null)
            {
                Interlocked.Exchange(ref _serviceUpdateIntervalTicks, configuration.ServiceUpdateInterval.Ticks);

                UpdateHardwareCategoryUpdateIntervals(configuration.HardwareCategoryUpdateIntervals);
            }
        }

        /// <inheritdoc/>
        public async Task<HardwareMonitorCommandResult> RestartServiceAsync(CancellationToken cancellationToken)
        {
            var response = await SendRequestAsync<CommandResultProtocolMessage>(
                new RestartServiceProtocolMessage(), cancellationToken).ConfigureAwait(false);

            return response.Result ?? HardwareMonitorCommandResult.Failed(string.Empty);
        }

        /// <inheritdoc/>
        public async Task<HardwareMonitorCommandResult> ShutdownServiceAsync(CancellationToken cancellationToken)
        {
            var response = await SendRequestAsync<CommandResultProtocolMessage>(
                new ShutdownServiceProtocolMessage(), cancellationToken).ConfigureAwait(false);

            if (response.Result?.IsSuccess == true && _connectionOptions.UseLocalTransport)
            {
                Volatile.Write(ref _connectedLocalEndpoint, null);
            }

            return response.Result ?? HardwareMonitorCommandResult.Failed(string.Empty);
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;

            Disconnect(new ObjectDisposedException(nameof(TcpHardwareMonitorClient)));
        }

        #endregion

        #region Internal

        /// <summary>
        /// Identifies a reconnect to the previously authenticated local IPC endpoint.
        /// </summary>
        /// <param name="destination">The endpoint the client is opening.</param>
        /// <param name="establishedEndpoint">The last authenticated local endpoint, or null.</param>
        /// <returns>Whether the destination uses local IPC and matches the established endpoint.</returns>
        internal static bool IsReconnectToEstablishedLocalEndpoint(HardwareMonitorConnectionOptions destination,
            HardwareMonitorConnectionOptions establishedEndpoint)
        {
            return destination.UseLocalTransport
                && establishedEndpoint != null
                && destination.Port == establishedEndpoint.Port
                && string.Equals(destination.LocalTransportApplicationID, establishedEndpoint.LocalTransportApplicationID,
                    StringComparison.Ordinal);
        }

        #endregion

        #region Private

        /// <summary>
        /// Captures the current update cadence and hardware filter for a subscription.
        /// </summary>
        /// <returns>The subscription options to send to the service.</returns>
        private HardwareMonitorSubscriptionOptions CreateSubscriptionOptions()
        {
            return new HardwareMonitorSubscriptionOptions
            {
                UpdateMode           = _subscriptionOptions.UpdateMode,
                UpdateInterval       = UpdateInterval,
                RediscoveryInterval  = RediscoveryInterval,
                IncludeHiddenSensors = IncludeHiddenSensors,
                HardwareOptions      = HardwareMonitorHardwareOptions.CloneOrDefault(HardwareOptions),
            };
        }

        /// <summary>
        /// Opens a local IPC or TCP connection, reads service capabilities and starts the protocol reader.
        /// </summary>
        /// <param name="options">The destination and transport options.</param>
        /// <param name="cancellationToken">Cancels connection and protocol negotiation.</param>
        /// <returns>A task that completes when the protocol reader is running.</returns>
        /// <exception cref="InvalidOperationException">
        /// The handshake is rejected, the protocol version is unsupported, or the Linux service lacks root privileges.
        /// </exception>
        private async Task ConnectAsync(HardwareMonitorConnectionOptions options, CancellationToken cancellationToken)
        {
            var connectStopwatch = Stopwatch.StartNew();
            var tcpClient        = options.UseLocalTransport ? null : new TcpClient();
            Stream stream        = null;

            // Open the configured transport and validate the Hello response.
            try
            {
                var tcpStopwatch = Stopwatch.StartNew();

                try
                {
                    if (options.UseLocalTransport)
                    {
                        stream = await HardwareMonitorLocalTransport.ConnectAsync(
                            options.Port, cancellationToken, options.LocalTransportApplicationID).ConfigureAwait(false);
                    }
                    else
                    {
                        await ConnectTcpAsync(tcpClient, options.Host, options.Port, cancellationToken).ConfigureAwait(false);
                        stream = tcpClient.GetStream();
                    }
                }
                finally
                {
                    tcpStopwatch.Stop();

                    _timingDiagnostics.LastTcpConnectDurationMilliseconds =
                        TimeSpanExtensions.ToDurationMilliseconds(tcpStopwatch.Elapsed);
                }

                if (!options.UseLocalTransport && options.UseTLS)
                {
                    var sslStream = new SslStream(stream, false, ServerCertificateValidation.Create(options));
                    stream = sslStream;

                    await FrameworkCompatibility
                        .AuthenticateAsClientAsync(sslStream, options.Host, cancellationToken)
                        .ConfigureAwait(false);

                }

                var helloStopwatch = Stopwatch.StartNew();

                var hello = new HelloProtocolMessage
                {
                    RequestID           = Interlocked.Increment(ref _requestID),
                    AuthenticationToken = options.UseLocalTransport ? string.Empty : options.AuthenticationToken,
                };

                await HardwareMonitorProtocolStream.WriteMessageAsync(stream, hello, cancellationToken).ConfigureAwait(false);

                var response = await HardwareMonitorProtocolStream.ReadMessageAsync(stream, cancellationToken).ConfigureAwait(false);

                if (response is ErrorProtocolMessage error)
                {
                    throw new InvalidOperationException(error.ErrorMessage);
                }

                var helloResult = response.ToMessage<HelloResultProtocolMessage>();

                if (helloResult.Capabilities?.ProtocolVersion != HardwareMonitorProtocolDefaults.ProtocolVersion)
                {
                    throw new InvalidOperationException("Unsupported service protocol version.");
                }

                if (StringExtensions.Contains(
                        helloResult.Capabilities.ServiceOperatingSystem,
                        "Linux",
                        StringComparison.OrdinalIgnoreCase)
                 && helloResult.Capabilities.ServiceIsElevated != true)
                {
                    throw new InvalidOperationException(
                        "The Linux hardware monitor service is not running with root privileges.");
                }

                helloStopwatch.Stop();
                connectStopwatch.Stop();

                _timingDiagnostics.LastHelloRoundTripDurationMilliseconds = TimeSpanExtensions.ToDurationMilliseconds(helloStopwatch  .Elapsed);
                _timingDiagnostics.LastConnectDurationMilliseconds        = TimeSpanExtensions.ToDurationMilliseconds(connectStopwatch.Elapsed);

                lock (_connectionStateLock)
                {
                    ThrowIfDisposed();

                    _tcpClient    = tcpClient;
                    _capabilities = helloResult.Capabilities;

                    if (options.UseLocalTransport)
                    {
                        Volatile.Write(ref _connectedLocalEndpoint, options);
                    }

                    Interlocked.Exchange(ref _serviceUpdateIntervalTicks, helloResult.Capabilities.ServiceUpdateInterval.Ticks);

                    UpdateHardwareCategoryUpdateIntervals(helloResult.Capabilities.HardwareCategoryUpdateIntervals);

                    _connectionCancellationTokenSource = new CancellationTokenSource();
                    _stream                            = stream;
                    _readerTask                        = RunReaderLoopAsync(stream, _connectionCancellationTokenSource.Token);
                }
            }
            catch
            {
                stream?.Dispose();
                tcpClient?.Dispose();
                throw;
            }
        }

        /// <summary>
        /// Opens the TCP socket using the timeout appropriate for the endpoint.
        /// </summary>
        /// <param name="client">The socket to connect.</param>
        /// <param name="host">The service host name or address.</param>
        /// <param name="port">The service TCP port.</param>
        /// <param name="cancellationToken">Cancels the connection attempt.</param>
        /// <returns>A task that completes when the socket connects.</returns>
        /// <exception cref="TimeoutException">The endpoint-specific TCP connection timeout elapsed.</exception>
        private static async Task ConnectTcpAsync(TcpClient client, string host, int port, CancellationToken cancellationToken)
        {
            var timeout = HardwareMonitorHost.IsLoopback(host)
                ? TimeSpan.FromMilliseconds(HardwareMonitorProtocolDefaults.LocalhostConnectTimeoutMilliseconds)
                : TimeSpan.FromSeconds(10);

            // Combine the endpoint-specific TCP timeout with caller cancellation.
            using var timeoutSource = new CancellationTokenSource(timeout);
            using var linkedSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutSource.Token);

            try
            {
                await FrameworkCompatibility
                    .ConnectAsync(client, host, port, linkedSource.Token)
                    .ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested && timeoutSource.IsCancellationRequested)
            {
                throw new TimeoutException($"Timed out connecting to {host}:{port}.");
            }
        }

        /// <summary>
        /// Checks for a published stream whose protocol reader is still running.
        /// </summary>
        /// <returns>Whether the active connection can be reused.</returns>
        private bool HasActiveConnection()
        {
            lock (_connectionStateLock)
            {
                return _stream != null && _readerTask?.IsCompleted == false;
            }
        }

        /// <summary>
        /// Reuses an active protocol stream or establishes a new service connection.
        /// </summary>
        /// <param name="cancellationToken">Cancels connection establishment.</param>
        /// <returns>A task that completes when a service connection is ready.</returns>
        private async Task EnsureConnectedAsync(CancellationToken cancellationToken)
        {
            // Serialize connection establishment so concurrent callers share one negotiated protocol stream.
            ThrowIfDisposed();

            if (HasActiveConnection())
            {
                return;
            }

            await _connectionSemaphore.WaitAsync(cancellationToken).ConfigureAwait(false);

            try
            {
                ThrowIfDisposed();

                if (HasActiveConnection())
                {
                    return;
                }

                Disconnect(new IOException("Reconnecting."));

                var options = _connectionOptions;

                // Reopen an established local endpoint directly.
                // The service can restart its listener in place.
                if (_localServiceManager != null
                 && !IsReconnectToEstablishedLocalEndpoint(options, Volatile.Read(ref _connectedLocalEndpoint))
                 && _localServiceManager.CanManageConnection(options))
                {
                    await _localServiceManager.EnsureStartedAsync(options, cancellationToken).ConfigureAwait(false);
                }

                await ConnectAsync(options, cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                _connectionSemaphore.Release();
            }
        }

        /// <summary>
        /// Subscribes to hardware updates on the active stream and reads a snapshot from that stream.
        /// </summary>
        /// <param name="forceUpdate">Whether to send an update for an existing subscription.</param>
        /// <param name="cancellationToken">Cancels the connection, subscription or snapshot wait.</param>
        /// <returns>The received hardware snapshot.</returns>
        private async Task<HardwareMonitorSnapshot> ReadSnapshotAsync(bool forceUpdate, CancellationToken cancellationToken)
        {
            await EnsureConnectedAsync(cancellationToken).ConfigureAwait(false);

            var interval = UpdateInterval;
            var mode     = _subscriptionOptions.UpdateMode;

            Stream stream;
            SubscriptionProtocolMessage request = null;
            long? sequence = null;

            lock (_connectionStateLock)
            {
                stream = _stream ?? throw new IOException("The protocol connection was closed.");

                if (forceUpdate || !_subscribed || _appliedDeliveryInterval != interval || _appliedUpdateMode != mode)
                {
                    sequence = _snapshotUpdateSequence;
                    request  = _subscribed
                        ? new UpdateSubscriptionProtocolMessage { DeliveryInterval = interval, UpdateMode = mode }
                        : new SubscribeUpdatesProtocolMessage   { DeliveryInterval = interval, UpdateMode = mode };
                }
            }

            if (request != null)
            {
                await SendRequestAsync<CommandResultProtocolMessage>(request, cancellationToken, stream).ConfigureAwait(false);

                lock (_connectionStateLock)
                {
                    VerifyActiveStream(stream);

                    _subscribed              = true;
                    _appliedDeliveryInterval = interval;
                    _appliedUpdateMode       = mode;
                }
            }

            return await WaitForSnapshotAsync(stream, sequence, cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Sends a protocol request and waits for its matching response.
        /// </summary>
        /// <typeparam name="TResponse">The expected concrete response type.</typeparam>
        /// <param name="request">The request to send.</param>
        /// <param name="cancellationToken">Cancels the request.</param>
        /// <param name="expectedStream">The required active stream, or <see langword="null"/> to connect as needed.</param>
        /// <param name="preserveConnectionOnResponseFailure">Whether failures outside the frame write preserve the connection.</param>
        /// <returns>The typed response associated with the request identifier.</returns>
        /// <exception cref="InvalidOperationException">
        /// The request identifier is already pending or the service returns a protocol error.
        /// </exception>
        private async Task<TResponse> SendRequestAsync<TResponse>(
            HardwareMonitorProtocolMessage request,
            CancellationToken cancellationToken,
            Stream expectedStream = null,
            bool preserveConnectionOnResponseFailure = false)
            where TResponse : HardwareMonitorProtocolMessage
        {
            var requestStarted = Stopwatch.GetTimestamp();

            if (expectedStream == null)
            {
                await EnsureConnectedAsync(cancellationToken).ConfigureAwait(false);
            }

            request.RequestID = Interlocked.Increment(ref _requestID);

            // Register the completion source before writing so immediate responses match the request.
            var completion = new TaskCompletionSource<HardwareMonitorProtocolMessage>(
                TaskCreationOptions.RunContinuationsAsynchronously);

            Stream requestStream;

            lock (_connectionStateLock)
            {
                requestStream = _stream ?? throw new IOException("The protocol connection was closed.");

                if (expectedStream != null)
                {
                    VerifyActiveStream(expectedStream);
                }

                if (!_pendingRequests.TryAdd(request.RequestID, completion))
                {
                    throw new InvalidOperationException("Duplicate protocol request ID.");
                }
            }

            bool frameWriteInProgress = false;

            try
            {
                await _writeSemaphore.WaitAsync(cancellationToken).ConfigureAwait(false);

                try
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    var writeStarted = Stopwatch.GetTimestamp();
                    frameWriteInProgress = true;

                    try
                    {
                        await HardwareMonitorProtocolStream.WriteMessageAsync(requestStream, request, cancellationToken).ConfigureAwait(false);
                    }
                    catch (ObjectDisposedException) when (completion.Task.Status == TaskStatus.RanToCompletion)
                    {
                        // Accept the completed response when the stream is disposed during the write.
                    }
                    catch (IOException) when (completion.Task.Status == TaskStatus.RanToCompletion)
                    {
                        // Accept the completed response when the write reports an I/O error.
                    }

                    frameWriteInProgress = false;

                    _timingDiagnostics.LastRequestWriteDurationMilliseconds =
                        TimeSpanExtensions.ToDurationMilliseconds(FrameworkCompatibility.GetElapsedTime(writeStarted));
                }
                finally
                {
                    _writeSemaphore.Release();
                }

                var response = await FrameworkCompatibility
                    .WaitAsync(completion.Task, s_protocolRequestTimeout, cancellationToken)
                    .ConfigureAwait(false);

                _timingDiagnostics.LastRequestKind = request.Kind.ToString();
                _timingDiagnostics.LastRequestRoundTripDurationMilliseconds =
                    TimeSpanExtensions.ToDurationMilliseconds(FrameworkCompatibility.GetElapsedTime(requestStarted));

                if (response is ErrorProtocolMessage error)
                {
                    throw new InvalidOperationException(error.ErrorMessage);
                }

                return response.ToMessage<TResponse>();
            }
            catch
            {
                // A failed frame write can leave a partial message on the stream. Close that stream.
                if (!preserveConnectionOnResponseFailure || frameWriteInProgress)
                {
                    Disconnect(new IOException("Protocol request failed."), sourceStream: requestStream);
                }

                throw;
            }
            finally
            {
                _pendingRequests.TryRemove(request.RequestID, out _);
            }
        }

        /// <summary>
        /// Reads protocol responses and publishes incoming hardware snapshots.
        /// </summary>
        /// <param name="stream">The negotiated service stream.</param>
        /// <param name="cancellationToken">Stops the reader when the connection closes.</param>
        /// <returns>A task that completes when the stream closes.</returns>
        private async Task RunReaderLoopAsync(Stream stream, CancellationToken cancellationToken)
        {
            Exception failure = null;

            try
            {
                // Read and dispatch protocol messages until cancellation or transport failure ends the session.
                while (!cancellationToken.IsCancellationRequested)
                {
                    var message = await HardwareMonitorProtocolStream.ReadMessageAsync(stream, cancellationToken).ConfigureAwait(false);

                    lock (_connectionStateLock)
                    {
                        if (!ReferenceEquals(_stream, stream))
                        {
                            return;
                        }

                        if (message is HardwareUpdateProtocolMessage update)
                        {
                            if (update.ServiceUpdateInterval is { } serviceUpdateInterval
                             && serviceUpdateInterval > TimeSpan.Zero)
                            {
                                Interlocked.Exchange(ref _serviceUpdateIntervalTicks, serviceUpdateInterval.Ticks);
                            }

                            if (update.HardwareCategoryUpdateIntervals != null)
                            {
                                UpdateHardwareCategoryUpdateIntervals(update.HardwareCategoryUpdateIntervals);
                            }

                            Volatile.Write(ref _activeSensorWarningRuleIDs,
                                update.ActiveSensorWarningRuleIDs?.ToArray() ?? Array.Empty<string>());

                            if (TryApplyHardwareUpdate(update))
                            {
                                ++_snapshotUpdateSequence;

                                _lastSnapshotTimestamp = _snapshotClock.Elapsed;

                                _nextSnapshotUpdateCompletion?.TrySetResult(_currentSnapshot);
                                _nextSnapshotUpdateCompletion = null;
                            }

                            continue;
                        }

                        if (_pendingRequests.TryRemove(message.RequestID, out var completion))
                        {
                            completion.TrySetResult(message);
                        }
                    }
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
            }
            catch (Exception ex)
            {
                failure = ex;
            }
            finally
            {
                if (failure != null)
                {
                    Disconnect(failure, sourceStream: stream);
                }
            }
        }

        /// <summary>
        /// Returns a fresh cached snapshot or waits for a new snapshot on the specified stream.
        /// </summary>
        /// <param name="stream">The stream that received the subscription request.</param>
        /// <param name="previousSequence">The sequence preceding a subscription request, or <see langword="null"/>.</param>
        /// <param name="cancellationToken">Cancels the wait.</param>
        /// <returns>The hardware snapshot received on the specified stream.</returns>
        /// <exception cref="TimeoutException">The service stopped delivering hardware snapshots.</exception>
        private async Task<HardwareMonitorSnapshot> WaitForSnapshotAsync(
            Stream stream, long? previousSequence, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();

            Task<HardwareMonitorSnapshot> pendingSnapshot = null;
            TimeSpan                      timeout;

            lock (_connectionStateLock)
            {
                VerifyActiveStream(stream);

                if (_currentSnapshot.SnapshotRevision > 0
                 && (!previousSequence.HasValue || _snapshotUpdateSequence > previousSequence.Value))
                {
                    var elapsed = _snapshotClock.Elapsed - _lastSnapshotTimestamp;

                    if (elapsed < GetSnapshotTimeout())
                    {
                        return _currentSnapshot;
                    }

                    timeout = TimeSpan.Zero;
                }
                else
                {
                    timeout = GetSnapshotTimeout();

                    _nextSnapshotUpdateCompletion ??= new TaskCompletionSource<HardwareMonitorSnapshot>(
                        TaskCreationOptions.RunContinuationsAsynchronously);

                    pendingSnapshot = _nextSnapshotUpdateCompletion.Task;
                }
            }

            if (pendingSnapshot != null)
            {
                try
                {
                    return await FrameworkCompatibility.WaitAsync(pendingSnapshot, timeout, cancellationToken)
                        .ConfigureAwait(false);
                }
                catch (TimeoutException)
                {
                }
            }

            var failure = new TimeoutException("The monitoring service did not send a hardware snapshot in time.");
            Disconnect(failure, stream);

            throw failure;
        }

        /// <summary>
        /// Computes the snapshot timeout from the delivery and service polling intervals.
        /// </summary>
        /// <returns>The longer of the minimum timeout and polling or delivery intervals.</returns>
        private TimeSpan GetSnapshotTimeout()
        {
            var interval = Math.Max(_appliedDeliveryInterval.Ticks, ServiceUpdateInterval.Ticks);

            // Include the configured polling interval of each hardware category in the timeout calculation.
            foreach (var hardwareKind in HardwareCategoryUpdateIntervals.HardwareKinds)
            {
                if (_hardwareCategoryUpdateIntervals.GetInterval(hardwareKind) is { } categoryInterval)
                {
                    interval = Math.Max(interval, categoryInterval.Ticks);
                }
            }

            interval = Math.Min(interval, HardwareMonitorProtocolDefaults.MaximumDeliveryInterval.Ticks);

            return TimeSpan.FromTicks(Math.Max(s_protocolRequestTimeout.Ticks, interval * SnapshotTimeoutIntervals));
        }

        /// <summary>
        /// Checks that the requested stream is still the active connection.
        /// </summary>
        /// <param name="stream">The stream associated with the operation.</param>
        /// <exception cref="IOException">The stream is no longer active.</exception>
        private void VerifyActiveStream(Stream stream)
        {
            if (!ReferenceEquals(_stream, stream))
            {
                throw new IOException("The protocol connection was closed.");
            }
        }

        /// <summary>
        /// Closes the active transport and fails pending requests or snapshot waits.
        /// </summary>
        /// <param name="failure">The error reported to pending requests.</param>
        /// <param name="sourceStream">The stream that reported the failure, or <see langword="null"/>.</param>
        private void Disconnect(Exception failure, Stream sourceStream = null)
        {
            CancellationTokenSource source;
            Stream                  stream;
            TcpClient               tcpClient;

            lock (_connectionStateLock)
            {
                // Ignore a failure reported by a reader or writer whose stream was replaced.
                if (sourceStream != null && !ReferenceEquals(_stream, sourceStream))
                {
                    return;
                }

                source    = _connectionCancellationTokenSource;
                stream    = _stream;
                tcpClient = _tcpClient;

                _connectionCancellationTokenSource = null;
                _stream                            = null;
                _tcpClient                         = null;
                _capabilities                      = null;
                _subscribed                        = false;
                _readerTask                        = null;
                _currentSnapshot                   = HardwareMonitorSnapshot.Empty;
                _lastSnapshotTimestamp             = TimeSpan.Zero;
                _snapshotUpdateSequence            = 0;

                Volatile.Write(ref _activeSensorWarningRuleIDs, Array.Empty<string>());

                if (_nextSnapshotUpdateCompletion?.TrySetException(failure) == true)
                {
                    // Observe the failure even if every snapshot waiter was canceled.
                    _ = _nextSnapshotUpdateCompletion.Task.Exception;
                }

                _nextSnapshotUpdateCompletion = null;

                // Complete requests registered on the detached stream before a replacement can register requests.
                foreach (var pending in _pendingRequests.ToArray())
                {
                    if (_pendingRequests.TryRemove(pending.Key, out var completion))
                    {
                        completion.TrySetException(failure);
                    }
                }
            }

            // Only dispose the detached transport; a reconnect may already have published a new one.
            source?.Cancel();

            stream?.Dispose();
            tcpClient?.Dispose();
            source?.Dispose();
        }

        /// <summary>
        /// Captures the latest connection and request timing measurements.
        /// </summary>
        /// <returns>The latest connection, request, and local-service timings.</returns>
        private HardwareMonitorClientTimingDiagnostics CreateTimingDiagnostics()
        {
            var diagnostics = _localServiceManager?.CreateTimingDiagnostics() ?? new HardwareMonitorClientTimingDiagnostics();

            diagnostics.LastConnectDurationMilliseconds                 = _timingDiagnostics.LastConnectDurationMilliseconds;
            diagnostics.LastTcpConnectDurationMilliseconds              = _timingDiagnostics.LastTcpConnectDurationMilliseconds;
            diagnostics.LastHelloRoundTripDurationMilliseconds          = _timingDiagnostics.LastHelloRoundTripDurationMilliseconds;
            diagnostics.LastRequestKind                                 = _timingDiagnostics.LastRequestKind;
            diagnostics.LastRequestRoundTripDurationMilliseconds        = _timingDiagnostics.LastRequestRoundTripDurationMilliseconds;
            diagnostics.LastRequestWriteDurationMilliseconds            = _timingDiagnostics.LastRequestWriteDurationMilliseconds;
            diagnostics.LastSnapshotApplyDurationMilliseconds           = _timingDiagnostics.LastSnapshotApplyDurationMilliseconds;
            diagnostics.LastProtocolSerializationDurationMilliseconds   = _timingDiagnostics.LastProtocolSerializationDurationMilliseconds;
            diagnostics.LastProtocolDeserializationDurationMilliseconds = _timingDiagnostics.LastProtocolDeserializationDurationMilliseconds;
            diagnostics.LastProtocolWriteMessageSizeBytes               = _timingDiagnostics.LastProtocolWriteMessageSizeBytes;
            diagnostics.LastProtocolReadMessageSizeBytes                = _timingDiagnostics.LastProtocolReadMessageSizeBytes;

            return diagnostics;
        }

        /// <summary>
        /// Applies a complete snapshot or compatible delta received from the service.
        /// </summary>
        /// <param name="response">The incoming hardware update message.</param>
        /// <returns>Whether the message supplied snapshot data.</returns>
        /// <exception cref="InvalidOperationException">
        /// The delta's base revision does not match the cached snapshot revision.
        /// </exception>
        private bool TryApplyHardwareUpdate(HardwareUpdateProtocolMessage response)
        {
            var started = Stopwatch.GetTimestamp();

            if (response.Snapshot != null)
            {
                if (response.Snapshot.SnapshotRevision <= 0)
                {
                    return false;
                }

                _currentSnapshot = response.Snapshot;
            }
            else if (response.Delta != null)
            {
                if (_currentSnapshot.SnapshotRevision <= 0
                 || _currentSnapshot.SnapshotRevision != response.Delta.BaseSnapshotRevision)
                {
                    throw new InvalidOperationException("Delta base revision does not match.");
                }

                _currentSnapshot = HardwareMonitorDeltaApplier.ApplyDelta(_currentSnapshot, response.Delta);
            }
            else
            {
                return false;
            }

            SensorHistory?.AddSnapshot(_currentSnapshot);

            _timingDiagnostics.LastSnapshotApplyDurationMilliseconds           = TimeSpanExtensions.ToDurationMilliseconds(FrameworkCompatibility.GetElapsedTime(started));
            _timingDiagnostics.LastProtocolSerializationDurationMilliseconds   = HardwareMonitorProtocolStream.LastSerializationDurationMilliseconds;
            _timingDiagnostics.LastProtocolDeserializationDurationMilliseconds = HardwareMonitorProtocolStream.LastDeserializationDurationMilliseconds;
            _timingDiagnostics.LastProtocolWriteMessageSizeBytes               = HardwareMonitorProtocolStream.LastWriteMessageSizeBytes;
            _timingDiagnostics.LastProtocolReadMessageSizeBytes                = HardwareMonitorProtocolStream.LastReadMessageSizeBytes;

            return true;
        }

        /// <summary>
        /// Replaces the locally cached category-specific service update intervals.
        /// </summary>
        /// <param name="intervals">The interval overrides received from the service.</param>
        private void UpdateHardwareCategoryUpdateIntervals(HardwareCategoryUpdateIntervals intervals)
        {
            lock (_connectionStateLock)
            {
                _hardwareCategoryUpdateIntervals = intervals?.Clone() ?? new HardwareCategoryUpdateIntervals();
            }
        }

        /// <summary>
        /// Rejects operations after the client has been disposed.
        /// </summary>
        /// <exception cref="ObjectDisposedException">
        /// Thrown when the operation is attempted after the object has been disposed.
        /// </exception>
        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(TcpHardwareMonitorClient));
            }
        }

        #endregion
    }
}

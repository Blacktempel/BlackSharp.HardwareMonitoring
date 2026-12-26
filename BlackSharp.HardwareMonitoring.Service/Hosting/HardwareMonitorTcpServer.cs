// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.IO;
using BlackSharp.Core.Logging;
using BlackSharp.Core.Network;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Export;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Protocol.Messages;
using BlackSharp.HardwareMonitoring.DataAccess.Interfaces;
using BlackSharp.HardwareMonitoring.DataAccess.Sqlite;
using BlackSharp.HardwareMonitoring.Service.Backends;
using BlackSharp.HardwareMonitoring.Service.History;
using BlackSharp.HardwareMonitoring.Service.Runtime;
using BlackSharp.HardwareMonitoring.Service.Updates;
using BlackSharp.Platform.Startup.Security;
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Reflection;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Channels;
using PlatformOperatingSystem = BlackSharp.Core.Platform.OperatingSystem;

namespace BlackSharp.HardwareMonitoring.Service.Hosting
{
    /// <summary>
    /// Accepts authenticated hardware-monitoring clients and serves hardware snapshots and control requests.
    /// </summary>
    public sealed class HardwareMonitorTcpServer : IDisposable, IHardwareMonitorPollingDemand
    {
        #region Constructor

        /// <summary>
        /// Configures the hardware backends, local listener and service dependencies.
        /// </summary>
        /// <param name="options">The service options.</param>
        /// <param name="backendFactories">The available hardware backends.</param>
        /// <param name="localListener">The caller-owned OS-authenticated IPC listener.</param>
        /// <param name="optionsPersistence">The service options writer, or null to use the configuration path.</param>
        /// <param name="startupRegistration">The operating-system startup registration handler, or null.</param>
        /// <param name="remoteUpdateLauncher">Starts requested service updates.</param>
        /// <param name="historyRepositoryFactories">Additional history storage providers, or null.</param>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="options"/>, <paramref name="backendFactories"/>, <paramref name="localListener"/>,
        /// or <paramref name="remoteUpdateLauncher"/> is null.
        /// </exception>
        /// <exception cref="InvalidOperationException">
        /// No backend ID is configured and the registry does not contain exactly one backend.
        /// </exception>
        public HardwareMonitorTcpServer(
            HardwareMonitorServiceOptions options,
            IEnumerable<IHardwareMonitorBackendFactory> backendFactories,
            IHardwareMonitorLocalListener localListener,
            IHardwareMonitorServiceOptionsPersistence optionsPersistence = null,
            IHardwareMonitorServiceStartupRegistration startupRegistration = null,
            IRemoteUpdateLauncher remoteUpdateLauncher = null,
            IEnumerable<ISensorHistoryRepositoryFactory> historyRepositoryFactories = null)
        {
            // Store the dependencies and normalize the supplied options.
            _options              = options ?? throw new ArgumentNullException(nameof(options));
            _optionsPersistence   = optionsPersistence;
            _startupRegistration  = startupRegistration;
            _localListener        = localListener ?? throw new ArgumentNullException(nameof(localListener));

            if (backendFactories == null)
            {
                throw new ArgumentNullException(nameof(backendFactories));
            }

            NormalizeOptions(_options);

            var configurationDirectory = string.IsNullOrWhiteSpace(_options.ConfigurationPath)
                ? null
                : Path.GetDirectoryName(_options.ConfigurationPath);

            if (string.IsNullOrWhiteSpace(configurationDirectory))
            {
                configurationDirectory = HardwareMonitorConfigurationPaths.GetConfigurationDirectory();
            }

            _configurationDirectory = configurationDirectory;

            var historyFactories = new List<ISensorHistoryRepositoryFactory>
            {
                new SqliteSensorHistoryRepositoryFactory(),
            };

            if (historyRepositoryFactories != null)
            {
                historyFactories.AddRange(historyRepositoryFactories);
            }

            _historyRepositoryFactories = historyFactories.ToDictionary(
                factory => factory.ProviderID,
                StringComparer.OrdinalIgnoreCase);

            _logger = new Logger(
                Path.Combine(HardwareMonitorConfigurationPaths.GetServiceLogDirectory(configurationDirectory), ServiceLogFileName),
                _options.LogLevel);

            _auditLogger = new Logger(HardwareMonitorConfigurationPaths.GetServiceAuditLogPath(configurationDirectory));

            _backendRegistry = new HardwareMonitorBackendRegistry(backendFactories);

            if (string.IsNullOrWhiteSpace(_options.BackendID))
            {
                if (_backendRegistry.BackendIDs.Count != 1)
                {
                    throw new InvalidOperationException(
                        "A backend ID is required unless exactly one hardware monitoring backend is registered.");
                }

                _options.BackendID = _backendRegistry.BackendIDs.Single();
            }

            _service = _backendRegistry.Create(_options.BackendID, _options);

            _warningEvaluator.SetRules(_options.SensorWarningRules);

            _pollingCoordinator = new HardwareMonitorPollingCoordinator(_service, _options, this, _logger);
            _pollingCoordinator.SnapshotUpdated     += OnSnapshotUpdated;
            _pollingCoordinator.SnapshotRelocalized += OnSnapshotRelocalized;

            var remoteUpdateStatusPath = HardwareMonitorConfigurationPaths.GetRemoteUpdateStatusPath(configurationDirectory);

            _remoteUpdateCoordinator = new RemoteUpdateCoordinator(
                remoteUpdateLauncher ?? throw new ArgumentNullException(nameof(remoteUpdateLauncher)),
                remoteUpdateStatusPath,
                _logger);
        }

        #endregion

        #region Fields

        /// <summary>
        /// Caps the length of a client's authentication token.
        /// </summary>
        private const int MaximumAuthenticationTokenLength    = 1024;

        /// <summary>
        /// Caps the number of configured service credentials.
        /// </summary>
        private const int MaximumCredentialCount              = 256;

        /// <summary>
        /// Caps the number of persisted sensor warning rules.
        /// </summary>
        private const int MaximumSensorWarningRuleCount       = 1024;

        /// <summary>
        /// Caps the length of a credential's display name.
        /// </summary>
        private const int MaximumCredentialNameLength         = 128;

        /// <summary>
        /// Defines the maximum number of unauthenticated local tray status connections.
        /// </summary>
        private const int MaximumTrayConnections              = 64;

        /// <summary>
        /// Defines the maximum size of unauthenticated Hello and tray frames, in bytes.
        /// </summary>
        private const int MaximumHelloMessageSize             = 16 * 1024;

        /// <summary>
        /// Defines the maximum size of authenticated control requests, in bytes.
        /// </summary>
        private const int MaximumClientRequestSize            = 2 * 1024 * 1024;

        /// <summary>
        /// Sets the minimum accepted authentication-token length.
        /// </summary>
        private const int MinimumAuthenticationTokenLength    = 32;

        /// <summary>
        /// Defines the name of the service log file.
        /// </summary>
        private const string ServiceLogFileName = "service.log";

        /// <summary>
        /// Defines the maximum duration allowed for authentication timeout.
        /// </summary>
        private static readonly TimeSpan              s_authenticationTimeout = TimeSpan.FromSeconds(15);

        /// <summary>
        /// The request-read timeout.
        /// </summary>
        private static readonly TimeSpan              s_clientIdleTimeout = TimeSpan.FromMinutes(5);

        /// <summary>
        /// Defines the cancellation timeout for tray shutdown notifications.
        /// </summary>
        private static readonly TimeSpan              s_trayNotificationTimeout = TimeSpan.FromSeconds(2);

        /// <summary>
        /// Configures serialization of service settings and protocol values.
        /// </summary>
        private static readonly JsonSerializerOptions s_jsonOptions = new()
        {
            WriteIndented = true,
            Converters    = { new JsonStringEnumConverter() },
        };

        /// <summary>
        /// Holds the active service configuration.
        /// </summary>
        private readonly HardwareMonitorServiceOptions          _options;

        /// <summary>
        /// Persists authorized changes to the service configuration.
        /// </summary>
        private readonly IHardwareMonitorServiceOptionsPersistence _optionsPersistence;

        /// <summary>
        /// Applies authorized service startup preferences.
        /// </summary>
        private readonly IHardwareMonitorServiceStartupRegistration _startupRegistration;

        /// <summary>
        /// Resolves the configured hardware-monitoring backend.
        /// </summary>
        private readonly HardwareMonitorBackendRegistry         _backendRegistry;

        /// <summary>
        /// Stores the service-local directory used by persistent history providers.
        /// </summary>
        private readonly string                                 _configurationDirectory;

        /// <summary>
        /// Stores the registered persistent history storage providers.
        /// </summary>
        private readonly IReadOnlyDictionary<string, ISensorHistoryRepositoryFactory> _historyRepositoryFactories;

        /// <summary>
        /// Writes service diagnostics to the rotating service log.
        /// </summary>
        private readonly Logger                                 _logger;

        /// <summary>
        /// Writes security-relevant operations to their own diagnostic file.
        /// </summary>
        private readonly Logger                                 _auditLogger;

        /// <summary>
        /// Produces hardware snapshots at the configured polling cadence.
        /// </summary>
        private readonly HardwareMonitorPollingCoordinator      _pollingCoordinator;

        /// <summary>
        /// Stores the clock used to timestamp service process CPU samples.
        /// </summary>
        private readonly Stopwatch                              _processCpuSamplingClock = Stopwatch.StartNew();

        /// <summary>
        /// Tracks active sensor thresholds from service-generated snapshots.
        /// </summary>
        private readonly SensorWarningEvaluator                 _warningEvaluator = new();

        /// <summary>
        /// Tracks remote update requests and their progress.
        /// </summary>
        private readonly RemoteUpdateCoordinator                _remoteUpdateCoordinator;

        /// <summary>
        /// Supplies hardware data through the selected backend.
        /// </summary>
        private readonly IHardwareMonitorBackend                _service;

        /// <summary>
        /// Records sampled snapshots through a background writer.
        /// </summary>
        private SensorHistoryRecorder                           _historyRecorder;

        /// <summary>
        /// Tracks authenticated client sessions for snapshot delivery.
        /// </summary>
        private readonly List<ClientSession>                    _clients     = new();

        /// <summary>
        /// Tracks connection reservations and concurrent authentication attempts.
        /// </summary>
        private readonly ClientConnectionLimiter                _connectionLimiter = new();

        /// <summary>
        /// Stores the connection budget for local IPC sessions and tray streams.
        /// </summary>
        private readonly ClientConnectionLimiter                _localConnectionLimiter = new(24, 8, 8, 16);

        /// <summary>
        /// The OS-authenticated IPC listener.
        /// </summary>
        private readonly IHardwareMonitorLocalListener          _localListener;

        /// <summary>
        /// Stores tray streams used for service shutdown notifications.
        /// </summary>
        private readonly List<Stream>                           _trayStreams = new();

        /// <summary>
        /// Serializes tray ready and shutdown messages so their writes cannot overlap.
        /// </summary>
        private readonly SemaphoreSlim                          _trayMessageLock = new(1, 1);

        /// <summary>
        /// Tracks active client handlers during service shutdown.
        /// </summary>
        private readonly List<Task>                             _clientTasks = new();

        /// <summary>
        /// Protects mutable service configuration during concurrent requests.
        /// </summary>
        private readonly object                                 _configurationLock = new();

        /// <summary>
        /// Identifies the current credential set used to authorize sessions.
        /// </summary>
        private long                                            _credentialRevision;

        /// <summary>
        /// Protects cached snapshot deltas during concurrent delivery.
        /// </summary>
        private readonly object                                 _deltaCacheLock = new();

        /// <summary>
        /// Caches deltas by snapshot revision for subscribed clients.
        /// </summary>
        private readonly Dictionary<long, HardwareMonitorDelta> _deltaCache = new();

        /// <summary>
        /// Tracks revisions that require a full snapshot as the delta base.
        /// </summary>
        private readonly HashSet<long>                          _fullSnapshotBaseRevisions = new();

        /// <summary>
        /// Identifies the snapshot revision represented by the delta cache.
        /// </summary>
        private long                                            _deltaCacheSnapshotRevision;

        /// <summary>
        /// Tracks whether server resources have been released.
        /// </summary>
        private bool                                            _disposed;

        /// <summary>
        /// Accepts incoming TCP client connections.
        /// </summary>
        private TcpListener                                     _listener;

        /// <summary>
        /// Stops the listener, polling, and client handlers during shutdown.
        /// </summary>
        private CancellationTokenSource                         _serverCancellationTokenSource;

        #endregion

        #region Properties

        /// <summary>
        /// Gets whether a service restart has been requested.
        /// </summary>
        public bool RestartRequested { get; private set;
        }

        /// <inheritdoc/>
        bool IHardwareMonitorPollingDemand.HasSubscribers
        {
            get
            {
                lock (_clients)
                {
                    return _clients.Any(client => client.IsSubscribed);
                }
            }
        }

        #endregion

        #region Public

        /// <inheritdoc/>
        public void Dispose()
        {
            lock (_configurationLock)
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
            }

            _serverCancellationTokenSource?.Cancel();
            _listener?.Stop();

            lock (_trayStreams)
            {
                foreach (var stream in _trayStreams)
                {
                    stream.Dispose();
                }

                _trayStreams.Clear();
            }

            lock (_clients)
            {
                // Cancel each tracked session so its handler can release the stream.
                foreach (var client in _clients.ToArray())
                {
                    client.Disconnect();
                }

                _clients.Clear();
            }

            _pollingCoordinator.SnapshotUpdated     -= OnSnapshotUpdated;
            _pollingCoordinator.SnapshotRelocalized -= OnSnapshotRelocalized;

            _pollingCoordinator.Dispose();
            _service.Dispose();
            _historyRecorder?.Dispose();
        }

        /// <summary>
        /// Applies the host's current language preference when the service inherits it.
        /// </summary>
        public void RefreshInheritedLanguage()
        {
            lock (_configurationLock)
            {
                if (!_disposed && string.IsNullOrWhiteSpace(_options.Language)
                 && _optionsPersistence is IHardwareMonitorServiceLanguagePolicy)
                {
                    ApplyServiceLanguage(_options.Language);
                }
            }
        }

        /// <summary>
        /// Runs the configured listeners, hardware polling and client request handlers.
        /// </summary>
        /// <param name="cancellationToken">Stops the service runtime.</param>
        /// <returns>A task that completes when the server run loop and its cleanup finish.</returns>
        public Task RunAsync(CancellationToken cancellationToken) => RunAsync(cancellationToken, false);

        #endregion

        #region Internal

        /// <summary>
        /// Runs the service with an optional OS-assigned TCP port.
        /// </summary>
        /// <param name="cancellationToken">Stops the service runtime.</param>
        /// <param name="useEphemeralTcpPort">Whether to bind TCP to an available port selected by the OS.</param>
        /// <returns>A task that completes when the server run loop and its cleanup finish.</returns>
        internal async Task RunAsync(CancellationToken cancellationToken, bool useEphemeralTcpPort)
        {
            ValidateOptions();

            if (_service is IHardwareMonitorCultureBackend)
            {
                lock (_configurationLock)
                {
                    ApplyServiceLanguage(_options.Language);
                }
            }

            var historyOptions = _options.SensorHistoryRecording;
            var historyFactory = _historyRepositoryFactories[historyOptions.ProviderID];

            _historyRecorder = new SensorHistoryRecorder(
                historyOptions,
                _options.ServiceUpdateInterval,
                historyFactory,
                _configurationDirectory,
                _logger);

            using CancellationTokenSource serverSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

            _serverCancellationTokenSource = serverSource;

            var serverToken = serverSource.Token;

            if (_options.AllowRemoteConnections)
            {
                _listener = new TcpListener(IPAddress.IPv6Any, useEphemeralTcpPort ? 0 : _options.Port);
                _listener.Server.DualMode = true;

                _listener.Start();

                if (useEphemeralTcpPort)
                {
                    _options.Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
                }

                _logger.Log(LogLevel.Info, nameof(HardwareMonitorTcpServer),
                    $"TCP listener started: endpoint={_listener.LocalEndpoint}, TLS={_options.UseTLS}.");
            }

            var monitorTask = RunMonitoringLoopAsync(serverToken);
            var listeners = new List<Task>
            {
                AcceptLocalClientsAsync(serverToken),
            };

            if (_listener != null)
            {
                listeners.Add(AcceptTcpClientsAsync(serverToken));
            }

            try
            {
                var completedTask = await Task.WhenAny(listeners.Append(monitorTask)).ConfigureAwait(false);
                await completedTask.ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (serverToken.IsCancellationRequested)
            {
            }
            catch (ObjectDisposedException) when (serverToken.IsCancellationRequested)
            {
            }
            catch (SocketException) when (serverToken.IsCancellationRequested)
            {
            }
            finally
            {
                serverSource.Cancel();

                _listener?.Stop();

                // Wait for all accept loops to finish.
                try
                {
                    await Task.WhenAll(listeners).ConfigureAwait(false);
                }
                catch
                {
                }

                // A listener restart is not a service shutdown; keep the tray alive for its next connection.
                if (!RestartRequested)
                {
                    await NotifyTrayShutdownAsync().ConfigureAwait(false);
                }

                lock (_trayStreams)
                {
                    // Dispose each tracked tray stream.
                    foreach (var stream in _trayStreams)
                    {
                        stream.Dispose();
                    }

                    _trayStreams.Clear();
                }

                _logger.Log(LogLevel.Info, nameof(HardwareMonitorTcpServer), "Service listener stopped.");

                try
                {
                    await monitorTask.ConfigureAwait(false);
                }
                catch
                {
                    // A polling failure that ended the service is already propagated by the awaited task above.
                }

                Task[] clients;

                lock (_clientTasks)
                {
                    clients = _clientTasks.ToArray();
                }

                try
                {
                    await Task.WhenAll(clients).ConfigureAwait(false);
                }
                catch
                {
                }

                await _historyRecorder.StopAsync().ConfigureAwait(false);

                _serverCancellationTokenSource = null;
            }
        }

        /// <summary>
        /// Rejects changes to TCP access by sessions that lack the local role.
        /// </summary>
        /// <param name="hasLocalRole">Whether the session has the local role.</param>
        /// <param name="currentValue">The current remote-access setting.</param>
        /// <param name="requestedValue">The requested remote-access setting.</param>
        /// <exception cref="UnauthorizedAccessException">A session without the local role requests a setting change.</exception>
        internal static void EnsureRemoteConnectionAccessCanBeChanged(
            bool hasLocalRole,
            bool currentValue,
            bool requestedValue)
        {
            if (!hasLocalRole && requestedValue != currentValue)
            {
                throw new UnauthorizedAccessException("Remote clients cannot change remote connection access.");
            }
        }

        #endregion

        #region Private

        /// <summary>
        /// Dispatches accepted TCP connections within the network connection budget.
        /// </summary>
        /// <param name="serverToken">Cancels the accept loop.</param>
        /// <returns>A task that represents the TCP accept loop.</returns>
        private async Task AcceptTcpClientsAsync(CancellationToken serverToken)
        {
            // Accept TCP clients, start handlers for admitted connections and dispose rejected clients.
            while (!serverToken.IsCancellationRequested)
            {
                var client = await ServiceFrameworkCompatibility.AcceptTcpClientAsync(_listener, serverToken).ConfigureAwait(false);

                var address = (client.Client.RemoteEndPoint as IPEndPoint)?.Address;
                var lease   = CanAcceptConnection(false) ? _connectionLimiter.TryReserve(address) : null;

                if (lease == null)
                {
                    client.Dispose();
                    continue;
                }

                TrackClient(HandleClientAsync(client, client, null, lease, serverToken));
            }
        }

        /// <summary>
        /// Dispatches already OS-authorized IPC connections within a reserved local budget.
        /// </summary>
        /// <param name="serverToken">Cancels the accept loop.</param>
        /// <returns>A task that represents the IPC accept loop.</returns>
        private async Task AcceptLocalClientsAsync(CancellationToken serverToken)
        {
            // Accept IPC streams, start handlers for reserved slots and dispose streams when the budget is full.
            while (!serverToken.IsCancellationRequested)
            {
                var stream = await _localListener.AcceptAsync(serverToken).ConfigureAwait(false);
                var lease = _localConnectionLimiter.TryReserve(IPAddress.Loopback);

                if (lease == null)
                {
                    stream.Dispose();
                    continue;
                }

                TrackClient(HandleClientAsync(stream, null, stream, lease, serverToken));
            }
        }

        /// <summary>
        /// Adds a handler task to the tracked set and removes it when the task completes.
        /// </summary>
        /// <param name="clientTask">The client handler task.</param>
        private void TrackClient(Task clientTask)
        {
            lock (_clientTasks)
            {
                _clientTasks.Add(clientTask);
            }

            _ = clientTask.ContinueWith(task =>
            {
                lock (_clientTasks)
                {
                    _clientTasks.Remove(task);
                }
            }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        }

        /// <summary>
        /// Checks whether IPC or the current TCP configuration permits the connection.
        /// </summary>
        /// <param name="isLocalTransport">Whether the connection came from the OS-authenticated listener.</param>
        /// <returns><see langword="true"/> if the connection is permitted.</returns>
        private bool CanAcceptConnection(bool isLocalTransport)
        {
            if (isLocalTransport)
            {
                return true;
            }

            lock (_configurationLock)
            {
                return _options.AllowRemoteConnections;
            }
        }

        /// <summary>
        /// Sends a stopping notification to connected tray clients.
        /// </summary>
        /// <returns>A task that completes after notifications have been attempted.</returns>
        private async Task NotifyTrayShutdownAsync()
        {
            using var timeout = new CancellationTokenSource(s_trayNotificationTimeout);

            try
            {
                await _trayMessageLock.WaitAsync(timeout.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (timeout.IsCancellationRequested)
            {
                    // Limit the wait for the tray's ready response.
                return;
            }

            try
            {
                Stream[] streams;

                lock (_trayStreams)
                {
                    streams = _trayStreams.ToArray();
                }

                await Task.WhenAll(streams.Select(async stream =>
                {
                    try
                    {
                        await HardwareMonitorProtocolStream.WriteMessageAsync(
                            stream,
                            new ServiceStoppingProtocolMessage(),
                            timeout.Token).ConfigureAwait(false);
                    }
                    catch (Exception ex) when (ex is IOException or ObjectDisposedException or OperationCanceledException)
                    {
                        // Ignore notification failures for disconnected tray streams.
                    }
                })).ConfigureAwait(false);
            }
            finally
            {
                _trayMessageLock.Release();
            }
        }

        /// <summary>
        /// Clamps service settings and initializes missing configuration values.
        /// </summary>
        /// <param name="options">The options that control the operation.</param>
        private static void NormalizeOptions(HardwareMonitorServiceOptions options)
        {
            options.Credentials     ??= new List<HardwareMonitorCredentialOptions>();
            options.Credentials       = options.Credentials
                .Where(credential => credential != null)
                .ToList();

            options.HardwareOptions                 = HardwareMonitorHardwareOptions .CloneOrDefault(options.HardwareOptions);
            options.HardwareCategoryUpdateIntervals = HardwareCategoryUpdateIntervals.CloneOrDefault(options.HardwareCategoryUpdateIntervals);
            options.SensorHistoryRecording        ??= new SensorHistoryRecordingOptions();

            options.SensorWarningRules              = (options.SensorWarningRules ?? new List<SensorWarningRule>())
                .Where(rule => rule != null
                    && !string.IsNullOrWhiteSpace(rule.ID)
                    && !string.IsNullOrWhiteSpace(rule.HardwareID)
                    && !string.IsNullOrWhiteSpace(rule.SensorID)
                    && !double.IsNaN(rule.Threshold)
                    && !double.IsInfinity(rule.Threshold)
                    && Enum.IsDefined(typeof(SensorWarningComparison), rule.Comparison))
                .GroupBy(rule => rule.ID, StringComparer.OrdinalIgnoreCase)
                .Select(group => group.Last().Clone())
                .Take(MaximumSensorWarningRuleCount)
                .ToList();

            if (!Enum.IsDefined(typeof(LogLevel), options.LogLevel))
            {
                options.LogLevel = LogLevel.Error;
            }

            if (options.ServiceUpdateInterval == TimeSpan.Zero)
            {
                options.ServiceUpdateInterval = HardwareMonitorProtocolDefaults.DefaultServiceUpdateInterval;
            }

        }

        /// <summary>
        /// Resolves the TLS certificate path and rejects remote or device paths on Windows.
        /// </summary>
        /// <param name="path">The configured certificate path, relative to the configuration directory or absolute.</param>
        /// <returns>The absolute path to the certificate.</returns>
        /// <exception cref="InvalidOperationException">The path is empty or does not address a local Windows file.</exception>
        private string ResolveServerCertificatePath(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                throw new InvalidOperationException("TLS certificate path is required.");
            }

            var fullPath = Path.GetFullPath(Path.Combine(_configurationDirectory, path.Trim()));

            if (PlatformOperatingSystem.IsWindows()
             && (fullPath.Length < 3
              || fullPath[1] != ':'
              || fullPath[2] != Path.DirectorySeparatorChar
              || fullPath.IndexOf(':', 2) >= 0))
            {
                throw new InvalidOperationException("TLS certificates must use a local file path.");
            }

            return fullPath;
        }

        /// <summary>
        /// Loads the configured certificate on a worker thread when TLS is enabled.
        /// </summary>
        /// <param name="cancellationToken">Cancels queued certificate loading.</param>
        /// <returns>The loaded certificate, or <see langword="null"/> for plaintext transport.</returns>
        private Task<X509Certificate2> LoadServerCertificateAsync(CancellationToken cancellationToken)
        {
            string path;
            string password;

            lock (_configurationLock)
            {
                if (!_options.UseTLS)
                {
                    return Task.FromResult<X509Certificate2>(null);
                }

                path     = ResolveServerCertificatePath(_options.ServerCertificatePath);
                password = _options.ServerCertificatePassword;
            }

            return Task.Run(() =>
            {
                if (PlatformOperatingSystem.IsWindows())
                {
                    EnsureLocalWindowsCertificatePath(path);
                }

                cancellationToken.ThrowIfCancellationRequested();

#if NET9_0_OR_GREATER
                return X509CertificateLoader.LoadPkcs12FromFile(path, password);
#else
#pragma warning disable SYSLIB0057
                return new X509Certificate2(path, password);
#pragma warning restore SYSLIB0057
#endif
            }, cancellationToken);
        }

        /// <summary>
        /// Checks the Windows certificate volume and path components for remote drives and reparse points.
        /// </summary>
        /// <param name="path">The absolute drive path to the certificate.</param>
        /// <exception cref="InvalidOperationException">The volume is not local or a path component is a reparse point.</exception>
        private static void EnsureLocalWindowsCertificatePath(string path)
        {
            var volumeType = new DriveInfo(Path.GetPathRoot(path)).DriveType;

            if (volumeType != DriveType.Fixed
             && volumeType != DriveType.Removable
             && volumeType != DriveType.CDRom
             && volumeType != DriveType.Ram)
            {
                throw new InvalidOperationException("TLS certificates must use a local volume.");
            }

            var components = new Stack<string>();
            var file       = new FileInfo(path);

            components.Push(file.FullName);

            // Collect the ancestors so each component can be checked.
            for (var directory = file.Directory; directory != null; directory = directory.Parent)
            {
                components.Push(directory.FullName);
            }

            // Reject links and junctions from the drive root through the final file.
            while (components.Count != 0)
            {
                if ((File.GetAttributes(components.Pop()) & FileAttributes.ReparsePoint) != 0)
                {
                    throw new InvalidOperationException("TLS certificate paths cannot contain reparse points.");
                }
            }
        }

        /// <summary>
        /// Wraps an accepted TCP connection in TLS when a certificate is supplied.
        /// </summary>
        /// <param name="client">The accepted TCP connection.</param>
        /// <param name="certificate">The server certificate, or <see langword="null"/> for plaintext transport.</param>
        /// <param name="cancellationToken">Cancels transport negotiation.</param>
        /// <returns>The stream used for protocol messages.</returns>
        private static async Task<Stream> CreateAuthenticatedStreamAsync(
            TcpClient client,
            X509Certificate2 certificate,
            CancellationToken cancellationToken)
        {
            var networkStream = client.GetStream();

            if (certificate == null)
            {
                return networkStream;
            }

            var sslStream = new SslStream(networkStream, false);

            try
            {
#if NET5_0_OR_GREATER
                await sslStream.AuthenticateAsServerAsync(
                    new SslServerAuthenticationOptions
                    {
                        ServerCertificate         = certificate,
                        ClientCertificateRequired = false,
                        EnabledSslProtocols       = SslProtocols.Tls12 | SslProtocols.Tls13,
                    },
                    cancellationToken).ConfigureAwait(false);
#else
                await ServiceFrameworkCompatibility.WaitAsync(
                    sslStream.AuthenticateAsServerAsync(
                        certificate,
                        false,
                        SslProtocols.Tls12,
                        true),
                    cancellationToken).ConfigureAwait(false);
#endif

                return sslStream;
            }
            catch
            {
                sslStream.Dispose();

                throw;
            }
        }

        /// <summary>
        /// Builds the capability announcement for an authenticated client.
        /// </summary>
        /// <param name="requestID">The request identifier.</param>
        /// <param name="session">The authenticated client's access context.</param>
        /// <returns>A response describing supported service features.</returns>
        private HelloResultProtocolMessage CreateCapabilitiesResponse(long requestID, ClientSession session)
        {
            return new HelloResultProtocolMessage
            {
                RequestID    = requestID,
                Capabilities = new HardwareMonitorProtocolCapabilities
                {
                    ProtocolVersion                   = HardwareMonitorProtocolDefaults.ProtocolVersion,
                    SupportsDeltaUpdates              = true,
                    SupportsFullSnapshots             = true,
                    SupportsFanControl                = session.HasPermission(HardwareMonitorPermissions.ControlHardware),
                    SupportsHardwareReports           = session.HasPermission(HardwareMonitorPermissions.ReadHardwareReports),
                    SupportsRecordedSensorHistory     = session.HasPermission(HardwareMonitorPermissions.ReadMonitoringData),
                    SupportsServiceProcessCpuSampling = session.HasPermission(HardwareMonitorPermissions.ReadMonitoringData),
                    RemoteUpdateProtocolVersion       = HardwareMonitorProtocolDefaults.RemoteUpdateProtocolVersion,
                    SupportsRemoteUpdates             = session.HasPermission(HardwareMonitorPermissions.ManageApplicationUpdates)
                                                      && (_options.InfluencePolicy & HardwareMonitorServiceInfluencePolicy.ManageApplicationUpdates) != 0,
                    SupportsRepair                    = session.HasPermission(HardwareMonitorPermissions.ManageApplicationUpdates)
                                                      && (_options.InfluencePolicy & HardwareMonitorServiceInfluencePolicy.ManageApplicationUpdates) != 0,
                    SupportsTLS                       = _options.UseTLS,
                    RequiresAuthentication            = true,
                    ServiceIsElevated                 = ProcessPrivilege.IsElevated,
                    ServiceProcessID                  = ServiceFrameworkCompatibility.ProcessID,
                    ServiceMachineName                = Environment.MachineName,
                    ServiceOperatingSystem            = OperatingSystemDescriptionProvider.GetDescription(),
                    ServiceVersion                    = Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? string.Empty,
                    AccessRole                        = session.Role,
                    Permissions                       = session.Permissions,
                    ServiceUpdateInterval             = _options.ServiceUpdateInterval,
                    HardwareCategoryUpdateIntervals   = HardwareCategoryUpdateIntervals.CloneOrDefault(_options.HardwareCategoryUpdateIntervals),
                    BackendID                         = _service.ID,
                    UpdateWithoutSubscribers          = _options.UpdateWithoutSubscribers,
                    KeepServiceRunningOnExit          = _options.KeepServiceRunningOnExit,
                    StartWithOperatingSystem          = _options.StartWithOperatingSystem,
                    ServiceStartupPriority            = _startupRegistration is IHardwareMonitorServiceStartupPriorityRegistration
                        ? _options.ServiceStartupPriority
                        : null,
                    InfluencePolicy                   = _options.InfluencePolicy,
                },
            };
        }

        /// <summary>
        /// Builds a protocol error response for a client request.
        /// </summary>
        /// <param name="requestID">The request identifier.</param>
        /// <param name="message">The error description for the client.</param>
        /// <returns>A protocol error response.</returns>
        private static ErrorProtocolMessage CreateErrorResponse(long requestID, string message)
        {
            return new ErrorProtocolMessage
            {
                RequestID    = requestID,
                ErrorMessage = message ?? string.Empty,
            };
        }

        /// <summary>
        /// Builds a protocol result response for a client request.
        /// </summary>
        /// <param name="requestID">The request identifier.</param>
        /// <param name="result">The command outcome to send to the client.</param>
        /// <returns>A response containing the request identifier and operation result.</returns>
        private static CommandResultProtocolMessage CreateResultResponse(
            long requestID,
            HardwareMonitorCommandResult result = null)
        {
            return new CommandResultProtocolMessage
            {
                RequestID = requestID,
                Result    = result ?? HardwareMonitorCommandResult.Successful(),
            };
        }

        /// <summary>
        /// Builds a response containing remote update progress.
        /// </summary>
        /// <param name="requestID">The request identifier.</param>
        /// <param name="status">The current remote update state.</param>
        /// <returns>A response containing update progress.</returns>
        private static RemoteUpdateStatusProtocolMessage CreateRemoteUpdateStatusResponse(
            long requestID,
            RemoteUpdateStatus status)
        {
            return new RemoteUpdateStatusProtocolMessage
            {
                RequestID          = requestID,
                RemoteUpdateStatus = status ?? new RemoteUpdateStatus(),
            };
        }

        /// <summary>
        /// Authenticates a reserved client connection and processes its protocol requests.
        /// </summary>
        /// <param name="transport">The connection closed on cancellation.</param>
        /// <param name="client">The accepted TCP client, or null for IPC.</param>
        /// <param name="localStream">The OS-authorized IPC stream, or null for TCP.</param>
        /// <param name="connectionLease">The reserved connection and authentication budget.</param>
        /// <param name="serverToken">Stops request handling during service shutdown.</param>
        /// <returns>A task that completes after the connection closes and all reserved budgets are released.</returns>
        private async Task HandleClientAsync(
            IDisposable transport,
            TcpClient client,
            Stream localStream,
            ClientConnectionLimiter.Lease connectionLease,
            CancellationToken serverToken)
        {
            ClientSession session    = null;
            Stream        trayStream = null;

            try
            {
                using (transport)
                {
                    using (var authenticationSource = CancellationTokenSource.CreateLinkedTokenSource(serverToken))
                    {
                        authenticationSource.CancelAfter(s_authenticationTimeout);

                        using var authenticationRegistration = authenticationSource.Token.Register(() => transport.Dispose());
                        using var shutdownRegistration       = serverToken.Register(() => transport.Dispose());

                        using var certificate = localStream == null
                            ? await LoadServerCertificateAsync(authenticationSource.Token).ConfigureAwait(false)
                            : null;

                        if (!CanAcceptConnection(localStream != null))
                        {
                            return;
                        }

                        using Stream stream = localStream ?? await CreateAuthenticatedStreamAsync(
                            client, certificate, authenticationSource.Token).ConfigureAwait(false);

                        var hello = await HardwareMonitorProtocolStream.ReadMessageAsync(
                            stream,
                            authenticationSource.Token,
                            MaximumHelloMessageSize).ConfigureAwait(false);

                        if (hello.Kind == HardwareMonitorProtocolMessageKind.TrayHello)
                        {
                            if (localStream == null)
                            {
                                await HardwareMonitorProtocolStream.WriteMessageAsync(
                                    stream,
                                    CreateErrorResponse(hello.RequestID, "Tray status requires the local service endpoint."),
                                    serverToken).ConfigureAwait(false);

                                return;
                            }

                            authenticationSource.CancelAfter(Timeout.Infinite);
                            authenticationRegistration.Dispose();

                            shutdownRegistration.Dispose();
                            connectionLease.CompleteAuthentication();

                            await _trayMessageLock.WaitAsync(serverToken).ConfigureAwait(false);

                            try
                            {
                                lock (_trayStreams)
                                {
                                    if (serverToken.IsCancellationRequested || _trayStreams.Count >= MaximumTrayConnections)
                                    {
                                        return;
                                    }

                                    _trayStreams.Add(stream);
                                    trayStream = stream;
                                }

                                using var readyTimeout = new CancellationTokenSource(s_authenticationTimeout);

                                await HardwareMonitorProtocolStream.WriteMessageAsync(
                                    stream,
                                    new TrayReadyProtocolMessage
                                    {
                                        RequestID = hello.RequestID,
                                    },
                                    readyTimeout.Token).ConfigureAwait(false);
                            }
                            finally
                            {
                                _trayMessageLock.Release();
                            }

                            // The tray sends no commands. Reading detects its departure while preserving the connection
                            // until the service sends ServiceStopping or closes the stream.
                            await HardwareMonitorProtocolStream.ReadMessageAsync(
                                stream,
                                CancellationToken.None,
                                MaximumHelloMessageSize).ConfigureAwait(false);

                            return;
                        }

                        if (hello.Kind != HardwareMonitorProtocolMessageKind.Hello)
                        {
                            await HardwareMonitorProtocolStream.WriteMessageAsync(
                                stream,
                                CreateErrorResponse(hello.RequestID, "Hello is required."),
                                serverToken).ConfigureAwait(false);

                            return;
                        }

                        session = TryCreateClientSession(
                            stream, hello.ToMessage<HelloProtocolMessage>().AuthenticationToken,
                            localStream != null, connectionLease, serverToken);

                        if (session == null)
                        {
                            AuditAuthentication(false, HardwareMonitorAccessRole.None, string.Empty);

                            await HardwareMonitorProtocolStream.WriteMessageAsync(
                                stream,
                                CreateErrorResponse(hello.RequestID, "Authentication failed."),
                                serverToken).ConfigureAwait(false);

                            return;
                        }

                        authenticationSource.CancelAfter(Timeout.Infinite);
                        authenticationRegistration.Dispose();

                        var sessionToken = session.Token;

                        using var sessionRegistration = sessionToken.Register(() => transport.Dispose());
                        AuditAuthentication(true, session.Role, session.CredentialID);

                        await session.WriteAsync(CreateCapabilitiesResponse(hello.RequestID, session), sessionToken).ConfigureAwait(false);

                        var pushTask = RunClientPushLoopAsync(session, sessionToken);

                        try
                        {
                            // Read and dispatch requests for the current session.
                            while (IsSessionCurrent(session))
                            {
                                // Set a request-read timeout for unsubscribed sessions.
                                using var idleSource = session.IsSubscribed
                                    ? null
                                    : CancellationTokenSource.CreateLinkedTokenSource(sessionToken);

                                idleSource?.CancelAfter(s_clientIdleTimeout);
                                using var idleRegistration = idleSource?.Token.Register(() => transport.Dispose());

                                var request = await HardwareMonitorProtocolStream.ReadMessageAsync(
                                    stream,
                                    idleSource?.Token ?? sessionToken,
                                    MaximumClientRequestSize).ConfigureAwait(false);

                                idleSource?.CancelAfter(Timeout.Infinite);
                                idleRegistration?.Dispose();

                                if (!IsSessionCurrent(session))
                                {
                                    break;
                                }

                                HardwareMonitorProtocolMessage response;

                                try
                                {
                                    response = await HandleRequestAsync(request, session, sessionToken).ConfigureAwait(false);
                                }
                                catch (OperationCanceledException) when (sessionToken.IsCancellationRequested)
                                {
                                    throw;
                                }
                                catch (Exception ex)
                                {
                                    if (ex is not UnauthorizedAccessException)
                                    {
                                        Audit(session, request.Kind.ToString(), false);
                                    }

                                    _logger.Log(
                                        LogLevel.Error,
                                        "Protocol",
                                        $"Request '{request.Kind}' failed for role '{session.Role}'.",
                                        ex);

                                    response = CreateErrorResponse(request.RequestID, ex.GetBaseException().Message);
                                }

                                if (response != null)
                                {
                                    await session.WriteAsync(response, sessionToken).ConfigureAwait(false);
                                }

                                if ((request.Kind is HardwareMonitorProtocolMessageKind.ShutdownService
                                    or HardwareMonitorProtocolMessageKind.RestartService)
                                 && response is CommandResultProtocolMessage { Result: { IsSuccess: true } })
                                {
                                    lock (_configurationLock)
                                    {
                                        if (IsSessionCurrent(session))
                                        {
                                            RestartRequested = request.Kind == HardwareMonitorProtocolMessageKind.RestartService;
                                            RequestShutdown();
                                        }
                                    }

                                    break;
                                }
                            }
                        }
                        finally
                        {
                            session.Dispose();

                            try
                            {
                                await pushTask.ConfigureAwait(false);
                            }
                            catch
                            {
                            }
                        }
                    }
                }
            }
            catch (IOException) when (!serverToken.IsCancellationRequested)
            {
            }
            catch (SocketException) when (!serverToken.IsCancellationRequested)
            {
            }
            catch (OperationCanceledException) when (serverToken.IsCancellationRequested)
            {
            }
            catch (ObjectDisposedException) when (serverToken.IsCancellationRequested)
            {
            }
            catch (OperationCanceledException)
            {
                // Authentication timed out or the session was invalidated.
            }
            catch (Exception ex) when (!serverToken.IsCancellationRequested)
            {
                _logger.Log(LogLevel.Error, "Client", "A hardware monitor client session failed.", ex);
            }
            finally
            {
                connectionLease.Dispose();

                if (trayStream != null)
                {
                    lock (_trayStreams)
                    {
                        _trayStreams.Remove(trayStream);
                    }
                }

                if (session != null)
                {
                    lock (_clients)
                    {
                        _clients.Remove(session);
                    }

                    session.Dispose();
                }
            }
        }

        /// <summary>
        /// Authorizes and executes a client protocol request.
        /// </summary>
        /// <param name="request">The incoming protocol request.</param>
        /// <param name="session">The authenticated client's access context.</param>
        /// <param name="cancellationToken">Cancels request processing.</param>
        /// <returns>The response to send to the client.</returns>
        /// <exception cref="InvalidOperationException">
        /// Thrown when the object is not in a state that permits this operation.
        /// </exception>
        private async Task<HardwareMonitorProtocolMessage> HandleRequestAsync(
            HardwareMonitorProtocolMessage request,
            ClientSession session,
            CancellationToken cancellationToken)
        {
            switch (request.Kind)
            {
                case HardwareMonitorProtocolMessageKind.Ping:
                {
                    RequirePermission(session, HardwareMonitorPermissions.ReadMonitoringData);

                    return new PongProtocolMessage
                    {
                        RequestID = request.RequestID,
                    };
                }
                case HardwareMonitorProtocolMessageKind.GetServiceProcessCpuSample:
                {
                    RequirePermission(session, HardwareMonitorPermissions.ReadMonitoringData);

                    using var process = Process.GetCurrentProcess();

                    // The process CPU total is cumulative. Timestamp the sample with the service clock.
                    var sample = new HardwareMonitorProcessCpuSample
                    {
                        TotalProcessorTimeTicks = process.TotalProcessorTime.Ticks,
                        ElapsedTimeTicks        = _processCpuSamplingClock.Elapsed.Ticks,
                        ProcessorCount          = Environment.ProcessorCount,
                    };

                    return new ServiceProcessCpuSampleProtocolMessage
                    {
                        RequestID = request.RequestID,
                        Sample    = sample,
                    };
                }
                case HardwareMonitorProtocolMessageKind.SubscribeUpdates:
                case HardwareMonitorProtocolMessageKind.UpdateSubscription:
                {
                    RequirePermission(session, HardwareMonitorPermissions.ReadMonitoringData);
                    RequirePermission(session, HardwareMonitorPermissions.ConfigureDeliveryInterval);

                    var subscriptionRequest = request.ToMessage<SubscriptionProtocolMessage>();
                    var requestedDeliveryInterval = subscriptionRequest.DeliveryInterval ?? GetMinimumPollingInterval();

                    session.SetDeliveryInterval(
                        requestedDeliveryInterval,
                        NormalizeDeliveryInterval(requestedDeliveryInterval));

                    session.UpdateMode = Enum.IsDefined(typeof(HardwareMonitorUpdateMode), subscriptionRequest.UpdateMode)
                        ? subscriptionRequest.UpdateMode
                        : HardwareMonitorUpdateMode.Delta;

                    session.IsSubscribed = true;

                    var currentSnapshot = _service.CurrentSnapshot;

                    session.Publish(currentSnapshot);
                    session.RequestImmediateDelivery(currentSnapshot);

                    SignalMonitoringLoop();

                    return CreateResultResponse(request.RequestID);
                }
                case HardwareMonitorProtocolMessageKind.GetHardwareReport:
                {
                    RequirePermission(session, HardwareMonitorPermissions.ReadHardwareReports);

                    var reportRequest = request.ToMessage<GetHardwareReportProtocolMessage>();
                    var reportOptions = reportRequest.Options
                            ?? new HardwareMonitorReportOptions { ReportKind = reportRequest.ReportKind };

                    reportOptions.Validate();

                    var report = await _service
                        .GetHardwareReportAsync(reportOptions, cancellationToken)
                        .ConfigureAwait(false);

                    var reportResponse = new HardwareReportProtocolMessage
                    {
                        RequestID        = request.RequestID,
                        ReportKind       = report.ReportKind,
                        ReportText       = report.ReportText,
                        SelectionApplied = true,
                        Snapshot         = report.Snapshot,
                    };

                    Audit(session, $"{request.Kind}:{reportOptions.ReportKind}", true);

                    return reportResponse;
                }
                case HardwareMonitorProtocolMessageKind.GetRecordedSensorHistory:
                {
                    RequirePermission(session, HardwareMonitorPermissions.ReadMonitoringData);

                    var historyRequest = request.ToMessage<GetRecordedSensorHistoryProtocolMessage>();

                    if (string.IsNullOrWhiteSpace(historyRequest.HardwareID)
                     || historyRequest.HardwareID.Length > HardwareMonitorProtocolDefaults.MaximumRecordedHistoryIdentifierLength
                     || string.IsNullOrWhiteSpace(historyRequest.SensorID)
                     || historyRequest.SensorID.Length > HardwareMonitorProtocolDefaults.MaximumRecordedHistoryIdentifierLength
                     || historyRequest.HistoryStartUtc.Kind != DateTimeKind.Utc
                     || historyRequest.HistoryEndUtc.Kind != DateTimeKind.Utc
                     || historyRequest.HistoryEndUtc < historyRequest.HistoryStartUtc
                     || historyRequest.HistoryMaximumSamples < HardwareMonitorProtocolDefaults.MinimumRecordedHistorySamples
                     || historyRequest.HistoryMaximumSamples > HardwareMonitorProtocolDefaults.MaximumRecordedHistorySamples)
                    {
                        throw new InvalidOperationException("Recorded sensor-history query is invalid.");
                    }

                    var samples = await _historyRecorder.ReadAsync(
                        historyRequest.HardwareID,
                        historyRequest.SensorID,
                        historyRequest.HistoryStartUtc,
                        historyRequest.HistoryEndUtc,
                        historyRequest.HistoryMaximumSamples,
                        cancellationToken).ConfigureAwait(false);

                    return new RecordedSensorHistoryProtocolMessage
                    {
                        RequestID       = request.RequestID,
                        RecordedHistory = samples.Select(sample => new SensorHistoryPoint
                        {
                            TimestampUtc = sample.TimestampUtc,
                            Value        = sample.Value,
                        }).ToArray(),
                    };
                }
                case HardwareMonitorProtocolMessageKind.GetSensorWarningRules:
                {
                    lock (_configurationLock)
                    {
                        RequirePermission(session, HardwareMonitorPermissions.ReadMonitoringData);

                        return new SensorWarningRulesProtocolMessage
                        {
                            RequestID                  = request.RequestID,
                            SensorWarningRules         = _options.SensorWarningRules.Select(rule => rule.Clone()).ToArray(),
                            ActiveSensorWarningRuleIDs = _warningEvaluator.GetActiveRuleIDs(),
                        };
                    }
                }
                case HardwareMonitorProtocolMessageKind.UpsertSensorWarningRule:
                {
                    var rule = request.ToMessage<UpsertSensorWarningRuleProtocolMessage>().SensorWarningRule;

                    lock (_configurationLock)
                    {
                        RequirePermission(session, HardwareMonitorPermissions.ManageServiceConfiguration);
                        RequireInfluence(session, HardwareMonitorServiceInfluencePolicy.ChangeServiceConfiguration);

                        ValidateSensorWarningRule(rule);

                        var index = _options.SensorWarningRules.FindIndex(item =>
                            string.Equals(item.ID, rule.ID, StringComparison.OrdinalIgnoreCase));

                        if (index < 0)
                        {
                            if (_options.SensorWarningRules.Count >= MaximumSensorWarningRuleCount)
                            {
                                throw new InvalidOperationException("The sensor warning rule limit has been reached.");
                            }

                            _options.SensorWarningRules.Add(rule.Clone());
                        }
                        else
                        {
                            _options.SensorWarningRules[index] = rule.Clone();
                        }

                        _warningEvaluator.SetRules(_options.SensorWarningRules);
                        SaveOptions();
                    }

                    Audit(session, $"{request.Kind}:{rule.ID}", true);

                    return CreateResultResponse(request.RequestID);
                }
                case HardwareMonitorProtocolMessageKind.RemoveSensorWarningRule:
                {
                    var ruleID = request.ToMessage<RemoveSensorWarningRuleProtocolMessage>().SensorWarningRuleIDToRemove;

                    lock (_configurationLock)
                    {
                        RequirePermission(session, HardwareMonitorPermissions.ManageServiceConfiguration);
                        RequireInfluence(session, HardwareMonitorServiceInfluencePolicy.ChangeServiceConfiguration);

                        if (string.IsNullOrWhiteSpace(ruleID))
                        {
                            throw new InvalidOperationException("Sensor warning rule ID is required.");
                        }

                        _options.SensorWarningRules.RemoveAll(rule =>
                            string.Equals(rule.ID, ruleID, StringComparison.OrdinalIgnoreCase));

                        _warningEvaluator.SetRules(_options.SensorWarningRules);
                        SaveOptions();
                    }

                    Audit(session, $"{request.Kind}:{ruleID}", true);

                    return CreateResultResponse(request.RequestID);
                }
                case HardwareMonitorProtocolMessageKind.GetACPITableSnapshot:
                {
                    RequirePermission(session, HardwareMonitorPermissions.ReadHardwareReports);

                    var snapshot = await _service.GetACPITablesAsync(cancellationToken).ConfigureAwait(false);

                    if (snapshot?.Tables == null || snapshot.Issues == null
                     || snapshot.Tables.Sum(table => (long)(table?.Data?.Length ?? 0)) > HardwareMonitorProtocolDefaults.MaximumACPISnapshotBytes
                     || snapshot.Tables.Any(table => table == null || table.Data == null || table.Data.Length != table.Length))
                    {
                        throw new InvalidDataException("The ACPI table snapshot is invalid or exceeds the service limit.");
                    }

                    session.ACPITables     = snapshot;
                    session.ACPISnapshotID = Guid.NewGuid().ToString("D");

                    Audit(session, nameof(HardwareMonitorProtocolMessageKind.GetACPITableSnapshot), true);

                    return new ACPITableSnapshotProtocolMessage
                    {
                        RequestID      = request.RequestID,
                        ACPISnapshotID = session.ACPISnapshotID,
                        ACPITables     = new ACPITableSnapshot
                        {
                            Tables = snapshot.Tables.Select(table => new ACPITableSnapshotEntry
                            {
                                Name      = table.Name,
                                Signature = table.Signature,
                                Length    = table.Length,
                            }).ToArray(),
                            Issues = snapshot.Issues,
                        },
                    };
                }
                case HardwareMonitorProtocolMessageKind.GetACPITableChunk:
                {
                    RequirePermission(session, HardwareMonitorPermissions.ReadHardwareReports);

                    var chunkRequest = request.ToMessage<GetACPITableChunkProtocolMessage>();
                    var snapshot = session.ACPITables;

                    if (snapshot == null
                     || chunkRequest.ACPISnapshotID != session.ACPISnapshotID
                     || chunkRequest.ACPITableIndex < 0
                     || chunkRequest.ACPITableIndex >= snapshot.Tables.Length)
                    {
                        throw new InvalidDataException("The ACPI table snapshot is unavailable.");
                    }

                    var data = snapshot.Tables[chunkRequest.ACPITableIndex].Data;

                    if (chunkRequest.ACPITableOffset < 0 || chunkRequest.ACPITableOffset >= data.Length)
                    {
                        throw new InvalidDataException("The ACPI table chunk offset is invalid.");
                    }

                    var count = Math.Min(HardwareMonitorProtocolDefaults.ACPITableChunkSize, data.Length - chunkRequest.ACPITableOffset);
                    var bytes = new byte[count];

                    var snapshotID = session.ACPISnapshotID;

                    Array.Copy(data, chunkRequest.ACPITableOffset, bytes, 0, count);

                    // Release the cached snapshot when returning the end of its last table.
                    if (chunkRequest.ACPITableIndex == snapshot.Tables.Length - 1
                     && chunkRequest.ACPITableOffset + count == data.Length)
                    {
                        session.ACPITables     = null;
                        session.ACPISnapshotID = string.Empty;
                    }

                    return new ACPITableChunkProtocolMessage
                    {
                        RequestID        = request.RequestID,
                        ACPISnapshotID   = snapshotID,
                        ACPITableIndex   = chunkRequest.ACPITableIndex,
                        ACPITableOffset  = chunkRequest.ACPITableOffset,
                        ACPITableBytes   = bytes,
                    };
                }
                case HardwareMonitorProtocolMessageKind.SetAutomaticFanControl:
                {
                    RequirePermission(session, HardwareMonitorPermissions.ControlHardware);

                    var fanRequest = request.ToMessage<FanControlProtocolMessage>();
                    var automaticResult = await _service.TrySetAutomaticFanControlAsync(
                        fanRequest.HardwareID, fanRequest.ControlID, cancellationToken).ConfigureAwait(false);

                    Audit(session, "SetAutomaticFanControl", automaticResult.IsSuccess);

                    return CreateResultResponse(request.RequestID, automaticResult);
                }
                case HardwareMonitorProtocolMessageKind.SetManualFanDutyPercent:
                {
                    RequirePermission(session, HardwareMonitorPermissions.ControlHardware);

                    var fanRequest = request.ToMessage<SetManualFanDutyPercentProtocolMessage>();
                    var manualResult = await _service.TrySetManualFanDutyPercentAsync(
                            fanRequest.HardwareID,
                            fanRequest.ControlID,
                            fanRequest.DutyPercent,
                            cancellationToken).ConfigureAwait(false);

                    Audit(session, $"{request.Kind}", manualResult.IsSuccess);

                    return CreateResultResponse(request.RequestID, manualResult);
                }
                case HardwareMonitorProtocolMessageKind.SetServiceUpdateInterval:
                {
                    lock (_configurationLock)
                    {
                        RequirePermission(session, HardwareMonitorPermissions.ConfigureServiceUpdate);
                        RequireInfluence(session, HardwareMonitorServiceInfluencePolicy.ChangeUpdateInterval);

                        SetServiceUpdateInterval(
                            request.ToMessage<SetServiceUpdateIntervalProtocolMessage>().ServiceUpdateInterval
                                ?? throw new InvalidOperationException("Service update interval is required."));
                        SaveOptions();
                    }

                    Audit(session, $"{request.Kind}", true);

                    return CreateResultResponse(request.RequestID);
                }
                case HardwareMonitorProtocolMessageKind.SetHardwareCategoryUpdateIntervals:
                {
                    lock (_configurationLock)
                    {
                        RequirePermission(session, HardwareMonitorPermissions.ConfigureServiceUpdate);
                        RequireInfluence(session, HardwareMonitorServiceInfluencePolicy.ChangeUpdateInterval);

                        SetHardwareCategoryUpdateIntervals(
                            request.ToMessage<SetHardwareCategoryUpdateIntervalsProtocolMessage>().HardwareCategoryUpdateIntervals
                                ?? throw new InvalidOperationException("Hardware-category update intervals are required."));
                        SaveOptions();
                    }

                    Audit(session, $"{request.Kind}", true);

                    return CreateResultResponse(request.RequestID);
                }
                case HardwareMonitorProtocolMessageKind.UpdateHardwareMonitoring:
                {
                    lock (_configurationLock)
                    {
                        RequirePermission(session, HardwareMonitorPermissions.ConfigureHardwareMonitoring);
                        RequireInfluence(session, HardwareMonitorServiceInfluencePolicy.ChangeHardwareMonitoring);

                        ApplyHardwareMonitoringOptions(
                            request.ToMessage<UpdateHardwareMonitoringProtocolMessage>().SubscriptionOptions);
                        SaveOptions();
                    }

                    Audit(session, $"{request.Kind}", true);

                    return CreateResultResponse(request.RequestID);
                }
                case HardwareMonitorProtocolMessageKind.GetServiceConfiguration:
                {
                    // Snapshot the service configuration under the same lock used by mutation commands.
                    lock (_configurationLock)
                    {
                        RequirePermission(session, HardwareMonitorPermissions.ManageServiceConfiguration);
                        Audit(session, $"{request.Kind}", true);

                        return new ServiceConfigurationProtocolMessage
                        {
                            RequestID            = request.RequestID,
                            ServiceConfiguration = CreateServiceConfiguration(false),
                            CredentialInfos      = CreateCredentialInfos(_options.Credentials),
                        };
                    }
                }
                case HardwareMonitorProtocolMessageKind.UpdateServiceConfiguration:
                {
                    lock (_configurationLock)
                    {
                        RequirePermission(session, HardwareMonitorPermissions.ManageServiceConfiguration);
                        RequireInfluence(session, HardwareMonitorServiceInfluencePolicy.ChangeServiceConfiguration);

                        ApplyServiceConfiguration(
                            request.ToMessage<UpdateServiceConfigurationProtocolMessage>().ServiceConfiguration,
                            session);

                        SaveOptions();
                    }

                    Audit(session, $"{request.Kind}", true);

                    return CreateResultResponse(request.RequestID);
                }
                case HardwareMonitorProtocolMessageKind.UpdateCredentials:
                {
                    lock (_configurationLock)
                    {
                        RequirePermission(session, HardwareMonitorPermissions.ManageCredentials);
                        RequireInfluence(session, HardwareMonitorServiceInfluencePolicy.ChangeCredentials);

                        var credentials = NormalizeCredentials(
                            request.ToMessage<UpdateCredentialsProtocolMessage>().CredentialUpdates);

                        CommitCredentials(credentials, session);
                    }

                    Audit(session, $"{request.Kind}", true);

                    return CreateResultResponse(request.RequestID);
                }
                case HardwareMonitorProtocolMessageKind.UpdateServiceConfigurationAndCredentials:
                {
                    var configurationRequest =
                        request.ToMessage<UpdateServiceConfigurationAndCredentialsProtocolMessage>();

                    lock (_configurationLock)
                    {
                        RequirePermission(session, HardwareMonitorPermissions.ManageServiceConfiguration);
                        RequirePermission(session, HardwareMonitorPermissions.ManageCredentials);

                        RequireInfluence(session, HardwareMonitorServiceInfluencePolicy.ChangeServiceConfiguration);
                        RequireInfluence(session, HardwareMonitorServiceInfluencePolicy.ChangeCredentials);

                        var credentials = NormalizeCredentials(configurationRequest.CredentialUpdates);

                        ApplyServiceConfiguration(configurationRequest.ServiceConfiguration, session);
                        CommitCredentials(credentials, session);
                    }

                    Audit(session, $"{request.Kind}", true);

                    return CreateResultResponse(request.RequestID);
                }
                case HardwareMonitorProtocolMessageKind.RestartService:
                {
                    RequirePermission(session, HardwareMonitorPermissions.RestartService);
                    RequireInfluence(session, HardwareMonitorServiceInfluencePolicy.Restart);

                    Audit(session, $"{request.Kind}", true);

                    return CreateResultResponse(
                        request.RequestID,
                        HardwareMonitorCommandResult.Successful("Service restart requested."));
                }
                case HardwareMonitorProtocolMessageKind.ShutdownService:
                {
                    RequirePermission(session, HardwareMonitorPermissions.ShutdownService);
                    RequireInfluence(session, HardwareMonitorServiceInfluencePolicy.Shutdown);

                    Audit(session, $"{request.Kind}", true);

                    return CreateResultResponse(
                        request.RequestID,
                        HardwareMonitorCommandResult.Successful("Service shutdown requested."));
                }
                case HardwareMonitorProtocolMessageKind.CheckRemoteUpdate:
                {
                    RequirePermission(session, HardwareMonitorPermissions.ManageApplicationUpdates);
                    RequireInfluence(session, HardwareMonitorServiceInfluencePolicy.ManageApplicationUpdates);

                    var status = await _remoteUpdateCoordinator
                        .CheckAsync(request.ToMessage<CheckRemoteUpdateProtocolMessage>().RemoteUpdateRequest, cancellationToken)
                        .ConfigureAwait(false);

                    Audit(session, $"{request.Kind}", status.State != RemoteUpdateJobState.Failed);

                    return CreateRemoteUpdateStatusResponse(request.RequestID, status);
                }
                case HardwareMonitorProtocolMessageKind.StartRemoteUpdate:
                {
                    RequirePermission(session, HardwareMonitorPermissions.ManageApplicationUpdates);
                    RequireInfluence(session, HardwareMonitorServiceInfluencePolicy.ManageApplicationUpdates);

                    var status = await _remoteUpdateCoordinator
                        .StartOrGetCurrentAsync(request.ToMessage<StartRemoteUpdateProtocolMessage>().RemoteUpdateRequest, cancellationToken)
                        .ConfigureAwait(false);

                    Audit(session, $"{request.Kind}", status.State != RemoteUpdateJobState.Failed);

                    return CreateRemoteUpdateStatusResponse(request.RequestID, status);
                }
                case HardwareMonitorProtocolMessageKind.GetRemoteUpdateStatus:
                {
                    RequirePermission(session, HardwareMonitorPermissions.ManageApplicationUpdates);
                    RequireInfluence(session, HardwareMonitorServiceInfluencePolicy.ManageApplicationUpdates);

                    return CreateRemoteUpdateStatusResponse(request.RequestID, _remoteUpdateCoordinator.CurrentStatus);
                }
                case HardwareMonitorProtocolMessageKind.CancelRemoteUpdate:
                {
                    RequirePermission(session, HardwareMonitorPermissions.ManageApplicationUpdates);
                    RequireInfluence(session, HardwareMonitorServiceInfluencePolicy.ManageApplicationUpdates);

                    var status = await _remoteUpdateCoordinator
                        .CancelAsync(request.ToMessage<CancelRemoteUpdateProtocolMessage>().RemoteUpdateRequest?.JobID,
                            cancellationToken)
                        .ConfigureAwait(false);

                    Audit(session, $"{request.Kind}", status.State == RemoteUpdateJobState.Canceled);

                    return CreateRemoteUpdateStatusResponse(request.RequestID, status);
                }
                default:
                    return CreateErrorResponse(request.RequestID, "Unknown request.");
            }
        }

        /// <summary>
        /// Pushes hardware updates and disconnects the session if delivery fails.
        /// </summary>
        /// <param name="session">The subscribed client session.</param>
        /// <param name="cancellationToken">Stops delivery when the client session closes.</param>
        /// <returns>A task that completes when delivery ends.</returns>
        private async Task RunClientPushLoopAsync(ClientSession session, CancellationToken cancellationToken)
        {
            try
            {
                await PushClientUpdatesAsync(session, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                if (!cancellationToken.IsCancellationRequested)
                {
                    // Cancel command processing for the session whose update delivery failed.
                    session.Disconnect();

                    _logger.Log(LogLevel.Error, "Client", "Hardware update delivery failed.", ex);
                }
            }
        }

        /// <summary>
        /// Sends the latest queued hardware snapshot at each client delivery interval.
        /// </summary>
        /// <param name="session">The subscribed client session.</param>
        /// <param name="cancellationToken">Stops delivery when the client session closes.</param>
        /// <returns>A task that completes when delivery ends.</returns>
        private async Task PushClientUpdatesAsync(ClientSession session, CancellationToken cancellationToken)
        {
            // Read queued snapshots and send the newest one to the subscribed client.
            while (IsSessionCurrent(session)
                && await session.Updates.Reader.WaitToReadAsync(cancellationToken).ConfigureAwait(false))
            {
                HardwareMonitorSnapshot snapshot = null;

                // Drain queued snapshots and keep the latest one.
                while (session.Updates.Reader.TryRead(out var latest))
                {
                    snapshot = latest;
                }

                if (snapshot == null || !session.IsSubscribed)
                {
                    continue;
                }

                var delay = session.GetRemainingDeliveryDelay();

                if (delay > TimeSpan.Zero)
                {
                    await session.WaitForDeliveryDelayAsync(delay).ConfigureAwait(false);

                    // Replace the pending snapshot with the latest snapshot queued during the delay.
                    while (session.Updates.Reader.TryRead(out var latest))
                    {
                        snapshot = latest;
                    }
                }

                if (!IsSessionCurrent(session))
                {
                    return;
                }

                await session.WriteAsync(CreateHardwareUpdate(session, snapshot), cancellationToken).ConfigureAwait(false);

                session.MarkDelivered(snapshot);
            }
        }

        /// <summary>
        /// Runs hardware polling and publishes snapshots to subscribed clients.
        /// </summary>
        /// <param name="cancellationToken">Stops hardware polling.</param>
        /// <returns>A task that completes when polling stops.</returns>
        private async Task RunMonitoringLoopAsync(CancellationToken cancellationToken)
        {
            await _pollingCoordinator.RunAsync(cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Builds a full or delta hardware update for a subscribed client.
        /// </summary>
        /// <param name="session">The client's last delivered snapshot and update mode.</param>
        /// <param name="current">The latest complete hardware snapshot.</param>
        /// <returns>The protocol update to deliver.</returns>
        private HardwareUpdateProtocolMessage CreateHardwareUpdate(ClientSession session, HardwareMonitorSnapshot current)
        {
            var message = new HardwareUpdateProtocolMessage
            {
                ServiceUpdateInterval           = _options.ServiceUpdateInterval,
                HardwareCategoryUpdateIntervals = HardwareCategoryUpdateIntervals.CloneOrDefault(_options.HardwareCategoryUpdateIntervals),
                ActiveSensorWarningRuleIDs      = _warningEvaluator.GetActiveRuleIDs(),
            };

            if (session.UpdateMode == HardwareMonitorUpdateMode.Delta
             && TryGetDelta(session.LastSentSnapshot, current, out var delta))
            {
                // Deliver deltas when topology and immutable metadata match the client's previous snapshot.
                message.Delta = delta;
                _service.RecordHardwareUpdateDelivery(true);
            }
            else
            {
                // Initial delivery, explicit full mode and topology changes all re-establish a complete client baseline.
                message.Snapshot = current;

                string fullSnapshotReason;

                if (session.UpdateMode == HardwareMonitorUpdateMode.FullSnapshot)
                {
                    fullSnapshotReason = "RequestedFullSnapshot";
                }
                else if (session.LastSentSnapshot == null)
                {
                    fullSnapshotReason = "InitialSnapshot";
                }
                else
                {
                    fullSnapshotReason = "TopologyOrMetadataChanged";
                }

                _service.RecordHardwareUpdateDelivery(false, fullSnapshotReason);
            }

            return message;
        }

        /// <summary>
        /// Finds or builds a delta between two compatible snapshots.
        /// </summary>
        /// <param name="previous">The client's base snapshot.</param>
        /// <param name="current">The latest complete snapshot.</param>
        /// <param name="delta">Receives the delta when the snapshots are compatible.</param>
        /// <returns><see langword="true"/> when a delta can be delivered; otherwise, <see langword="false"/>.</returns>
        private bool TryGetDelta(HardwareMonitorSnapshot previous, HardwareMonitorSnapshot current, out HardwareMonitorDelta delta)
        {
            // Look up or build a delta for the supplied snapshot revisions.
            if (previous == null)
            {
                delta = null;

                return false;
            }

            lock (_deltaCacheLock)
            {
                if (_deltaCacheSnapshotRevision != current.SnapshotRevision)
                {
                    _deltaCacheSnapshotRevision = current.SnapshotRevision;

                    _deltaCache.Clear();
                    _fullSnapshotBaseRevisions.Clear();
                }

                if (_deltaCache.TryGetValue(previous.SnapshotRevision, out delta))
                {
                    return true;
                }

                if (_fullSnapshotBaseRevisions.Contains(previous.SnapshotRevision))
                {
                    return false;
                }

                if (HardwareMonitorDeltaBuilder.TryBuildDelta(previous, current, out delta))
                {
                    _deltaCache.Add(previous.SnapshotRevision, delta);

                    return true;
                }

                _fullSnapshotBaseRevisions.Add(previous.SnapshotRevision);

                return false;
            }
        }

        /// <summary>
        /// Queues a hardware snapshot for all subscribed clients.
        /// </summary>
        /// <param name="snapshot">The snapshot to deliver.</param>
        private void Publish(HardwareMonitorSnapshot snapshot)
        {
            ClientSession[] clients;

            lock (_clients)
            {
                // Copy under the lock and publish outside it; enqueueing can wake client tasks and must not block session
                // registration or removal.
                clients = _clients.ToArray();
            }

            foreach (var client in clients)
            {
                if (client.IsSubscribed)
                {
                    client.Publish(snapshot);
                }
            }
        }

        /// <summary>
        /// Records the received snapshot and publishes it to subscribed clients.
        /// </summary>
        /// <param name="sender">The object that raised the event.</param>
        /// <param name="snapshot">The newly polled hardware snapshot.</param>
        private void OnSnapshotUpdated(object sender, HardwareMonitorSnapshot snapshot)
        {
            _warningEvaluator.Evaluate(snapshot);
            _historyRecorder?.Record(snapshot);

            Publish(snapshot);
        }

        /// <summary>
        /// Publishes a snapshot containing refreshed localized metadata.
        /// </summary>
        /// <param name="sender">The polling coordinator.</param>
        /// <param name="snapshot">The snapshot to publish.</param>
        private void OnSnapshotRelocalized(object sender, HardwareMonitorSnapshot snapshot)
        {
            Publish(snapshot);
        }

        /// <summary>
        /// Checks the identifiers and threshold of an incoming sensor warning rule.
        /// </summary>
        /// <param name="rule">The rule to validate.</param>
        private static void ValidateSensorWarningRule(SensorWarningRule rule)
        {
            if (rule == null
             || string.IsNullOrWhiteSpace(rule.ID)
             || rule.ID.Length > HardwareMonitorProtocolDefaults.MaximumRecordedHistoryIdentifierLength
             || string.IsNullOrWhiteSpace(rule.HardwareID)
             || rule.HardwareID.Length > HardwareMonitorProtocolDefaults.MaximumRecordedHistoryIdentifierLength
             || string.IsNullOrWhiteSpace(rule.SensorID)
             || rule.SensorID.Length > HardwareMonitorProtocolDefaults.MaximumRecordedHistoryIdentifierLength
             || double.IsNaN(rule.Threshold)
             || double.IsInfinity(rule.Threshold)
             || !Enum.IsDefined(typeof(SensorWarningComparison), rule.Comparison))
            {
                throw new InvalidOperationException("Sensor warning rule is invalid.");
            }
        }

        /// <summary>
        /// Signals the polling coordinator to reevaluate subscriber demand.
        /// </summary>
        private void SignalMonitoringLoop()
        {
            _pollingCoordinator.NotifySubscriberChanged();
        }

        /// <summary>
        /// Cancels matching client sessions.
        /// </summary>
        /// <param name="responseSession">The session still carrying a configuration response, or <see langword="null"/>.</param>
        /// <param name="remoteOnly">Whether to cancel only TCP sessions.</param>
        private void DisconnectClients(ClientSession responseSession, bool remoteOnly)
        {
            ClientSession[] clients;

            lock (_clients)
            {
                clients = _clients.ToArray();
            }

            // Disconnect each matching session except the session receiving the response.
            foreach (var client in clients)
            {
                var isRemote = client.Role != HardwareMonitorAccessRole.Local;

                if (client != responseSession && (!remoteOnly || isRemote))
                {
                    client.Disconnect();
                }
            }
        }

        /// <summary>
        /// Clamps a client's requested delivery interval to service limits.
        /// </summary>
        /// <param name="requested">The interval requested by the client.</param>
        /// <returns>The effective delivery interval.</returns>
        private TimeSpan NormalizeDeliveryInterval(TimeSpan? requested)
        {
            var minimum = GetMinimumPollingInterval();
            var interval = requested ?? minimum;

            if (interval < minimum)
            {
                interval = minimum;
            }

            if (interval > HardwareMonitorProtocolDefaults.MaximumDeliveryInterval)
            {
                interval = HardwareMonitorProtocolDefaults.MaximumDeliveryInterval;
            }

            return interval;
        }

        /// <summary>
        /// Applies a new hardware polling interval to the service and recorder.
        /// </summary>
        /// <param name="interval">The requested hardware polling interval.</param>
        /// <exception cref="InvalidOperationException">
        /// The interval is outside the supported service polling range.
        /// </exception>
        private void SetServiceUpdateInterval(TimeSpan interval)
        {
            if (interval < HardwareMonitorProtocolDefaults.MinimumServiceUpdateInterval
             || interval > HardwareMonitorProtocolDefaults.MaximumServiceUpdateInterval)
            {
                throw new InvalidOperationException("Service update interval is outside the supported range.");
            }

            _options.ServiceUpdateInterval = interval;

            _historyRecorder?.UpdateServiceUpdateInterval(interval);
            _pollingCoordinator?.NotifyRuntimeOptionsChanged();

            RefreshClientDeliveryIntervals();
        }

        /// <summary>
        /// Replaces the category-specific update interval overrides.
        /// </summary>
        /// <param name="intervals">The category interval overrides to apply.</param>
        private void SetHardwareCategoryUpdateIntervals(HardwareCategoryUpdateIntervals intervals)
        {
            ValidateHardwareCategoryUpdateIntervals(intervals);

            _options.HardwareCategoryUpdateIntervals = HardwareCategoryUpdateIntervals.CloneOrDefault(intervals);

            _pollingCoordinator?.NotifyRuntimeOptionsChanged();

            RefreshClientDeliveryIntervals();
        }

        /// <summary>
        /// Returns the shortest interval at which the service can currently produce updates.
        /// </summary>
        /// <returns>The minimum effective polling interval.</returns>
        private TimeSpan GetMinimumPollingInterval()
        {
            return (_options.HardwareCategoryUpdateIntervals ?? new HardwareCategoryUpdateIntervals())
                .GetMinimumInterval(_options.ServiceUpdateInterval);
        }

        /// <summary>
        /// Recalculates the effective delivery interval of each connected client.
        /// </summary>
        private void RefreshClientDeliveryIntervals()
        {
            lock (_clients)
            {
                foreach (var client in _clients)
                {
                    client.SetEffectiveDeliveryInterval(NormalizeDeliveryInterval(client.RequestedDeliveryInterval));
                }
            }
        }

        /// <summary>
        /// Applies updated hardware polling and discovery settings to the backend.
        /// </summary>
        /// <param name="options">The hardware selection, hidden-sensor, and rediscovery settings.</param>
        private void ApplyHardwareMonitoringOptions(HardwareMonitorSubscriptionOptions options)
        {
            options ??= new HardwareMonitorSubscriptionOptions();

            options.HardwareOptions?.ProviderRediscoveryIntervals?.Validate();

            _options.IncludeHiddenSensors = options.IncludeHiddenSensors;
            _options.HardwareOptions      = HardwareMonitorHardwareOptions.CloneOrDefault(options.HardwareOptions);
            _options.RediscoveryInterval  = options.RediscoveryInterval;
            _service.IncludeHiddenSensors = _options.IncludeHiddenSensors;
            _service.HardwareOptions      = HardwareMonitorHardwareOptions.CloneWithProviderRediscoveryDefaults(
                _options.HardwareOptions,
                _options.RediscoveryInterval);
            _service.RediscoveryInterval  = options.GetEffectiveRediscoveryInterval();

            _pollingCoordinator.RequestRediscovery();
        }

        /// <summary>
        /// Creates a configuration object from the current service settings.
        /// </summary>
        /// <param name="includePassword">Whether to include the TLS certificate password.</param>
        /// <returns>The current service configuration.</returns>
        private HardwareMonitorServiceConfiguration CreateServiceConfiguration(bool includePassword)
        {
            return new HardwareMonitorServiceConfiguration
            {
                Language                        = _options.Language,
                LogLevel                        = _options.LogLevel,
                EnableIoctlLogging              = _options.EnableIoctlLogging,
                Host                            = _options.Host,
                Port                            = _options.Port,
                ServiceUpdateInterval           = _options.ServiceUpdateInterval,
                HardwareCategoryUpdateIntervals = HardwareCategoryUpdateIntervals.CloneOrDefault(_options.HardwareCategoryUpdateIntervals),
                SensorHistoryRecording          = CopyHistoryOptions(_options.SensorHistoryRecording),
                RediscoveryInterval             = _options.RediscoveryInterval,
                BackendID                       = _options.BackendID,
                UpdateWithoutSubscribers        = _options.UpdateWithoutSubscribers,
                IncludeHiddenSensors            = _options.IncludeHiddenSensors,
                HardwareOptions                 = HardwareMonitorHardwareOptions.CloneOrDefault(_options.HardwareOptions),
                KeepServiceRunningOnExit        = _options.KeepServiceRunningOnExit,
                StartWithOperatingSystem        = _options.StartWithOperatingSystem,
                ServiceStartupPriority          = _startupRegistration is IHardwareMonitorServiceStartupPriorityRegistration
                    ? _options.ServiceStartupPriority
                    : null,
                InfluencePolicy                 = _options.InfluencePolicy,
                AllowRemoteConnections          = _options.AllowRemoteConnections,
                UseTLS                          = _options.UseTLS,
                ServerCertificatePath           = _options.ServerCertificatePath,
                ServerCertificatePassword       = includePassword ? _options.ServerCertificatePassword : string.Empty,
            };
        }

        /// <summary>
        /// Validates and applies an authorized service configuration update.
        /// </summary>
        /// <param name="configuration">The requested service settings.</param>
        /// <param name="session">The authenticated session requesting the changes.</param>
        private void ApplyServiceConfiguration(HardwareMonitorServiceConfiguration configuration, ClientSession session)
        {
            ValidateServiceConfiguration(configuration);

            var previousLogLevel         = _options.LogLevel;
            var remoteConnectionsAllowed = _options.AllowRemoteConnections;
            var localAuthorization       = session.Role == HardwareMonitorAccessRole.Local;

            // Changes to the privilege policy and certificate location require the local role.
            EnsureRemoteConnectionAccessCanBeChanged(
                localAuthorization,
                remoteConnectionsAllowed,
                configuration.AllowRemoteConnections);

            if (!localAuthorization && configuration.InfluencePolicy != _options.InfluencePolicy)
            {
                throw new UnauthorizedAccessException("Only the local role can change the service influence policy.");
            }

            var certificatePath = configuration.ServerCertificatePath?.Trim() ?? string.Empty;

            if (!localAuthorization
             && !string.Equals(certificatePath, _options.ServerCertificatePath?.Trim() ?? string.Empty, StringComparison.Ordinal))
            {
                throw new UnauthorizedAccessException("Only the local role can change the TLS certificate path.");
            }

            var startupPriority = configuration.ServiceStartupPriority ?? _options.ServiceStartupPriority;

            // Apply registration changes first. A platform error leaves the current configuration intact.
            if (_options.StartWithOperatingSystem != configuration.StartWithOperatingSystem
             || (configuration.StartWithOperatingSystem && _options.ServiceStartupPriority != startupPriority))
            {
                if (_startupRegistration is IHardwareMonitorServiceStartupPriorityRegistration priorityRegistration)
                {
                    priorityRegistration.SetEnabled(
                        configuration.StartWithOperatingSystem,
                        _options.ConfigurationPath,
                        startupPriority);
                }
                else
                {
                    _startupRegistration?.SetEnabled(configuration.StartWithOperatingSystem, _options.ConfigurationPath);
                }
            }

            SetServiceUpdateInterval          (configuration.ServiceUpdateInterval);
            SetHardwareCategoryUpdateIntervals(configuration.HardwareCategoryUpdateIntervals);

            _options.LogLevel = configuration.LogLevel;
            _logger .LogLevel = configuration.LogLevel;

            if (_service is IHardwareMonitorLoggingBackend loggingBackend)
            {
                loggingBackend.SetLogLevel(configuration.LogLevel);
            }

            _options.EnableIoctlLogging = configuration.EnableIoctlLogging;

            if (_service is IHardwareMonitorIoctlLoggingBackend ioctlLoggingBackend)
            {
                ioctlLoggingBackend.SetIoctlLoggingEnabled(configuration.EnableIoctlLogging);
            }

            if (previousLogLevel != configuration.LogLevel)
            {
                _logger.Log(LogLevel.Info, nameof(HardwareMonitorTcpServer),
                    $"Diagnostic log level changed from {previousLogLevel} to {configuration.LogLevel}.");
            }

            _options.Language = ApplyServiceLanguage(configuration.Language);

            _options.KeepServiceRunningOnExit = configuration.KeepServiceRunningOnExit;
            _options.StartWithOperatingSystem = configuration.StartWithOperatingSystem;
            _options.ServiceStartupPriority   = startupPriority;
            _options.InfluencePolicy          = configuration.InfluencePolicy;
            _options.BackendID                = configuration.BackendID;
            _options.UpdateWithoutSubscribers = configuration.UpdateWithoutSubscribers;

            _options.SensorHistoryRecording   = CopyHistoryOptions(configuration.SensorHistoryRecording);
            _historyRecorder?.UpdateOptions(_options.SensorHistoryRecording);

            _options.AllowRemoteConnections   = configuration.AllowRemoteConnections;

            if (remoteConnectionsAllowed && !_options.AllowRemoteConnections)
            {
                DisconnectClients(null, true);
            }

            _options.UseTLS                   = configuration.UseTLS;
            _options.Port                     = configuration.Port;
            _options.Host                     = configuration.Host.Trim();
            _options.ServerCertificatePath    = certificatePath;

            // Preserve the existing certificate password when the update omits it.
            if (!string.IsNullOrEmpty(configuration.ServerCertificatePassword))
            {
                _options.ServerCertificatePassword = configuration.ServerCertificatePassword;
            }

            if (_options.RediscoveryInterval  != configuration.RediscoveryInterval
             || _options.IncludeHiddenSensors != configuration.IncludeHiddenSensors
             || !HardwareMonitorHardwareOptions.AreEquivalent(_options.HardwareOptions, configuration.HardwareOptions))
            {
                ApplyHardwareMonitoringOptions(
                    new HardwareMonitorSubscriptionOptions
                    {
                        RediscoveryInterval  = configuration.RediscoveryInterval,
                        IncludeHiddenSensors = configuration.IncludeHiddenSensors,
                        HardwareOptions      = configuration.HardwareOptions,
                    });
            }

            // Wake the polling coordinator after all related options have been applied as one configuration update.
            _pollingCoordinator.NotifyRuntimeOptionsChanged();
        }

        /// <summary>
        /// Applies a language preference. Requests new snapshot metadata when the effective culture changes.
        /// </summary>
        /// <param name="language">The requested service language.</param>
        /// <returns>The language preference to persist.</returns>
        private string ApplyServiceLanguage(string language)
        {
            var previousCulture = CultureInfo.DefaultThreadCurrentUICulture;
            string preference;

            if (_optionsPersistence is IHardwareMonitorServiceLanguagePolicy languagePolicy)
            {
                preference = languagePolicy.ApplyLanguage(language);
            }
            else
            {
                preference = HardwareMonitoringCulture.Normalize(language);
                HardwareMonitoringCulture.SetCurrent(preference);
            }

            var effectiveCulture = CultureInfo.DefaultThreadCurrentUICulture;

            if (_service is IHardwareMonitorCultureBackend cultureBackend)
            {
                cultureBackend.SetCulture(effectiveCulture ?? CultureInfo.CurrentUICulture);
            }

            if (!Equals(previousCulture, effectiveCulture))
            {
                _pollingCoordinator.RequestLocalizationRefresh();
            }

            return preference;
        }

        /// <summary>
        /// Validates requested listener, polling, and history settings.
        /// </summary>
        /// <param name="configuration">The requested service settings.</param>
        /// <exception cref="InvalidOperationException">
        /// The configuration is missing, contains invalid settings, or changes a restart-only storage setting.
        /// </exception>
        private void ValidateServiceConfiguration(HardwareMonitorServiceConfiguration configuration)
        {
            if (configuration == null)
            {
                throw new InvalidOperationException("Service configuration is required.");
            }

            // Let the host reject settings that are incompatible with its deployment.
            if (_optionsPersistence is IHardwareMonitorServiceConfigurationValidator hostValidator)
            {
                hostValidator.Validate(configuration);
            }

            if (!Enum.IsDefined(typeof(LogLevel), configuration.LogLevel))
            {
                throw new InvalidOperationException("Log level is invalid.");
            }

            if (configuration.ServiceStartupPriority is { } startupPriority
             && !Enum.IsDefined(typeof(HardwareMonitorServiceStartupPriority), startupPriority))
            {
                throw new InvalidOperationException("Service startup priority is invalid.");
            }

            if (configuration.ServiceStartupPriority.HasValue
             && _startupRegistration is not IHardwareMonitorServiceStartupPriorityRegistration)
            {
                throw new InvalidOperationException("Service startup priority configuration is unavailable.");
            }

            // Validate the requested network and security settings.
            if (!PortValidation.IsValid(configuration.Port))
            {
                throw new InvalidOperationException("TCP port is invalid.");
            }

            if (configuration.UseTLS)
            {
                _ = ResolveServerCertificatePath(configuration.ServerCertificatePath);
            }

            if (!IPAddress.TryParse(configuration.Host, out _))
            {
                throw new InvalidOperationException("Listener host must be an IP address.");
            }

            if (configuration.ServiceUpdateInterval
                    < HardwareMonitorProtocolDefaults.MinimumServiceUpdateInterval
             || configuration.ServiceUpdateInterval
                    > HardwareMonitorProtocolDefaults.MaximumServiceUpdateInterval)
            {
                throw new InvalidOperationException("Service update interval is outside the supported range.");
            }

            ValidateHardwareCategoryUpdateIntervals(configuration.HardwareCategoryUpdateIntervals);
            configuration.HardwareOptions?.ProviderRediscoveryIntervals?.Validate();

            ValidateHistoryOptions(configuration.SensorHistoryRecording);

            if (!string.Equals(
                    configuration.SensorHistoryRecording.ProviderID,
                    _options.SensorHistoryRecording.ProviderID,
                    StringComparison.OrdinalIgnoreCase)
             || !string.Equals(
                    configuration.SensorHistoryRecording.SQLiteDatabasePath,
                    _options.SensorHistoryRecording.SQLiteDatabasePath,
                    StringComparison.Ordinal))
            {
                throw new InvalidOperationException("History storage provider settings require a service restart.");
            }

            if (configuration.RediscoveryInterval is { } rediscoveryInterval
             && (rediscoveryInterval < TimeSpan.FromSeconds(5)
              || rediscoveryInterval > TimeSpan.FromDays(1)))
            {
                throw new InvalidOperationException("Hardware rediscovery interval is outside the supported range.");
            }

            if (!_backendRegistry.IsRegistered(configuration.BackendID))
            {
                throw new InvalidOperationException(
                    $"The hardware monitoring backend '{configuration.BackendID}' is not registered.");
            }

            if ((configuration.InfluencePolicy & ~HardwareMonitorServiceInfluencePolicy.All) != 0)
            {
                throw new InvalidOperationException("Service influence policy is invalid.");
            }
        }

        /// <summary>
        /// Validates every configured hardware-category update interval.
        /// </summary>
        /// <param name="intervals">The interval overrides to validate.</param>
        private static void ValidateHardwareCategoryUpdateIntervals(HardwareCategoryUpdateIntervals intervals)
        {
            if (intervals == null)
            {
                throw new InvalidOperationException("Hardware-category update intervals are required.");
            }

            foreach (var hardwareKind in HardwareCategoryUpdateIntervals.HardwareKinds)
            {
                if (intervals.GetInterval(hardwareKind) is not { } interval)
                {
                    continue;
                }

                if (interval < HardwareMonitorProtocolDefaults.MinimumServiceUpdateInterval
                 || interval > HardwareMonitorProtocolDefaults.MaximumServiceUpdateInterval)
                {
                    throw new InvalidOperationException(
                        $"The {hardwareKind} update interval is outside the supported range.");
                }
            }
        }

        /// <summary>
        /// Persists a validated credential set and retires sessions using the preceding revision.
        /// </summary>
        /// <param name="credentials">The validated credentials to persist.</param>
        /// <param name="responseSession">The session that receives the result of the credential update.</param>
        private void CommitCredentials(List<HardwareMonitorCredentialOptions> credentials, ClientSession responseSession)
        {
            var previousCredentials = _options.Credentials;

            _options.Credentials = credentials;

            try
            {
                SaveOptions();
            }
            catch
            {
                _options.Credentials = previousCredentials;

                throw;
            }

            Interlocked.Increment(ref _credentialRevision);

            DisconnectClients(responseSession, false);
        }

        /// <summary>
        /// Validates credential changes and preserves existing secrets where requested.
        /// </summary>
        /// <param name="credentials">The requested credential changes.</param>
        /// <returns>The credentials ready for persistence.</returns>
        /// <exception cref="InvalidOperationException">
        /// The credentials contain invalid or duplicate entries, or exceed the limit.
        /// </exception>
        private List<HardwareMonitorCredentialOptions> NormalizeCredentials(
            IReadOnlyList<HardwareMonitorCredentialUpdate> credentials)
        {
            if ((credentials?.Count ?? 0) > MaximumCredentialCount)
            {
                throw new InvalidOperationException("Too many credentials were supplied.");
            }

            var existingByID = (_options.Credentials ?? new List<HardwareMonitorCredentialOptions>())
                .ToDictionary(item => item.ID, StringComparer.OrdinalIgnoreCase);

            // Preserve the existing secret for metadata-only credential updates.
            var normalized = (credentials ?? Array.Empty<HardwareMonitorCredentialUpdate>())
                .Where(item => item != null)
                .Select(item =>
                {
                    if (!string.IsNullOrWhiteSpace(item.AuthenticationToken)
                     && (item.AuthenticationToken.Length < MinimumAuthenticationTokenLength
                      || item.AuthenticationToken.Length > MaximumAuthenticationTokenLength))
                    {
                        throw new InvalidOperationException(
                            $"New authentication tokens must contain between {MinimumAuthenticationTokenLength} and {MaximumAuthenticationTokenLength} characters.");
                    }

                    existingByID.TryGetValue(item.ID ?? string.Empty, out var existing);

                    var tokenHash = string.IsNullOrWhiteSpace(item.AuthenticationToken)
                        ? existing?.TokenHash ?? string.Empty
                        : HardwareMonitorAuthenticationToken.ComputeHash(item.AuthenticationToken);

                    return new HardwareMonitorCredentialOptions
                    {
                        ID        = item.ID?.Trim() ?? string.Empty,
                        Name      = item.Name?.Trim() ?? string.Empty,
                        TokenHash = tokenHash,
                        Role      = item.Role,
                        Enabled   = item.Enabled,
                    };
                })
                .ToList();

            if (normalized.Any(item =>
                    !IsCredentialIDValid(item.ID)
                 || string.IsNullOrWhiteSpace(item.Name)
                 || item.Name.Length > MaximumCredentialNameLength
                 || !HardwareMonitorAuthenticationToken.IsValidHash(item.TokenHash)
                 || item.Role == HardwareMonitorAccessRole.None
                  || !Enum.IsDefined(typeof(HardwareMonitorAccessRole), item.Role)))
            {
                throw new InvalidOperationException("Credential configuration is invalid.");
            }

            if (normalized.Select(item => item.ID).Distinct(StringComparer.OrdinalIgnoreCase).Count() != normalized.Count)
            {
                throw new InvalidOperationException("Credential IDs must be unique.");
            }

            if (normalized.Any(item => item.Role == HardwareMonitorAccessRole.Local))
            {
                throw new InvalidOperationException("The local access role is assigned by the operating system.");
            }

            return normalized;
        }

        /// <summary>
        /// Checks a credential identifier's length and permitted characters.
        /// </summary>
        /// <param name="credentialID">The credential identifier.</param>
        /// <returns>
        /// <see langword="true"/> when the identifier is valid; otherwise, <see langword="false"/>.
        /// </returns>
        private static bool IsCredentialIDValid(string credentialID)
        {
            return !string.IsNullOrWhiteSpace(credentialID)
                && credentialID.Length <= 64
                && credentialID.All(character =>
                    (character >= 'A' && character <= 'Z')
                 || (character >= 'a' && character <= 'z')
                 || (character >= '0' && character <= '9')
                 || character == '-'
                 || character == '_'
                 || character == '.');
        }

        /// <summary>
        /// Builds the credential metadata visible to authorized clients.
        /// </summary>
        /// <param name="credentials">The configured service credentials, or null for an empty list.</param>
        /// <returns>Credential IDs, names, roles, and enabled flags.</returns>
        private List<HardwareMonitorCredentialInfo> CreateCredentialInfos(
            IEnumerable<HardwareMonitorCredentialOptions> credentials)
        {
            return (credentials ?? Array.Empty<HardwareMonitorCredentialOptions>())
                .Where(item => item != null)
                .Select(item => new HardwareMonitorCredentialInfo
                {
                    ID      = item.ID ?? string.Empty,
                    Name    = item.Name ?? string.Empty,
                    Role    = item.Role,
                    Enabled = item.Enabled,
                })
                .ToList();
        }

        /// <summary>
        /// Resolves a peer's role, reserves its authenticated slot and registers the session.
        /// </summary>
        /// <param name="stream">The stream carrying the peer's protocol messages.</param>
        /// <param name="token">The supplied TCP token. Must be null or empty for IPC.</param>
        /// <param name="isLocalTransport">Whether the operating system has already authenticated the peer.</param>
        /// <param name="lease">The pending connection reservation to exchange for an authenticated slot.</param>
        /// <param name="serverToken">Stops the session during service shutdown.</param>
        /// <returns>The registered session, or null if cancellation, authentication, or a connection limit prevents it.</returns>
        private ClientSession TryCreateClientSession(
            Stream stream, string token, bool isLocalTransport,
            ClientConnectionLimiter.Lease lease, CancellationToken serverToken)
        {
            lock (_configurationLock)
            {
                if (serverToken.IsCancellationRequested || !CanAcceptConnection(isLocalTransport))
                {
                    return null;
                }

                var role = HardwareMonitorAccessRole.Local;
                var credentialID = "os-local";

                if ((isLocalTransport && !string.IsNullOrEmpty(token))
                 || (!isLocalTransport && !TryAuthenticate(token, out role, out credentialID))
                 || !lease.TryCompleteAuthentication(credentialID))
                {
                    return null;
                }

                if (role == HardwareMonitorAccessRole.Local
                 && string.IsNullOrWhiteSpace(_options.Language)
                 && _optionsPersistence is IHardwareMonitorServiceLanguagePolicy)
                {
                    ApplyServiceLanguage(_options.Language);
                }

                var session = new ClientSession(
                    stream,
                    role,
                    HardwareMonitorAuthorization.GetPermissions(role),
                    credentialID,
                    _credentialRevision,
                    GetMinimumPollingInterval(),
                    serverToken);

                lock (_clients)
                {
                    _clients.Add(session);
                }

                return session;
            }
        }

        /// <summary>
        /// Checks the session's cancellation state, credential revision and transport access.
        /// </summary>
        /// <param name="session">The authenticated client session.</param>
        /// <returns><see langword="true"/> if the session may continue processing requests.</returns>
        private bool IsSessionCurrent(ClientSession session)
        {
            return CanAcceptConnection(session.Role == HardwareMonitorAccessRole.Local)
                && session.CredentialRevision == Interlocked.Read(ref _credentialRevision)
                && !session.Token.IsCancellationRequested;
        }

        /// <summary>
        /// Resolves a connection's role and credential from its authentication token.
        /// </summary>
        /// <param name="token">The client's authentication token.</param>
        /// <param name="role">Receives the authenticated access role.</param>
        /// <param name="credentialID">Receives the matching credential identifier.</param>
        /// <returns><see langword="true"/> when the token grants access; otherwise, <see langword="false"/>.</returns>
        private bool TryAuthenticate(string token, out HardwareMonitorAccessRole role, out string credentialID)
        {
            role         = HardwareMonitorAccessRole.None;
            credentialID = string.Empty;

            // Scan the enabled credentials and return the first permitted role whose token matches.
            foreach (var credential in _options.Credentials ?? new List<HardwareMonitorCredentialOptions>())
            {
                if (!credential.Enabled
                 || credential.Role == HardwareMonitorAccessRole.Local
                 || !HardwareMonitorAuthenticationToken.Verify(token, credential.TokenHash))
                {
                    continue;
                }

                role         = credential.Role;
                credentialID = credential.ID;

                return role != HardwareMonitorAccessRole.None;
            }

            return false;
        }

        /// <summary>
        /// Enforces the permission required by a client operation.
        /// </summary>
        /// <param name="session">The authenticated client session.</param>
        /// <param name="permission">The permission required for the request.</param>
        /// <exception cref="UnauthorizedAccessException">The session lacks the required permission.</exception>
        private void RequirePermission(ClientSession session, HardwareMonitorPermissions permission)
        {
            if (!IsSessionCurrent(session) || !session.HasPermission(permission))
            {
                Audit(session, permission.ToString(), false);

                throw new UnauthorizedAccessException("The authenticated role does not allow this operation.");
            }
        }

        /// <summary>
        /// Enforces the service policy governing client configuration changes.
        /// </summary>
        /// <param name="session">The authenticated client session.</param>
        /// <param name="policy">The influence required for the request.</param>
        /// <exception cref="UnauthorizedAccessException">The service influence policy disallows the requested change.</exception>
        private void RequireInfluence(ClientSession session, HardwareMonitorServiceInfluencePolicy policy)
        {
            if ((_options.InfluencePolicy & policy) == policy)
            {
                return;
            }

            Audit(session, "Influence:" + policy, false);

            throw new UnauthorizedAccessException("The service influence policy does not allow this operation.");
        }

        /// <summary>
        /// Records a client action in the security audit log.
        /// </summary>
        /// <param name="session">The authenticated client session.</param>
        /// <param name="action">The action being audited.</param>
        /// <param name="success">Whether the action succeeded.</param>
        private void Audit(ClientSession session, string action, bool success)
        {
            WriteAuditLine(session.Role, session.CredentialID, action, success);
        }

        /// <summary>
        /// Records an authentication attempt in the security audit log.
        /// </summary>
        /// <param name="success">Whether authentication succeeded.</param>
        /// <param name="role">The resolved access role.</param>
        /// <param name="credentialID">The credential identifier.</param>
        private void AuditAuthentication(bool success, HardwareMonitorAccessRole role, string credentialID)
        {
            WriteAuditLine(role, credentialID, "Authenticate", success);
        }

        /// <summary>
        /// Writes a structured security event to the audit log.
        /// </summary>
        /// <param name="role">The client's access role.</param>
        /// <param name="credentialID">The credential identifier.</param>
        /// <param name="action">The action being audited.</param>
        /// <param name="success">Whether the action succeeded.</param>
        private void WriteAuditLine(HardwareMonitorAccessRole role, string credentialID, string action, bool success)
        {
            var line = $"role={role} "
                     + $"credential={credentialID ?? string.Empty} "
                     + $"action={action} success={success}";

            _auditLogger.Log(LogLevel.Info, "Audit", line);
        }

        /// <summary>
        /// Saves options.
        /// </summary>
        private void SaveOptions()
        {
            if (_optionsPersistence != null)
            {
                // Use host-provided persistence when available and atomic JSON persistence otherwise.
                _optionsPersistence.Save(_options);

                return;
            }

            if (string.IsNullOrWhiteSpace(_options.ConfigurationPath))
            {
                return;
            }

            var directory = Path.GetDirectoryName(_options.ConfigurationPath);

            if (!string.IsNullOrWhiteSpace(directory))
            {
                Directory.CreateDirectory(directory);
            }

            FileUtilities.WriteAllTextAtomic(
                _options.ConfigurationPath,
                JsonSerializer.Serialize(_options, s_jsonOptions));
        }

        /// <summary>
        /// Cancels pending server operations and stops the TCP listener.
        /// </summary>
        private void RequestShutdown()
        {
            try
            {
                // Signal cancellation and stop accepting connections.
                _serverCancellationTokenSource?.Cancel();
                _listener?.Stop();
            }
            catch
            {
            }
        }

        /// <summary>
        /// Validates credentials, the TCP port, polling intervals, history settings, and TLS certificate configuration.
        /// </summary>
        /// <exception cref="InvalidOperationException">
        /// A configured service setting fails validation.
        /// </exception>
        private void ValidateOptions()
        {
            // Check the configured TCP credential records.
            var credentials = _options.Credentials;

            if (credentials.Count > MaximumCredentialCount
             || credentials.Any(item =>
                    item == null
                 || !IsCredentialIDValid(item.ID)
                 || string.IsNullOrWhiteSpace(item.Name)
                 || item.Name.Length > MaximumCredentialNameLength
                 || !HardwareMonitorAuthenticationToken.IsValidHash(item.TokenHash)
                 || item.Role == HardwareMonitorAccessRole.Local
                 || item.Role == HardwareMonitorAccessRole.None
                 || !Enum.IsDefined(typeof(HardwareMonitorAccessRole), item.Role))
             || credentials.Select(item => item.ID)
                    .Distinct(StringComparer.OrdinalIgnoreCase).Count() != credentials.Count)
            {
                throw new InvalidOperationException("Authentication credential configuration is invalid.");
            }

            if (!PortValidation.IsValid(_options.Port))
            {
                throw new InvalidOperationException("TCP port is invalid.");
            }

            SetServiceUpdateInterval          (_options.ServiceUpdateInterval);
            SetHardwareCategoryUpdateIntervals(_options.HardwareCategoryUpdateIntervals);

            ValidateHistoryOptions(_options.SensorHistoryRecording);

            if (_options.UseTLS && _options.AllowRemoteConnections)
            {
                _ = ResolveServerCertificatePath(_options.ServerCertificatePath);
            }
        }

        /// <summary>
        /// Checks the sampling, retention, and registered storage provider settings.
        /// </summary>
        /// <param name="options">The recording options to validate.</param>
        private void ValidateHistoryOptions(SensorHistoryRecordingOptions options)
        {
            if (options == null
             || (!options.FollowServiceUpdateInterval
              && (options.SamplingInterval < SensorHistoryRecordingOptions.MinimumSamplingInterval
               || options.SamplingInterval > SensorHistoryRecordingOptions.MaximumSamplingInterval))
             || options.Retention < SensorHistoryRecordingOptions.MinimumRetention
             || options.Retention > SensorHistoryRecordingOptions.MaximumRetention
             || string.IsNullOrWhiteSpace(options.ProviderID)
             || !_historyRepositoryFactories.ContainsKey(options.ProviderID))
            {
                throw new InvalidOperationException("Sensor-history recording configuration is invalid.");
            }
        }

        /// <summary>
        /// Creates an independent copy of the persistent history options.
        /// </summary>
        /// <param name="options">The source options.</param>
        /// <returns>An independent copy of the supplied options.</returns>
        private static SensorHistoryRecordingOptions CopyHistoryOptions(SensorHistoryRecordingOptions options)
        {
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

#endregion

        #region Nested Types

        /// <summary>
        /// Tracks one authenticated client and its hardware update subscription.
        /// </summary>
        sealed class ClientSession : IDisposable
        {
            #region Constructor

            /// <summary>
            /// Initializes a new instance of the <see cref="ClientSession"/> class.
            /// </summary>
            /// <param name="stream">The authenticated protocol stream.</param>
            /// <param name="role">The client's access role.</param>
            /// <param name="permissions">The operations granted to the client.</param>
            /// <param name="credentialID">The credential identifier.</param>
            /// <param name="credentialRevision">The credential revision used to authenticate the client.</param>
            /// <param name="deliveryInterval">The interval between pushed snapshots.</param>
            /// <param name="serverToken">Stops the session during service shutdown.</param>
            public ClientSession(
                Stream stream,
                HardwareMonitorAccessRole role,
                HardwareMonitorPermissions permissions,
                string credentialID,
                long credentialRevision,
                TimeSpan deliveryInterval,
                CancellationToken serverToken)
            {
                _stream                         = stream;
                Role                            = role;
                Permissions                     = permissions;
                CredentialID                    = credentialID ?? string.Empty;
                CredentialRevision              = credentialRevision;
                _deliveryIntervalTicks          = deliveryInterval.Ticks;
                _requestedDeliveryIntervalTicks = deliveryInterval.Ticks;
                _cancellationTokenSource        = CancellationTokenSource.CreateLinkedTokenSource(serverToken);
                Updates                         = Channel.CreateBounded<HardwareMonitorSnapshot>(
                    new BoundedChannelOptions(1)
                    {
                        FullMode     = BoundedChannelFullMode.DropOldest,
                        SingleReader = true,
                        SingleWriter = false,
                    });
            }

            #endregion

            #region Fields

            /// <summary>
            /// Cancels client delivery and request handling when the session closes.
            /// </summary>
            private readonly CancellationTokenSource _cancellationTokenSource;

            /// <summary>
            /// Carries authenticated protocol messages for this client.
            /// </summary>
            private readonly Stream                  _stream;

            /// <summary>
            /// Wakes the push loop when a snapshot is ready.
            /// </summary>
            private readonly SemaphoreSlim           _deliverySignal = new(0, 1);

            /// <summary>
            /// Serializes messages sent on the client's stream.
            /// </summary>
            private readonly SemaphoreSlim           _writeSemaphore = new(1, 1);

            /// <summary>
            /// Tracks whether the client session has been released.
            /// </summary>
            private bool                             _disposed;

            /// <summary>
            /// Holds the effective snapshot delivery interval in ticks.
            /// </summary>
            private long                             _deliveryIntervalTicks;

            /// <summary>
            /// Contains the client's requested delivery interval in ticks.
            /// </summary>
            private long                             _requestedDeliveryIntervalTicks;

            /// <summary>
            /// Records the time of the last pushed update in UTC ticks.
            /// </summary>
            private long                             _lastDeliveryUtcTicks;

            #endregion

            #region Properties

            /// <summary>
            /// Gets the credential identifier.
            /// </summary>
            public string CredentialID { get; }

            /// <summary>
            /// Gets the credential revision used to authenticate this session.
            /// </summary>
            public long CredentialRevision { get; }

            /// <summary>
            /// Gets the access role granted to this client session.
            /// </summary>
            public HardwareMonitorAccessRole Role { get; }

            /// <summary>
            /// Gets the operations permitted for this client session.
            /// </summary>
            public HardwareMonitorPermissions Permissions { get; }

            /// <summary>
            /// Gets the channel carrying hardware snapshots to this client.
            /// </summary>
            public Channel<HardwareMonitorSnapshot> Updates { get; }

            /// <summary>
            /// Gets the token cancelled when this client session ends.
            /// </summary>
            public CancellationToken Token => _cancellationTokenSource.Token;

            /// <summary>
            /// Gets or sets the last sent snapshot.
            /// </summary>
            public HardwareMonitorSnapshot LastSentSnapshot { get; private set; }

            /// <summary>
            /// Gets or sets the ACPI tables retained for chunk transfer.
            /// </summary>
            public ACPITableSnapshot ACPITables { get; set; }

            /// <summary>
            /// Gets or sets the identifier of the retained ACPI snapshot.
            /// </summary>
            public string ACPISnapshotID { get; set; } = string.Empty;

            /// <summary>
            /// Gets or sets whether this client receives hardware updates.
            /// </summary>
            public bool IsSubscribed { get; set; }

            /// <summary>
            /// Gets or sets the update mode.
            /// </summary>
            public HardwareMonitorUpdateMode UpdateMode { get; set; } = HardwareMonitorUpdateMode.Delta;

            /// <summary>
            /// Gets the delivery interval originally requested by the client.
            /// </summary>
            public TimeSpan RequestedDeliveryInterval =>
                TimeSpan.FromTicks(Interlocked.Read(ref _requestedDeliveryIntervalTicks));

            #endregion

            #region Public

            /// <summary>
            /// Checks whether the session grants a requested operation.
            /// </summary>
            /// <param name="permission">The permission to check.</param>
            /// <returns>
            /// <see langword="true"/> when the permission is granted; otherwise, <see langword="false"/>.
            /// </returns>
            public bool HasPermission(HardwareMonitorPermissions permission)
            {
                return (Permissions & permission) == permission;
            }

            /// <summary>
            /// Queues a snapshot for delivery to this client.
            /// </summary>
            /// <param name="snapshot">The snapshot to deliver.</param>
            public void Publish(HardwareMonitorSnapshot snapshot)
            {
                if (!_disposed && snapshot != null && snapshot.SnapshotRevision > 0)
                {
                    Updates.Writer.TryWrite(snapshot);
                }
            }

            /// <summary>
            /// Updates delivery interval.
            /// </summary>
            /// <param name="requested">The interval requested by the client.</param>
            /// <param name="effective">The interval allowed by the current producer cadence.</param>
            public void SetDeliveryInterval(TimeSpan requested, TimeSpan effective)
            {
                Interlocked.Exchange(ref _requestedDeliveryIntervalTicks, requested.Ticks);
                Interlocked.Exchange(ref _deliveryIntervalTicks         , effective.Ticks);
            }

            /// <summary>
            /// Resets the delivery timer and signals delivery when the target revision has not been sent.
            /// </summary>
            /// <param name="targetSnapshot">The snapshot the client is waiting to receive.</param>
            public void RequestImmediateDelivery(HardwareMonitorSnapshot targetSnapshot)
            {
                if (targetSnapshot != null
                 && LastSentSnapshot?.SnapshotRevision >= targetSnapshot.SnapshotRevision)
                {
                    return;
                }

                Interlocked.Exchange(ref _lastDeliveryUtcTicks, 0);

                if (_deliverySignal.CurrentCount == 0)
                {
                    _deliverySignal.Release();
                }
            }

            /// <summary>
            /// Sets the effective delivery interval.
            /// </summary>
            /// <param name="effective">The normalized effective interval.</param>
            public void SetEffectiveDeliveryInterval(TimeSpan effective)
            {
                Interlocked.Exchange(ref _deliveryIntervalTicks, effective.Ticks);
            }

            /// <summary>
            /// Calculates the time remaining until the next scheduled delivery.
            /// </summary>
            /// <returns>The remaining delay, or zero when delivery is due.</returns>
            public TimeSpan GetRemainingDeliveryDelay()
            {
                var lastTicks = Interlocked.Read(ref _lastDeliveryUtcTicks);

                if (lastTicks == 0)
                {
                    return TimeSpan.Zero;
                }

                var next = new DateTime(lastTicks, DateTimeKind.Utc) + TimeSpan.FromTicks(Interlocked.Read(ref _deliveryIntervalTicks));

                var remaining = next - DateTime.UtcNow;

                return remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero;
            }

            /// <summary>
            /// Records the delivered snapshot and clears its pending delivery signal.
            /// </summary>
            /// <param name="snapshot">The snapshot just sent to the client.</param>
            public void MarkDelivered(HardwareMonitorSnapshot snapshot)
            {
                while (_deliverySignal.Wait(0))
                {
                }

                LastSentSnapshot = snapshot;

                Interlocked.Exchange(ref _lastDeliveryUtcTicks, DateTime.UtcNow.Ticks);
            }

            /// <summary>
            /// Waits for a delivery signal or the specified timeout.
            /// </summary>
            /// <param name="delay">The remaining time until the next delivery.</param>
            /// <returns>A task that completes when signalled or when the delay elapses.</returns>
            public async Task WaitForDeliveryDelayAsync(TimeSpan delay)
            {
                if (delay <= TimeSpan.Zero)
                {
                    return;
                }

                await _deliverySignal.WaitAsync(delay, Token).ConfigureAwait(false);
            }

            /// <summary>
            /// Serializes a protocol message to the client's stream.
            /// </summary>
            /// <param name="message">The protocol message to send.</param>
            /// <param name="cancellationToken">Cancels the stream write.</param>
            /// <returns>A task that completes after the message is sent.</returns>
            public async Task WriteAsync(HardwareMonitorProtocolMessage message, CancellationToken cancellationToken)
            {
                await _writeSemaphore.WaitAsync(cancellationToken).ConfigureAwait(false);

                try
                {
                    await HardwareMonitorProtocolStream.WriteMessageAsync(_stream, message, cancellationToken).ConfigureAwait(false);
                }
                finally
                {
                    _writeSemaphore.Release();
                }
            }

            /// <summary>
            /// Cancels session I/O and delivery.
            /// </summary>
            public void Disconnect()
            {
                try
                {
                    _cancellationTokenSource.Cancel();
                }
                catch (ObjectDisposedException)
                {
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

                Updates.Writer.TryComplete();

                _cancellationTokenSource.Cancel();

                _stream.Dispose();
                _cancellationTokenSource.Dispose();
            }

            #endregion
        }

        #endregion
    }
}

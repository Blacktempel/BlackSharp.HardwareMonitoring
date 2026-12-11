// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.IO;
using BlackSharp.Core.Logging;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace BlackSharp.HardwareMonitoring.Service.Updates
{
    /// <summary>
    /// Provides the remote update coordinator implementation used by the hardware monitoring system.
    /// </summary>
    public sealed class RemoteUpdateCoordinator
    {
        #region Constructor

        /// <summary>
        /// Initializes a new instance of the <see cref="RemoteUpdateCoordinator"/> class.
        /// </summary>
        /// <param name="launcher">The launcher used by the operation.</param>
        /// <param name="statusFilePath">The status file path used by the operation.</param>
        /// <param name="logger">The logger used by the operation.</param>
        /// <exception cref="ArgumentNullException">
        /// Thrown when <paramref name="launcher"/> is <see langword="null"/>.
        /// </exception>
        /// <exception cref="ArgumentException">Thrown when <paramref name="statusFilePath"/> is invalid.</exception>
        public RemoteUpdateCoordinator(
            IRemoteUpdateLauncher launcher,
            string statusFilePath,
            ILogger logger = null)
        {
            _launcher       = launcher ?? throw new ArgumentNullException(nameof(launcher));
            _statusFilePath = string.IsNullOrWhiteSpace(statusFilePath)
                ? throw new ArgumentException("A status file path is required.", nameof(statusFilePath))
                : Path.GetFullPath(statusFilePath);

            _logger = logger;
            _status = LoadStatus(_statusFilePath) ?? new RemoteUpdateStatus();
        }

        #endregion

        #region Fields

        /// <summary>
        /// Stores the shared json options state used across component instances.
        /// </summary>
        private static readonly JsonSerializerOptions s_jsonOptions = new()
        {
            WriteIndented = true,
            Converters    = { new JsonStringEnumConverter() },
        };

        /// <summary>
        /// Stores the launcher state associated with this instance.
        /// </summary>
        private readonly IRemoteUpdateLauncher  _launcher;

        /// <summary>
        /// Stores the logger state associated with this instance.
        /// </summary>
        private readonly ILogger                _logger;

        /// <summary>
        /// Stores the status file path state associated with this instance.
        /// </summary>
        private readonly string                 _statusFilePath;

        /// <summary>
        /// Synchronizes access to state shared by concurrent operations.
        /// </summary>
        private readonly SemaphoreSlim          _syncRoot = new(1, 1);

        /// <summary>
        /// Stores the status state associated with this instance.
        /// </summary>
        private RemoteUpdateStatus              _status;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the current status.
        /// </summary>
        public RemoteUpdateStatus CurrentStatus
        {
            get
            {
                RefreshStatusFromDisk();

                return Volatile.Read(ref _status);
            }
        }

        #endregion

        #region Public

        /// <summary>
        /// Determines whether cel async.
        /// </summary>
        /// <param name="jobID">The job identifier.</param>
        /// <param name="cancellationToken">A token that signals when the operation should be canceled.</param>
        /// <returns>The value produced by cancel async.</returns>
        public async Task<RemoteUpdateStatus> CancelAsync(string jobID, CancellationToken cancellationToken)
        {
            await _syncRoot.WaitAsync(cancellationToken).ConfigureAwait(false);

            try
            {
                RefreshStatusFromDisk();

                // Reject stale clients and jobs that have already crossed the cancellable phase boundary.
                if (string.IsNullOrWhiteSpace(jobID)
                 || !string.Equals(jobID, _status.JobID, StringComparison.Ordinal)
                 || !_status.CanCancel)
                {
                    return _status;
                }

                // Publish Canceled only after the launcher acknowledges the external cancellation signal.
                if (!await _launcher.CancelAsync(jobID, cancellationToken).ConfigureAwait(false))
                {
                    return _status;
                }

                SetStatus(
                    CopyStatus(
                        _status,
                        RemoteUpdateJobState.Canceled,
                        "The update was canceled by a user.",
                        false));

                return _status;
            }
            finally
            {
                _syncRoot.Release();
            }
        }

        /// <summary>
        /// Checks for a remote update or returns the active job.
        /// </summary>
        /// <param name="request">The request used by the operation.</param>
        /// <param name="cancellationToken">A token that signals when the operation should be canceled.</param>
        /// <returns>The remote update status.</returns>
        /// <exception cref="OperationCanceledException">Thrown when the update check is canceled.</exception>
        public async Task<RemoteUpdateStatus> CheckAsync(
            RemoteUpdateRequest request,
            CancellationToken cancellationToken)
        {
            request ??= new RemoteUpdateRequest();

            // Serialize checks with start/cancel operations; all of them persist and publish the same status record.
            await _syncRoot.WaitAsync(cancellationToken).ConfigureAwait(false);

            try
            {
                RefreshStatusFromDisk();

                // Reuse an active job instead of starting a competing update process after a reconnect.
                if (_status.State.IsActive())
                {
                    return _status;
                }

                var jobID = Guid.NewGuid().ToString("D");

                var checkingStatus = CreateStatus(request, jobID, RemoteUpdateJobState.Checking, "Checking for an update.");
                SetStatus(checkingStatus);

                RemoteUpdateStatus checkedStatus;

                try
                {
                    checkedStatus = await _launcher.CheckAsync(request, cancellationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    SetStatus(CopyStatus(checkingStatus, RemoteUpdateJobState.Canceled, "The update check was canceled.", false));

                    throw;
                }

                // Launcher results do not own the coordinator identity, so attach the stable job ID before publishing.
                SetStatus(CopyWithJobIdentity(checkedStatus, jobID, request));

                return _status;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                return SetFailedStatus(request, ex, "The remote update check failed.");
            }
            finally
            {
                _syncRoot.Release();
            }
        }

        /// <summary>
        /// Starts an available remote update or returns the active job.
        /// </summary>
        /// <param name="request">The request used by the operation.</param>
        /// <param name="cancellationToken">A token that signals when the operation should be canceled.</param>
        /// <returns>The remote update status.</returns>
        /// <exception cref="OperationCanceledException">Thrown when the update request is canceled.</exception>
        public async Task<RemoteUpdateStatus> StartOrGetCurrentAsync(
            RemoteUpdateRequest request,
            CancellationToken cancellationToken)
        {
            request ??= new RemoteUpdateRequest();

            // Serialize job creation so concurrent clients either receive the active job or create exactly one replacement.
            await _syncRoot.WaitAsync(cancellationToken).ConfigureAwait(false);

            try
            {
                RefreshStatusFromDisk();

                if (_status.State.IsActive())
                {
                    return _status;
                }

                var jobID = Guid.NewGuid().ToString("D");
                var checkedStatus = await _launcher
                    .CheckAsync(request, cancellationToken)
                    .ConfigureAwait(false);

                SetStatus(CopyWithJobIdentity(checkedStatus, jobID, request));

                if (_status.State != RemoteUpdateJobState.UpdateAvailable)
                {
                    return _status;
                }

                var timeout = Math.Min(Math.Max(request.UserCancellationTimeoutSeconds, 5), 300);

                var launchStatus = new RemoteUpdateStatus
                {
                    JobID            = jobID,
                    ClientRequestID  = request.ClientRequestID,
                    State            = RemoteUpdateJobState.WaitingForUser,
                    ProgressPercent  = 0,
                    // The protocol carries the semantic state; each client localizes WaitingForUser for its own culture.
                    Message          = string.Empty,
                    CurrentVersion   = _status.CurrentVersion,
                    AvailableVersion = _status.AvailableVersion,
                    Repair           = request.Repair,
                    CanCancel        = true,
                    UpdatedAt        = DateTimeOffset.UtcNow,
                };

                SetStatus(launchStatus);

                try
                {
                    await _launcher
                        .LaunchAsync(
                            new RemoteUpdateRequest
                            {
                                ClientRequestID                = request.ClientRequestID,
                                Repair                         = request.Repair,
                                UserCancellationTimeoutSeconds = timeout,
                            },
                            jobID,
                            cancellationToken)
                        .ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    SetStatus(CopyStatus(launchStatus, RemoteUpdateJobState.Canceled, "The updater launch was canceled.", false));

                    throw;
                }

                return launchStatus;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                return SetFailedStatus(request, ex, "The remote updater could not be launched.");
            }
            finally
            {
                _syncRoot.Release();
            }
        }

        #endregion

        #region Private

        /// <summary>
        /// Copies status.
        /// </summary>
        /// <param name="source">The source object or buffer from which data is copied.</param>
        /// <param name="state">The state used by the operation.</param>
        /// <param name="message">The message used by the operation.</param>
        /// <param name="canCancel">The can cancel used by the operation.</param>
        /// <returns>The value produced by copy status.</returns>
        private static RemoteUpdateStatus CopyStatus(
            RemoteUpdateStatus source,
            RemoteUpdateJobState state,
            string message,
            bool canCancel)
        {
            return new RemoteUpdateStatus
            {
                JobID            = source.JobID,
                ClientRequestID  = source.ClientRequestID,
                State            = state,
                ProgressPercent  = source.ProgressPercent,
                Message          = message,
                CurrentVersion   = source.CurrentVersion,
                AvailableVersion = source.AvailableVersion,
                Repair           = source.Repair,
                CanCancel        = canCancel,
                UpdatedAt        = DateTimeOffset.UtcNow,
            };
        }

        /// <summary>
        /// Copies with job identity.
        /// </summary>
        /// <param name="status">The status used by the operation.</param>
        /// <param name="jobID">The job identifier.</param>
        /// <param name="request">The request used by the operation.</param>
        /// <returns>The value produced by copy with job identity.</returns>
        private static RemoteUpdateStatus CopyWithJobIdentity(
            RemoteUpdateStatus status,
            string jobID,
            RemoteUpdateRequest request)
        {
            status ??= new RemoteUpdateStatus();

            return new RemoteUpdateStatus
            {
                JobID            = jobID,
                ClientRequestID  = request.ClientRequestID,
                State            = status.State,
                ProgressPercent  = status.ProgressPercent,
                Message          = status.Message,
                CurrentVersion   = status.CurrentVersion,
                AvailableVersion = status.AvailableVersion,
                Repair           = request.Repair,
                CanCancel        = status.CanCancel,
                UpdatedAt        = DateTimeOffset.UtcNow,
            };
        }

        /// <summary>
        /// Creates status.
        /// </summary>
        /// <param name="request">The request used by the operation.</param>
        /// <param name="jobID">The job identifier.</param>
        /// <param name="state">The state used by the operation.</param>
        /// <param name="message">The message used by the operation.</param>
        /// <returns>A new status instance.</returns>
        private static RemoteUpdateStatus CreateStatus(
            RemoteUpdateRequest request,
            string jobID,
            RemoteUpdateJobState state,
            string message)
        {
            return new RemoteUpdateStatus
            {
                JobID           = jobID,
                ClientRequestID = request.ClientRequestID,
                State           = state,
                Message         = message,
                Repair          = request.Repair,
                UpdatedAt       = DateTimeOffset.UtcNow,
            };
        }

        /// <summary>
        /// Reads the remote update status.
        /// </summary>
        /// <param name="statusFilePath">The remote update status file.</param>
        /// <returns>The stored status, or <see langword="null"/> if it cannot be read.</returns>
        private static RemoteUpdateStatus LoadStatus(string statusFilePath)
        {
            try
            {
                // Allow the status writer to replace the file that this stream holds open.
                using var stream = new FileStream(statusFilePath, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
                using var reader = new StreamReader(stream);

                return JsonSerializer.Deserialize<RemoteUpdateStatus>(reader.ReadToEnd(), s_jsonOptions);
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// Updates failed status.
        /// </summary>
        /// <param name="request">The request used by the operation.</param>
        /// <param name="exception">The exception that describes the reported failure.</param>
        /// <param name="logMessage">The log message used by the operation.</param>
        /// <returns>The value produced by set failed status.</returns>
        private RemoteUpdateStatus SetFailedStatus(RemoteUpdateRequest request, Exception exception, string logMessage)
        {
            _logger?.Log(LogLevel.Error, nameof(RemoteUpdateCoordinator), logMessage, exception);

            SetStatus(
                new RemoteUpdateStatus
                {
                    JobID           = _status.JobID,
                    ClientRequestID = request.ClientRequestID,
                    State           = RemoteUpdateJobState.Failed,
                    Message         = exception.Message,
                    Repair          = request.Repair,
                    UpdatedAt       = DateTimeOffset.UtcNow,
                });

            return _status;
        }

        /// <summary>
        /// Updates status.
        /// </summary>
        /// <param name="status">The status used by the operation.</param>
        private void SetStatus(RemoteUpdateStatus status)
        {
            Volatile.Write(ref _status, status);
            try
            {
                var directory = Path.GetDirectoryName(_statusFilePath);

                if (!string.IsNullOrWhiteSpace(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                FileUtilities.WriteAllTextAtomic(_statusFilePath, JsonSerializer.Serialize(status, s_jsonOptions));
            }
            catch (Exception ex)
            {
                _logger?.Log(
                    LogLevel.Warn,
                    nameof(RemoteUpdateCoordinator),
                    "The remote update status could not be persisted.",
                    ex);
            }
        }

        /// <summary>
        /// Refreshes status from disk.
        /// </summary>
        private void RefreshStatusFromDisk()
        {
            var currentStatus   = Volatile.Read(ref _status);
            var persistedStatus = LoadStatus(_statusFilePath);

            if (persistedStatus != null
             && persistedStatus.UpdatedAt >= currentStatus.UpdatedAt)
            {
                // Publish the disk snapshot if the captured in-memory status is still current.
                Interlocked.CompareExchange(ref _status, persistedStatus, currentStatus);
            }
        }

        #endregion
    }
}

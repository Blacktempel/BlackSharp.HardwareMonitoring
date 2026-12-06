// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Logging;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;
using BlackSharp.HardwareMonitoring.Service.Backends;
using System.Diagnostics;

namespace BlackSharp.HardwareMonitoring.Service.Runtime
{
    /// <summary>
    /// Coordinates hardware discovery, periodic polling, and snapshot publication.
    /// </summary>
    public sealed class HardwareMonitorPollingCoordinator : IDisposable
    {
        #region Constructor

        /// <summary>
        /// Initializes a new instance of the <see cref="HardwareMonitorPollingCoordinator"/> class.
        /// </summary>
        /// <param name="backend">The hardware discovery and polling backend.</param>
        /// <param name="options">The service polling and recording settings.</param>
        /// <param name="demand">The current subscriber demand for hardware updates.</param>
        /// <param name="logger">Records polling and driver diagnostics.</param>
        /// <exception cref="ArgumentNullException">
        /// Thrown when the backend, options or demand source is <see langword="null"/>.
        /// </exception>
        public HardwareMonitorPollingCoordinator(
            IHardwareMonitorBackend backend,
            HardwareMonitorServiceOptions options,
            IHardwareMonitorPollingDemand demand,
            ILogger logger = null)
        {
            _backend = backend ?? throw new ArgumentNullException(nameof(backend));
            _options = options ?? throw new ArgumentNullException(nameof(options));
            _demand  = demand  ?? throw new ArgumentNullException(nameof(demand ));
            _logger  = logger;
        }

        #endregion

        #region Fields

        /// <summary>
        /// Limits how long the coordinator waits before checking whether the system resumed from sleep.
        /// </summary>
        private static readonly TimeSpan s_maximumPollingWait = TimeSpan.FromSeconds(1);

        /// <summary>
        /// Minimum difference between wall-clock and monotonic elapsed time that indicates a suspend gap.
        /// </summary>
        private static readonly TimeSpan s_suspendGapThreshold = TimeSpan.FromSeconds(5);

        /// <summary>
        /// Discovers and refreshes hardware through the selected backend.
        /// </summary>
        private readonly IHardwareMonitorBackend            _backend;

        /// <summary>
        /// Reports whether client subscriptions currently require polling.
        /// </summary>
        private readonly IHardwareMonitorPollingDemand      _demand;

        /// <summary>
        /// Stores the most recent scheduled refresh time for each hardware category.
        /// </summary>
        private readonly Dictionary<HardwareKind, TimeSpan> _lastCategoryRefreshElapsed = new();

        /// <summary>
        /// Writes polling and driver diagnostics.
        /// </summary>
        private readonly ILogger                            _logger;

        /// <summary>
        /// Holds the service's polling and recording preferences.
        /// </summary>
        private readonly HardwareMonitorServiceOptions      _options;

        /// <summary>
        /// Measures the monotonic elapsed time since the coordinator was started.
        /// </summary>
        private readonly Stopwatch                          _pollingClock = Stopwatch.StartNew();

        /// <summary>
        /// Wakes the polling loop when runtime demand changes.
        /// </summary>
        private readonly SemaphoreSlim                      _signal = new(0, 1);

        /// <summary>
        /// Tracks whether polling resources have been released.
        /// </summary>
        private bool                                        _disposed;

        /// <summary>
        /// Tracks the last reported driver error for change detection.
        /// </summary>
        private string                                      _lastDriverError = string.Empty;

        /// <summary>
        /// Stores the monotonic time observed during the previous polling cycle.
        /// </summary>
        private TimeSpan                                    _lastObservedElapsed;

        /// <summary>
        /// Stores the wall-clock time observed during the previous polling cycle.
        /// </summary>
        private DateTime                                    _lastObservedUtc = DateTime.UtcNow;

        /// <summary>
        /// Signals that the next poll should rediscover hardware topology.
        /// </summary>
        private int                                         _rediscoveryRequested = 1;

        /// <summary>
        /// Signals that the existing hardware snapshot needs localized metadata.
        /// </summary>
        private int                                         _localizationRefreshRequested;

        #endregion

        #region Public

        /// <inheritdoc/>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;

            _signal.Dispose();
        }

        /// <summary>
        /// Signals the polling loop to reevaluate its schedule.
        /// </summary>
        public void NotifyRuntimeOptionsChanged()
        {
            Signal();
        }

        /// <summary>
        /// Signals the polling loop to reevaluate subscriber demand.
        /// </summary>
        public void NotifySubscriberChanged()
        {
            Signal();
        }

        /// <summary>
        /// Schedules a refresh of the current snapshot's localized metadata.
        /// </summary>
        public void RequestLocalizationRefresh()
        {
            if (_backend is IHardwareMonitorLocalizedSnapshotBackend)
            {
                Interlocked.Exchange(ref _localizationRefreshRequested, 1);
                Signal();
            }
        }

        /// <summary>
        /// Schedules hardware rediscovery on the next polling cycle.
        /// </summary>
        public void RequestRediscovery()
        {
            Interlocked.Exchange(ref _rediscoveryRequested, 1);

            Signal();
        }

        /// <summary>
        /// Polls hardware and publishes snapshots according to service demand.
        /// </summary>
        /// <param name="cancellationToken">Stops the polling loop.</param>
        /// <returns>A task that completes when polling stops.</returns>
        public async Task RunAsync(CancellationToken cancellationToken)
        {
            // Refresh hardware and publish subscription updates until service cancellation is requested.
            while (!cancellationToken.IsCancellationRequested)
            {
                await WaitUntilPollingRequiredAsync(cancellationToken).ConfigureAwait(false);

                if (Interlocked.Exchange(ref _localizationRefreshRequested, 0) != 0)
                {
                    await RefreshLocalizedSnapshotAsync(cancellationToken).ConfigureAwait(false);

                    if (!_options.UpdateWithoutSubscribers && !_demand.HasSubscribers)
                    {
                        continue;
                    }
                }

                var startedElapsed = _pollingClock.Elapsed;
                var startedUtc     = DateTime.UtcNow;

                if (HasSuspendGap(startedUtc, _lastObservedUtc, startedElapsed, _lastObservedElapsed))
                {
                    _lastCategoryRefreshElapsed.Clear();
                }

                _lastObservedElapsed = startedElapsed;
                _lastObservedUtc     = startedUtc;

                var rediscover = Interlocked.Exchange(ref _rediscoveryRequested, 0) != 0;

                var hardwareKinds = rediscover
                    ? HardwareCategoryUpdateIntervals.HardwareKinds
                    : GetDueHardwareKinds(startedElapsed);

                if (!rediscover && hardwareKinds.Count == 0)
                {
                    await WaitForNextPollingCycleAsync(cancellationToken).ConfigureAwait(false);

                    continue;
                }

                try
                {
                    // Discovery refreshes the complete tree; regular cycles refresh categories at their configured intervals.
                    var snapshot = rediscover
                        ? await _backend.DiscoverHardwareAsync(cancellationToken).ConfigureAwait(false)
                        : await _backend.RefreshHardwareAsync(hardwareKinds, cancellationToken).ConfigureAwait(false);

                    LogDriverState(snapshot);

                    SnapshotUpdated?.Invoke(this, snapshot);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger?.Log(
                        LogLevel.Error,
                        nameof(HardwareMonitorPollingCoordinator),
                        "The hardware polling cycle failed.",
                        ex);
                }
                finally
                {
                    MarkHardwareKindsRefreshed(hardwareKinds, startedElapsed);
                }

                await WaitForNextPollingCycleAsync(cancellationToken).ConfigureAwait(false);
            }
        }

        #endregion

        #region Internal

        /// <summary>
        /// Returns the remaining time until a hardware category is due.
        /// </summary>
        /// <param name="nowElapsed">The current monotonic scheduling time.</param>
        /// <param name="lastRefreshElapsed">The monotonic time of the previous refresh.</param>
        /// <param name="interval">The configured refresh interval.</param>
        /// <returns>The remaining delay, or zero when the category is due.</returns>
        internal static TimeSpan GetRemainingDelay(TimeSpan nowElapsed, TimeSpan lastRefreshElapsed, TimeSpan interval)
        {
            var elapsed = nowElapsed - lastRefreshElapsed;

            return elapsed < TimeSpan.Zero || elapsed >= interval
                 ? TimeSpan.Zero
                 : interval - elapsed;
        }

        /// <summary>
        /// Returns a value indicating whether a suspend gap has been observed.
        /// </summary>
        /// <param name="nowUtc">The current wall-clock time.</param>
        /// <param name="lastUtc">The previous wall-clock time.</param>
        /// <param name="nowElapsed">The current monotonic time.</param>
        /// <param name="lastElapsed">The previous monotonic time.</param>
        /// <returns>Whether the wall clock advanced substantially farther than the monotonic clock.</returns>
        internal static bool HasSuspendGap(
            DateTime nowUtc,
            DateTime lastUtc,
            TimeSpan nowElapsed,
            TimeSpan lastElapsed)
        {
            return (nowUtc - lastUtc) - (nowElapsed - lastElapsed) > s_suspendGapThreshold;
        }

        #endregion

        #region Private

        /// <summary>
        /// Refreshes localized metadata through the backend. Raises the event for a new snapshot.
        /// </summary>
        /// <param name="cancellationToken">Cancels the snapshot refresh.</param>
        private async Task RefreshLocalizedSnapshotAsync(CancellationToken cancellationToken)
        {
            if (_backend is not IHardwareMonitorLocalizedSnapshotBackend localizedBackend)
            {
                return;
            }

            try
            {
                var previous = _backend.CurrentSnapshot;
                var snapshot = await localizedBackend.RefreshLocalizedSnapshotAsync(cancellationToken).ConfigureAwait(false);

                if (snapshot != null && !ReferenceEquals(snapshot, previous))
                {
                    SnapshotRelocalized?.Invoke(this, snapshot);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                _logger?.Log(
                    LogLevel.Error,
                    nameof(HardwareMonitorPollingCoordinator),
                    "The snapshot localization could not be refreshed.",
                    ex);
            }
        }

        /// <summary>
        /// Releases the polling signal when it is not already set.
        /// </summary>
        private void Signal()
        {
            try
            {
                _signal.Release();
            }
            catch (SemaphoreFullException)
            {
            }
        }

        /// <summary>
        /// Returns the hardware categories whose effective interval has elapsed.
        /// </summary>
        /// <param name="nowElapsed">The current monotonic scheduling time.</param>
        /// <returns>The categories that should be refreshed in the current polling cycle.</returns>
        private IReadOnlyList<HardwareKind> GetDueHardwareKinds(TimeSpan nowElapsed)
        {
            return GetScheduledHardwareKinds()
                .Where(hardwareKind =>
                    !_lastCategoryRefreshElapsed.TryGetValue(hardwareKind, out var lastRefreshElapsed)
                 || GetRemainingDelay(nowElapsed, lastRefreshElapsed, GetUpdateInterval(hardwareKind)) == TimeSpan.Zero)
                .ToArray();
        }

        /// <summary>
        /// Returns the categories in the current snapshot, or all configurable categories when the snapshot has none.
        /// </summary>
        /// <returns>The categories that participate in the polling schedule.</returns>
        private IReadOnlyList<HardwareKind> GetScheduledHardwareKinds()
        {
            var hardwareKinds = EnumerateHardwareKinds(_backend.CurrentSnapshot?.Hardware)
                .Where(hardwareKind => hardwareKind != HardwareKind.Unknown)
                .Distinct()
                .ToArray();

            return hardwareKinds.Length == 0
                 ? HardwareCategoryUpdateIntervals.HardwareKinds
                 : hardwareKinds;
        }

        /// <summary>
        /// Returns the effective update interval for one hardware category.
        /// </summary>
        /// <param name="hardwareKind">The hardware category.</param>
        /// <returns>The category override or the default service update interval.</returns>
        private TimeSpan GetUpdateInterval(HardwareKind hardwareKind)
        {
            var intervals = _options.HardwareCategoryUpdateIntervals;

            return HardwareCategoryUpdateIntervals.HardwareKinds.Contains(hardwareKind)
                 ? intervals?.GetInterval(hardwareKind) ?? _options.ServiceUpdateInterval
                 : _options.ServiceUpdateInterval;
        }

        /// <summary>
        /// Enumerates hardware categories recursively through a complete snapshot tree.
        /// </summary>
        /// <param name="hardware">The hardware tree to inspect.</param>
        /// <returns>The categories present in the tree.</returns>
        private static IEnumerable<HardwareKind> EnumerateHardwareKinds(IEnumerable<HardwareModel> hardware)
        {
            if (hardware == null)
            {
                yield break;
            }

            foreach (var item in hardware)
            {
                yield return item.HardwareKind;

                foreach (var hardwareKind in EnumerateHardwareKinds(item.SubHardware))
                {
                    yield return hardwareKind;
                }
            }
        }

        /// <summary>
        /// Records that the selected categories completed a polling attempt.
        /// </summary>
        /// <param name="hardwareKinds">The categories attempted by the polling cycle.</param>
        /// <param name="refreshElapsed">The monotonic cycle start time.</param>
        private void MarkHardwareKindsRefreshed(IEnumerable<HardwareKind> hardwareKinds, TimeSpan refreshElapsed)
        {
            foreach (var hardwareKind in hardwareKinds)
            {
                _lastCategoryRefreshElapsed[hardwareKind] = refreshElapsed;
            }
        }

        /// <summary>
        /// Waits until the next category becomes due or a runtime option change requests an earlier reevaluation.
        /// </summary>
        /// <param name="cancellationToken">A token that signals when the operation should be canceled.</param>
        /// <returns>A task that represents the wait operation.</returns>
        private async Task WaitForNextPollingCycleAsync(CancellationToken cancellationToken)
        {
            var nowElapsed = _pollingClock.Elapsed;

            var delay = GetScheduledHardwareKinds()
                .Select(hardwareKind =>
                {
                    if (!_lastCategoryRefreshElapsed.TryGetValue(hardwareKind, out var lastRefreshElapsed))
                    {
                        return TimeSpan.Zero;
                    }

                    return GetRemainingDelay(nowElapsed, lastRefreshElapsed, GetUpdateInterval(hardwareKind));
                })
                .DefaultIfEmpty(_options.ServiceUpdateInterval)
                .Min();

            if (delay > s_maximumPollingWait)
            {
                delay = s_maximumPollingWait;
            }

            if (delay > TimeSpan.Zero)
            {
                await _signal.WaitAsync(delay, cancellationToken).ConfigureAwait(false);
            }
        }

        /// <summary>
        /// Waits for polling demand or a metadata refresh request.
        /// </summary>
        /// <param name="cancellationToken">A token that signals when the operation should be canceled.</param>
        /// <returns>A task that completes when the loop has work to process.</returns>
        private async Task WaitUntilPollingRequiredAsync(CancellationToken cancellationToken)
        {
            // Recheck polling demand and the metadata refresh flag after every signal.
            while (!_options.UpdateWithoutSubscribers
                && !_demand.HasSubscribers
                && Volatile.Read(ref _localizationRefreshRequested) == 0)
            {
                await _signal.WaitAsync(cancellationToken).ConfigureAwait(false);
            }
        }

        /// <summary>
        /// Logs changes to the driver's reported availability or error.
        /// </summary>
        /// <param name="snapshot">The latest hardware snapshot and driver status.</param>
        private void LogDriverState(HardwareMonitorSnapshot snapshot)
        {
            var driverError = snapshot?.DriverError ?? string.Empty;

            if (string.Equals(driverError, _lastDriverError, StringComparison.Ordinal))
            {
                return;
            }

            if (string.IsNullOrWhiteSpace(driverError))
            {
                if (!string.IsNullOrWhiteSpace(_lastDriverError))
                {
                    _logger?.Log(
                        LogLevel.Info,
                        nameof(HardwareMonitorPollingCoordinator),
                        "The hardware driver is available again.");
                }
            }
            else
            {
                _logger?.Log(
                    LogLevel.Warn,
                    nameof(HardwareMonitorPollingCoordinator),
                    "The hardware driver could not be opened: " + driverError);
            }

            _lastDriverError = driverError;
        }

        #endregion

        #region Events

        /// <summary>
        /// Occurs when snapshot updated.
        /// </summary>
        public event EventHandler<HardwareMonitorSnapshot> SnapshotUpdated;

        /// <summary>
        /// Occurs when the backend produces a snapshot with refreshed localized metadata.
        /// </summary>
        public event EventHandler<HardwareMonitorSnapshot> SnapshotRelocalized;

        #endregion
    }
}

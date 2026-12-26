// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Logging;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;
using BlackSharp.HardwareMonitoring.Service.Backends;
using BlackSharp.HardwareMonitoring.Service.Runtime;
using BlackSharp.HardwareMonitoring.Service.Updates;
using System.Text.Json;

namespace BlackSharp.HardwareMonitoring.Service.Tests.Runtime
{
    /// <summary>
    /// Verifies failure handling and state transitions in long-running service coordinators.
    /// </summary>
    [TestClass]
    public sealed class ServiceRuntimeEdgeTests
    {
        #region Public

        /// <summary>
        /// Verifies polling failures, driver state transitions, signals, and disposal behavior.
        /// </summary>
        [TestMethod]
        public async Task PollingCoordinatorRecoversAndReportsDriverTransitions()
        {
            // Arrange
            var backend = new SequenceBackend();
            var options = new HardwareMonitorServiceOptions
            {
                ServiceUpdateInterval    = TimeSpan.FromMilliseconds(1),
                UpdateWithoutSubscribers = true,
            };
            var logger = new RecordingLogger();

            // Act and assert
            var demand = new TestPollingDemand { HasSubscribers = true };

            Assert.ThrowsExactly<ArgumentNullException>(() => new HardwareMonitorPollingCoordinator(null, options, demand));
            Assert.ThrowsExactly<ArgumentNullException>(() => new HardwareMonitorPollingCoordinator(backend, null, demand));
            Assert.ThrowsExactly<ArgumentNullException>(() => new HardwareMonitorPollingCoordinator(backend, options, null));

            using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(10));

            using var coordinator = new HardwareMonitorPollingCoordinator(backend, options, demand, logger);
            int updateCount = 0;

            coordinator.SnapshotUpdated += (_, _) =>
            {
                if (Interlocked.Increment(ref updateCount) == 3)
                {
                    cancellation.Cancel();
                }
            };

            // Multiple pending signals deliberately exercise semaphore coalescing.
            coordinator.NotifyRuntimeOptionsChanged();
            coordinator.NotifyRuntimeOptionsChanged();
            coordinator.NotifySubscriberChanged();
            coordinator.RequestRediscovery();
            coordinator.RequestRediscovery();

            // Act
            try
            {
                await coordinator.RunAsync(cancellation.Token).WaitAsync(TimeSpan.FromSeconds(15));
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
            {
                // A pending semaphore wait observes cancellation by throwing.
            }

            // Assert
            Assert.AreEqual(3, updateCount);

            Assert.IsGreaterThanOrEqualTo(4, backend.CallCount);

            CollectionAssert.Contains(logger.Levels, LogLevel.Error);
            CollectionAssert.Contains(logger.Levels, LogLevel.Warn );
            CollectionAssert.Contains(logger.Levels, LogLevel.Info );

            coordinator.Dispose();
        }

        /// <summary>
        /// Verifies remote-update coordinator cancellation, reuse, and failure paths.
        /// </summary>
        [TestMethod]
        public async Task RemoteUpdateCoordinatorHandlesInvalidStateAndLauncherFailures()
        {
            // Act and assert
            Assert.ThrowsExactly<ArgumentNullException>(() => new RemoteUpdateCoordinator(null, "status.json"));
            Assert.ThrowsExactly<ArgumentException>(() => new RemoteUpdateCoordinator(new ConfigurableUpdateLauncher(), " "));

            var directory  = Path.Combine(Path.GetTempPath(), "remote-update-coordinator-tests", Guid.NewGuid().ToString("N"));
            var statusPath = Path.Combine(directory, "status.json");
            Directory.CreateDirectory(directory);

            try
            {
                File.WriteAllText(statusPath, "not-json");
                var launcher    = new ConfigurableUpdateLauncher();
                var logger      = new RecordingLogger();
                var coordinator = new RemoteUpdateCoordinator(launcher, statusPath, logger);

                var initial = coordinator.CurrentStatus;

                Assert.AreEqual(RemoteUpdateJobState.None, initial.State);

                Assert.AreSame(initial, await coordinator.CancelAsync(null, CancellationToken.None));

                launcher.CheckResult = new RemoteUpdateStatus
                {
                    State            = RemoteUpdateJobState.NoUpdate,
                    CurrentVersion   = "1.0.0",
                    AvailableVersion = "1.0.0",
                };
                var noUpdate = await coordinator.StartOrGetCurrentAsync(null, CancellationToken.None);

                Assert.AreEqual(RemoteUpdateJobState.NoUpdate, noUpdate.State);

                launcher.CheckResult = new RemoteUpdateStatus
                {
                    State            = RemoteUpdateJobState.UpdateAvailable,
                    CurrentVersion   = "1.0.0",
                    AvailableVersion = "2.0.0",
                };
                var waiting = await coordinator.StartOrGetCurrentAsync(
                    new RemoteUpdateRequest { ClientRequestID = "request", UserCancellationTimeoutSeconds = 999 },
                    CancellationToken.None);

                Assert.AreEqual(RemoteUpdateJobState.WaitingForUser, waiting.State                                                                 );
                Assert.AreEqual(300                                , launcher.LastLaunchRequest.UserCancellationTimeoutSeconds                     );
                Assert.AreEqual(waiting.JobID                      , (await coordinator.StartOrGetCurrentAsync(null, CancellationToken.None)).JobID);
                Assert.AreEqual(waiting.JobID                      , (await coordinator.CheckAsync(null, CancellationToken.None)).JobID            );
                Assert.AreEqual(waiting.JobID                      , (await coordinator.CancelAsync("wrong-job", CancellationToken.None)).JobID    );

                launcher.CancelResult = false;

                Assert.AreEqual(waiting.JobID, (await coordinator.CancelAsync(waiting.JobID, CancellationToken.None)).JobID);

                launcher.CancelResult = true;
                var canceled = await coordinator.CancelAsync(waiting.JobID, CancellationToken.None);

                Assert.AreEqual(RemoteUpdateJobState.Canceled, canceled.State);

                launcher.CheckException = new InvalidOperationException("check failed");
                var checkFailed = await coordinator.CheckAsync(
                    new RemoteUpdateRequest { ClientRequestID = "failed-check", Repair = true },
                    CancellationToken.None);

                Assert.AreEqual(RemoteUpdateJobState.Failed, checkFailed.State  );
                Assert.AreEqual("check failed"             , checkFailed.Message);

                launcher.CheckException  = null;
                launcher.LaunchException = new InvalidOperationException("launch failed");
                launcher.CheckResult     = new RemoteUpdateStatus { State = RemoteUpdateJobState.UpdateAvailable };
                var launchFailed = await coordinator.StartOrGetCurrentAsync(
                    new RemoteUpdateRequest { ClientRequestID = "failed-launch" },
                    CancellationToken.None);

                Assert.AreEqual(RemoteUpdateJobState.Failed, launchFailed.State  );
                Assert.AreEqual("launch failed"            , launchFailed.Message);

                Assert.IsTrue(logger.Levels.Count(level => level == LogLevel.Error) >= 2);

                File.WriteAllText(
                    statusPath,
                    JsonSerializer.Serialize(
                        new RemoteUpdateStatus
                        {
                            State     = RemoteUpdateJobState.Downloading,
                            UpdatedAt = DateTimeOffset.UtcNow.AddMinutes(1),
                        }));

                Assert.AreEqual(RemoteUpdateJobState.Downloading, coordinator.CurrentStatus.State);

                var persistenceFailureLogger = new RecordingLogger();
                var persistenceFailureCoordinator = new RemoteUpdateCoordinator(
                    new ConfigurableUpdateLauncher
                    {
                        CheckResult = new RemoteUpdateStatus { State = RemoteUpdateJobState.NoUpdate },
                    },
                    directory,
                    persistenceFailureLogger);
                await persistenceFailureCoordinator.CheckAsync(null, CancellationToken.None);

                CollectionAssert.Contains(persistenceFailureLogger.Levels, LogLevel.Warn);
            }
            finally
            {
                if (Directory.Exists(directory))
                {
                    Directory.Delete(directory, true);
                }
            }
        }

        /// <summary>
        /// Verifies that a canceled remote update operation persists a terminal state.
        /// Verifies that a later request starts a new job.
        /// </summary>
        /// <param name="cancelLaunch">Whether to cancel the launch or the update check.</param>
        /// <returns>A task that completes when the canceled job and retry have been verified.</returns>
        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public async Task RemoteUpdateCoordinatorAllowsRetryAfterCancellation(bool cancelLaunch)
        {
            // Arrange
            var directory  = Path.Combine(Path.GetTempPath(), "remote-update-coordinator-tests", Guid.NewGuid().ToString("N"));
            var statusPath = Path.Combine(directory, "status.json");
            var request    = new RemoteUpdateRequest { ClientRequestID = "canceled-request" };

            using var cancellation = new CancellationTokenSource();

            var launcher = new ConfigurableUpdateLauncher
            {
                CheckCancellation  = cancelLaunch ? null : cancellation,
                CheckResult        = new RemoteUpdateStatus { State = RemoteUpdateJobState.UpdateAvailable },
                LaunchCancellation = cancelLaunch ? cancellation : null,
            };

            var coordinator = new RemoteUpdateCoordinator(launcher, statusPath);

            try
            {
                // Act
                var error = await Assert.ThrowsExactlyAsync<OperationCanceledException>(() =>
                    cancelLaunch
                        ? coordinator.StartOrGetCurrentAsync(request, cancellation.Token)
                        : coordinator.CheckAsync(request, cancellation.Token));

                var restored = new RemoteUpdateCoordinator(launcher, statusPath);
                var canceled = restored.CurrentStatus;
                launcher.CheckCancellation  = null;
                launcher.LaunchCancellation = null;

                var retry = await restored.StartOrGetCurrentAsync(null, CancellationToken.None);

                // Assert
                Assert.AreEqual(cancellation.Token, error.CancellationToken);
                Assert.AreEqual(RemoteUpdateJobState.Canceled, canceled.State);
                Assert.AreEqual(request.ClientRequestID, canceled.ClientRequestID);

                Assert.IsFalse(canceled.CanCancel);

                Assert.AreEqual(RemoteUpdateJobState.WaitingForUser, retry.State);
                Assert.AreNotEqual(canceled.JobID, retry.JobID);
            }
            finally
            {
                if (Directory.Exists(directory))
                {
                    Directory.Delete(directory, true);
                }
            }
        }

        /// <summary>
        /// Verifies cancellation during backend discovery.
        /// </summary>
        [TestMethod]
        public async Task PollingCoordinatorStopsDuringBackendCancellation()
        {
            // Arrange
            var backend = new SequenceBackend { Block = true };

            using var cancellation = new CancellationTokenSource();

            using var coordinator = new HardwareMonitorPollingCoordinator(
                backend,
                new HardwareMonitorServiceOptions
                {
                    ServiceUpdateInterval    = TimeSpan.FromMinutes(1),
                    UpdateWithoutSubscribers = true,
                },
                new TestPollingDemand { HasSubscribers = true });

            // Act
            var runTask = coordinator.RunAsync(cancellation.Token);

            try
            {
                await backend.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
            }
            finally
            {
                cancellation.Cancel();

                // Assert
                await runTask.WaitAsync(TimeSpan.FromSeconds(5));
            }
        }

        /// <summary>
        /// Verifies that category overrides produce independent polling schedules.
        /// </summary>
        [TestMethod]
        public async Task PollingCoordinatorUsesCategorySpecificUpdateIntervals()
        {
            // Arrange
            var backend = new SequenceBackend
            {
                SimulateFailures = false,
                SnapshotHardware = new[]
                {
                    new HardwareModel { HardwareID = "CPU"    , Name = "CPU"    , HardwareKind = HardwareKind.CPU     },
                    new HardwareModel { HardwareID = "Storage", Name = "Storage", HardwareKind = HardwareKind.Storage },
                },
            };

            var options = new HardwareMonitorServiceOptions
            {
                ServiceUpdateInterval = TimeSpan.FromMinutes(1),
                HardwareCategoryUpdateIntervals = new HardwareCategoryUpdateIntervals
                {
                    CPU     = TimeSpan.FromMilliseconds(10),
                    Storage = TimeSpan.FromMinutes(1),
                },
                UpdateWithoutSubscribers = true,
            };

            using var cancellation = new CancellationTokenSource();

            using var coordinator  = new HardwareMonitorPollingCoordinator(
                backend,
                options,
                new TestPollingDemand { HasSubscribers = true });

            var runTask = coordinator.RunAsync(cancellation.Token);

            // Act
            try
            {
                await backend.CPUOnlyRefreshCompletion.Task.WaitAsync(TimeSpan.FromSeconds(5));

                options.HardwareCategoryUpdateIntervals = new HardwareCategoryUpdateIntervals
                {
                    CPU     = TimeSpan.FromMilliseconds(10),
                    Storage = TimeSpan.FromMilliseconds(1),
                };

                coordinator.NotifyRuntimeOptionsChanged();

                await backend.StorageRefreshCompletion.Task.WaitAsync(TimeSpan.FromSeconds(5));
            }
            finally
            {
                cancellation.Cancel();

                try
                {
                    await runTask.WaitAsync(TimeSpan.FromSeconds(5));
                }
                catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
                {
                }
            }

            var calls = backend.CategoryCalls.ToArray();
            var storageCallIndex = Array.FindIndex(calls, call => call.Contains(HardwareKind.Storage));

            // Assert
            Assert.IsGreaterThan(0, storageCallIndex);

            Assert.IsTrue(calls.Take(storageCallIndex).Any(call =>
                call.Contains(HardwareKind.CPU) && !call.Contains(HardwareKind.Storage)));
        }

        /// <summary>
        /// Verifies that the polling coordinator handles clock changes and suspend gaps.
        /// </summary>
        [TestMethod]
        public void PollingCoordinatorHandlesClockChangesAndSuspendGaps()
        {
            // Arrange
            var interval    = TimeSpan.FromSeconds(1);
            var lastElapsed = TimeSpan.FromSeconds(10);
            var nowElapsed  = lastElapsed + TimeSpan.FromMilliseconds(500);
            var lastUtc     = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

            // Act
            var remainingAfterClockRollback = HardwareMonitorPollingCoordinator.GetRemainingDelay(nowElapsed, lastElapsed, interval);

            var rollbackLooksLikeSuspend    = HardwareMonitorPollingCoordinator.HasSuspendGap(lastUtc.AddHours(-1), lastUtc, nowElapsed, lastElapsed);
            var linuxSuspendGap             = HardwareMonitorPollingCoordinator.HasSuspendGap(lastUtc.AddHours( 1), lastUtc, nowElapsed, lastElapsed);

            var windowsRemainingAfterResume = HardwareMonitorPollingCoordinator.GetRemainingDelay(lastElapsed + TimeSpan.FromHours(1), lastElapsed, interval);

            // Assert
            Assert.AreEqual(TimeSpan.FromMilliseconds(500), remainingAfterClockRollback);

            Assert.IsFalse(rollbackLooksLikeSuspend);
            Assert.IsTrue(linuxSuspendGap);

            Assert.AreEqual(TimeSpan.Zero, windowsRemainingAfterResume);
        }

        #endregion

        #region Nested Types

        sealed class ConfigurableUpdateLauncher : IRemoteUpdateLauncher
        {
            #region Properties

            public bool CancelResult { get; set; } = true;

            /// <summary>
            /// Gets or sets the source canceled when the launcher checks for updates.
            /// </summary>
            public CancellationTokenSource CheckCancellation { get; set; }

            public Exception CheckException { get; set; }

            public RemoteUpdateStatus CheckResult { get; set; } = new();

            /// <summary>
            /// Gets or sets the source canceled when the launcher receives a launch request.
            /// </summary>
            public CancellationTokenSource LaunchCancellation { get; set; }

            public Exception LaunchException { get; set; }

            public RemoteUpdateRequest LastLaunchRequest { get; private set; }

            #endregion

            #region Public

            public Task<bool> CancelAsync(string jobID, CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();

                return Task.FromResult(CancelResult);
            }

            public Task<RemoteUpdateStatus> CheckAsync(RemoteUpdateRequest request, CancellationToken cancellationToken)
            {
                CheckCancellation?.Cancel();
                cancellationToken.ThrowIfCancellationRequested();

                if (CheckException != null)
                {
                    throw CheckException;
                }

                return Task.FromResult(CheckResult);
            }

            public Task LaunchAsync(RemoteUpdateRequest request, string jobID, CancellationToken cancellationToken)
            {
                LaunchCancellation?.Cancel();
                cancellationToken.ThrowIfCancellationRequested();
                LastLaunchRequest = request;

                if (LaunchException != null)
                {
                    throw LaunchException;
                }

                return Task.CompletedTask;
            }

            #endregion
        }

        /// <summary>
        /// Records the severity of service log events.
        /// </summary>
        sealed class RecordingLogger : ILogger
        {
            #region Properties

            /// <summary>
            /// Gets the log levels in the order they were received.
            /// </summary>
            public List<LogLevel> Levels { get; } = new();

            #endregion

            #region Public

            /// <inheritdoc/>
            public void Log(LogLevel level, string source, string message, Exception exception = null)
            {
                Levels.Add(level);
            }

            #endregion
        }

        /// <summary>
        /// Simulates a backend that returns a sequence of snapshots, optionally blocking or failing on demand.
        /// </summary>
        sealed class SequenceBackend : IHardwareMonitorBackend
        {
            #region Properties

            public bool Block { get; set; }

            public bool SimulateFailures { get; set; } = true;

            public int CallCount { get; private set; }

            public List<IReadOnlyList<HardwareKind>> CategoryCalls { get; } = new();

            public HardwareMonitorSnapshot CurrentSnapshot { get; private set; } = HardwareMonitorSnapshot.Empty;

            public IReadOnlyList<HardwareModel> SnapshotHardware { get; set; } = Array.Empty<HardwareModel>();

            public HardwareMonitorHardwareOptions HardwareOptions { get; set; } = new();

            public string ID => "Sequence";

            public bool IncludeHiddenSensors { get; set; }

            public TimeSpan RediscoveryInterval { get; set; }

            public TaskCompletionSource<bool> Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

            public TaskCompletionSource<bool> CPUOnlyRefreshCompletion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

            public TaskCompletionSource<bool> StorageRefreshCompletion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

            #endregion

            #region Public

            public Task<HardwareMonitorSnapshot> DiscoverHardwareAsync(CancellationToken cancellationToken)
            {
                return NextAsync(cancellationToken);
            }

            public void Dispose()
            {
            }

            public Task<HardwareMonitorReportResult> GetHardwareReportAsync(
                HardwareMonitorReportKind reportKind,
                CancellationToken cancellationToken)
            {
                throw new NotSupportedException();
            }

            /// <inheritdoc/>
            public Task<HardwareMonitorReportResult> GetHardwareReportAsync(HardwareMonitorReportOptions options, CancellationToken cancellationToken)
            {
                throw new NotSupportedException();
            }

            /// <inheritdoc/>
            public Task<ACPITableSnapshot> GetACPITablesAsync(CancellationToken cancellationToken)
            {
                return Task.FromResult(new ACPITableSnapshot());
            }

            public void RecordHardwareUpdateDelivery(bool isDelta, string fullSnapshotReason = null)
            {
            }

            public Task<HardwareMonitorSnapshot> RefreshHardwareAsync(CancellationToken cancellationToken)
            {
                return NextAsync(cancellationToken);
            }

            /// <inheritdoc/>
            public Task<HardwareMonitorSnapshot> RefreshHardwareAsync(
                IReadOnlyCollection<HardwareKind> hardwareKinds,
                CancellationToken cancellationToken)
            {
                lock (CategoryCalls)
                {
                    CategoryCalls.Add(hardwareKinds.ToArray());
                }

                if (hardwareKinds.Contains(HardwareKind.CPU) && !hardwareKinds.Contains(HardwareKind.Storage))
                {
                    CPUOnlyRefreshCompletion.TrySetResult(true);
                }

                if (hardwareKinds.Contains(HardwareKind.Storage))
                {
                    StorageRefreshCompletion.TrySetResult(true);
                }

                return RefreshHardwareAsync(cancellationToken);
            }

            public Task<HardwareMonitorCommandResult> TrySetAutomaticFanControlAsync(
                string hardwareID,
                string controlID,
                CancellationToken cancellationToken)
            {
                throw new NotSupportedException();
            }

            public Task<HardwareMonitorCommandResult> TrySetManualFanDutyPercentAsync(
                string hardwareID,
                string controlID,
                int dutyPercent,
                CancellationToken cancellationToken)
            {
                throw new NotSupportedException();
            }

            #endregion

            #region Private

            private async Task<HardwareMonitorSnapshot> NextAsync(CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();
                CallCount++;
                Started.TrySetResult(true);

                if (Block)
                {
                    await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
                }

                if (SimulateFailures && CallCount == 1)
                {
                    throw new InvalidOperationException("poll failed");
                }

                CurrentSnapshot = new HardwareMonitorSnapshot
                {
                    SnapshotRevision = CallCount,
                    DriverError      = SimulateFailures && CallCount < 4 ? "driver unavailable" : string.Empty,
                    Hardware         = SnapshotHardware,
                };

                return CurrentSnapshot;
            }

            #endregion
        }

        #endregion
    }
}

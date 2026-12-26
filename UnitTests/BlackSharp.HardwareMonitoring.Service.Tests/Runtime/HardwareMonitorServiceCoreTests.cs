// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;
using BlackSharp.HardwareMonitoring.Service.Backends;
using BlackSharp.HardwareMonitoring.Service.Hosting;
using BlackSharp.HardwareMonitoring.Service.Runtime;
using BlackSharp.HardwareMonitoring.Service.Updates;
using System.Text.Json;

namespace BlackSharp.HardwareMonitoring.Service.Tests.Runtime
{
    /// <summary>
    /// Verifies the behavior of hardware monitor service core.
    /// </summary>
    [TestClass]
    public sealed class HardwareMonitorServiceCoreTests
    {
        #region Public

        /// <summary>
        /// Verifies that backend registry creates backend case insensitively.
        /// </summary>
        [TestMethod]
        public void BackendRegistryCreatesBackendCaseInsensitively()
        {
            // Arrange
            var backend  = new TestBackend("test");
            var registry = new HardwareMonitorBackendRegistry([ new TestBackendFactory(backend), ]);

            // Act
            var created = registry.Create("TEST", new HardwareMonitorServiceOptions());

            // Assert
            Assert.AreSame(backend, created);

            Assert.IsTrue(registry.IsRegistered("Test"));

            Assert.IsFalse(registry.IsRegistered(null));

            Assert.ThrowsExactly<InvalidOperationException>(() => registry.Create("missing", new HardwareMonitorServiceOptions()));
            Assert.ThrowsExactly<ArgumentNullException>(() => new HardwareMonitorBackendRegistry(null));

            Assert.AreEqual(HardwareMonitoringCulture.DefaultName, HardwareMonitoringCulture.Normalize(null)                    );
            Assert.AreEqual(HardwareMonitoringCulture.DefaultName, HardwareMonitoringCulture.Normalize("invalid culture name !"));
            Assert.AreEqual("en-US"                              , HardwareMonitoringCulture.Normalize("en-us")                 );
        }

        /// <summary>
        /// Verifies that polling continues by default when the subscription count is zero.
        /// </summary>
        /// <returns>The result of the default polling behavior.</returns>
        [TestMethod]
        public async Task PollingRunsWithoutSubscribersByDefault()
        {
            // Arrange
            var backend = new TestBackend("test");
            var options = new HardwareMonitorServiceOptions
            {
                ServiceUpdateInterval    = TimeSpan.FromMinutes(1),
                UpdateWithoutSubscribers = true,
            };

            using var cancellation = new CancellationTokenSource();

            using var coordinator = new HardwareMonitorPollingCoordinator(
                backend,
                options,
                new TestPollingDemand());

            var runTask = coordinator.RunAsync(cancellation.Token);

            try
            {
                // Act
                await backend.FirstUpdate.Task.WaitAsync(TimeSpan.FromSeconds(5));

                // Assert
                Assert.AreEqual(1, backend.DiscoveryCount);
            }
            finally
            {
                await StopPollingAsync(cancellation, runTask);
            }
        }

        /// <summary>
        /// Verifies that polling waits for subscriber when configured.
        /// </summary>
        /// <returns>A task that completes when the test finishes.</returns>
        [TestMethod]
        public async Task PollingWaitsForSubscriberWhenConfigured()
        {
            // Arrange
            var demand  = new TestPollingDemand();
            var backend = new TestBackend("test");

            var options = new HardwareMonitorServiceOptions
            {
                ServiceUpdateInterval    = TimeSpan.FromMinutes(1),
                UpdateWithoutSubscribers = false,
            };

            using var cancellation = new CancellationTokenSource();

            using var coordinator  = new HardwareMonitorPollingCoordinator(
                backend,
                options,
                demand);

            // Act
            var runTask = coordinator.RunAsync(cancellation.Token);

            try
            {
                // Assert
                Assert.IsFalse(backend.FirstUpdate.Task.IsCompleted);

                // Act
                demand.HasSubscribers = true;
                coordinator.NotifySubscriberChanged();

                await backend.FirstUpdate.Task.WaitAsync(TimeSpan.FromSeconds(5));

                // Assert
                Assert.AreEqual(1, backend.DiscoveryCount);
            }
            finally
            {
                await StopPollingAsync(cancellation, runTask);
            }
        }

        /// <summary>
        /// Verifies that history recording and warning rules leave polling stopped when there are no subscribers.
        /// </summary>
        [TestMethod]
        public async Task RecordingAndWarningsDoNotStartPollingWithoutSubscriber()
        {
            // Arrange
            var backend = new TestBackend("test");

            var options = new HardwareMonitorServiceOptions
            {
                UpdateWithoutSubscribers = false,
                SensorHistoryRecording   = new SensorHistoryRecordingOptions
                {
                    Enabled = true,
                },
                SensorWarningRules = new List<SensorWarningRule>
                {
                    new SensorWarningRule
                    {
                        HardwareID = "hardware",
                        SensorID   = "sensor",
                        Threshold  = 80,
                    },
                },
            };
            using var cancellation = new CancellationTokenSource();
            using var coordinator = new HardwareMonitorPollingCoordinator(backend, options, new TestPollingDemand());

            // Act
            var runTask = coordinator.RunAsync(cancellation.Token);

            try
            {
                // Assert
                Assert.IsFalse(backend.FirstUpdate.Task.IsCompleted);

                Assert.AreEqual(0, backend.DiscoveryCount);
            }
            finally
            {
                await StopPollingAsync(cancellation, runTask);
            }
        }

        /// <summary>
        /// Verifies that remote update coordinator persists and launches available update.
        /// </summary>
        /// <returns>A task that completes when the test finishes.</returns>
        [TestMethod]
        public async Task RemoteUpdateCoordinatorPersistsAndLaunchesAvailableUpdate()
        {
            // Arrange
            var workingDirectory = Path.Combine(
                Path.GetTempPath(),
                "BlackSharp.HardwareMonitoring.Service.Tests",
                Guid.NewGuid().ToString("N"));

            // Act
            var statusPath = Path.Combine(workingDirectory, "update-status.json");

            // Assert
            try
            {
                var launcher    = new TestRemoteUpdateLauncher();
                var coordinator = new RemoteUpdateCoordinator(launcher, statusPath);

                var request = new RemoteUpdateRequest
                {
                    ClientRequestID                = "request-1",
                    UserCancellationTimeoutSeconds = 45,
                };

                var status = await coordinator.StartOrGetCurrentAsync(request, CancellationToken.None);

                Assert.AreEqual(RemoteUpdateJobState.WaitingForUser, status.State               );
                Assert.AreEqual("request-1"                        , status.ClientRequestID     );
                Assert.AreEqual(45                                 , launcher.LastTimeoutSeconds);

                Assert.IsTrue(File.Exists(statusPath));
            }
            finally
            {
                if (Directory.Exists(workingDirectory))
                {
                    Directory.Delete(workingDirectory, true);
                }
            }
        }

        /// <summary>
        /// Verifies that remote update coordinator reads updater progress from the persisted status.
        /// </summary>
        /// <returns>
        /// The value produced by remote update coordinator reads updater progress from the persisted status.
        /// </returns>
        [TestMethod]
        public async Task RemoteUpdateCoordinatorReadsUpdaterProgressFromThePersistedStatus()
        {
            // Arrange
            var workingDirectory = Path.Combine(
                Path.GetTempPath(),
                "BlackSharp.HardwareMonitoring.Service.Tests",
                Guid.NewGuid().ToString("N"));

            // Act
            var statusPath = Path.Combine(workingDirectory, "update-status.json");

            // Assert
            try
            {
                var coordinator = new RemoteUpdateCoordinator(new TestRemoteUpdateLauncher(), statusPath);
                var started = await coordinator.StartOrGetCurrentAsync(
                    new RemoteUpdateRequest
                    {
                        ClientRequestID = "progress-request",
                    },
                    CancellationToken.None);
                var progress = new RemoteUpdateStatus
                {
                    JobID            = started.JobID,
                    ClientRequestID  = started.ClientRequestID,
                    State            = RemoteUpdateJobState.Downloading,
                    ProgressPercent  = 42,
                    Message          = "Downloading",
                    CurrentVersion   = started.CurrentVersion,
                    AvailableVersion = started.AvailableVersion,
                    CanCancel        = true,
                    UpdatedAt        = started.UpdatedAt.AddSeconds(1),
                };

                File.WriteAllText(statusPath, JsonSerializer.Serialize(progress));

                var observed = coordinator.CurrentStatus;

                Assert.AreEqual(RemoteUpdateJobState.Downloading, observed.State          );
                Assert.AreEqual(42                              , observed.ProgressPercent);
                Assert.AreEqual(started.JobID                   , observed.JobID          );
            }
            finally
            {
                if (Directory.Exists(workingDirectory))
                {
                    Directory.Delete(workingDirectory, true);
                }
            }
        }

        #endregion

        #region Private

        /// <summary>
        /// Requests polling cancellation and waits for the loop to exit.
        /// </summary>
        /// <param name="cancellation">The polling cancellation source.</param>
        /// <param name="runTask">The active polling task.</param>
        private static async Task StopPollingAsync(CancellationTokenSource cancellation, Task runTask)
        {
            cancellation.Cancel();

            try
            {
                await runTask.WaitAsync(TimeSpan.FromSeconds(5));
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
            {
                // In-flight waits can report cancellation when the loop stops.
            }
        }

        #endregion

        #region Nested Types

        /// <summary>
        /// Provides the test backend implementation used by the hardware monitoring system.
        /// </summary>
        sealed class TestBackend : IHardwareMonitorBackend
        {
            #region Constructor

            /// <summary>
            /// Initializes a new instance of the <see cref="TestBackend"/> class.
            /// </summary>
            /// <param name="id">The stable identifier associated with the target object.</param>
            public TestBackend(string id)
            {
                ID = id;
            }

            #endregion

            #region Properties

            /// <inheritdoc/>
            public HardwareMonitorSnapshot CurrentSnapshot { get; private set; } = HardwareMonitorSnapshot.Empty;

            /// <summary>
            /// Gets or sets the discovery count.
            /// </summary>
            public int DiscoveryCount { get; private set; }

            /// <summary>
            /// Gets the first update.
            /// </summary>
            public TaskCompletionSource<bool> FirstUpdate { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

            /// <inheritdoc/>
            public HardwareMonitorHardwareOptions HardwareOptions { get; set; } = new();

            /// <inheritdoc/>
            public string ID { get; }

            /// <inheritdoc/>
            public bool IncludeHiddenSensors { get; set; }

            /// <inheritdoc/>
            public TimeSpan RediscoveryInterval { get; set; }

            #endregion

            #region Public

            /// <inheritdoc/>
            public Task<HardwareMonitorSnapshot> DiscoverHardwareAsync(CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();
                ++DiscoveryCount;
                CurrentSnapshot = new HardwareMonitorSnapshot
                {
                    SnapshotRevision = DiscoveryCount,
                };

                FirstUpdate.TrySetResult(true);

                return Task.FromResult(CurrentSnapshot);
            }

            /// <inheritdoc/>
            public void Dispose()
            {
            }

            /// <inheritdoc/>
            public Task<HardwareMonitorReportResult> GetHardwareReportAsync(
                HardwareMonitorReportKind reportKind,
                CancellationToken cancellationToken)
            {
                return GetHardwareReportAsync(new HardwareMonitorReportOptions { ReportKind = reportKind }, cancellationToken);
            }

            /// <inheritdoc/>
            public Task<HardwareMonitorReportResult> GetHardwareReportAsync(
                HardwareMonitorReportOptions options,
                CancellationToken cancellationToken)
            {
                return Task.FromResult(new HardwareMonitorReportResult
                {
                    ReportKind = options.ReportKind,
                    Snapshot   = CurrentSnapshot,
                });
            }

            /// <inheritdoc/>
            public Task<ACPITableSnapshot> GetACPITablesAsync(CancellationToken cancellationToken)
            {
                return Task.FromResult(new ACPITableSnapshot());
            }

            /// <inheritdoc/>
            public void RecordHardwareUpdateDelivery(bool isDelta, string fullSnapshotReason = null)
            {
            }

            /// <inheritdoc/>
            public Task<HardwareMonitorSnapshot> RefreshHardwareAsync(CancellationToken cancellationToken)
            {
                return DiscoverHardwareAsync(cancellationToken);
            }

            /// <inheritdoc/>
            public Task<HardwareMonitorSnapshot> RefreshHardwareAsync(
                IReadOnlyCollection<HardwareKind> hardwareKinds,
                CancellationToken cancellationToken)
            {
                return RefreshHardwareAsync(cancellationToken);
            }

            /// <inheritdoc/>
            public Task<HardwareMonitorCommandResult> TrySetAutomaticFanControlAsync(
                string hardwareID,
                string controlID,
                CancellationToken cancellationToken)
            {
                return Task.FromResult(HardwareMonitorCommandResult.Failed("Not supported."));
            }

            /// <inheritdoc/>
            public Task<HardwareMonitorCommandResult> TrySetManualFanDutyPercentAsync(
                string hardwareID,
                string controlID,
                int dutyPercent,
                CancellationToken cancellationToken)
            {
                return Task.FromResult(HardwareMonitorCommandResult.Failed("Not supported."));
            }

            #endregion
        }

        /// <summary>
        /// Creates test backend instances from the available platform data.
        /// </summary>
        sealed class TestBackendFactory : IHardwareMonitorBackendFactory
        {
            #region Constructor

            /// <summary>
            /// Initializes a new instance of the <see cref="TestBackendFactory"/> class.
            /// </summary>
            /// <param name="backend">The hardware access backend used to execute the operation.</param>
            public TestBackendFactory(IHardwareMonitorBackend backend)
            {
                _backend = backend;
            }

            #endregion

            #region Fields

            /// <summary>
            /// Stores the backend state associated with this instance.
            /// </summary>
            readonly IHardwareMonitorBackend _backend;

            #endregion

            #region Properties

            /// <inheritdoc/>
            public string ID => _backend.ID;

            #endregion

            #region Public

            /// <inheritdoc/>
            public IHardwareMonitorBackend Create(HardwareMonitorServiceOptions options)
            {
                return _backend;
            }

            #endregion
        }

        /// <summary>
        /// Provides the test remote update launcher implementation used by the hardware monitoring system.
        /// </summary>
        sealed class TestRemoteUpdateLauncher : IRemoteUpdateLauncher
        {
            #region Properties

            /// <summary>
            /// Gets or sets the last timeout seconds.
            /// </summary>
            public int LastTimeoutSeconds { get; private set; }

            #endregion

            #region Public

            /// <inheritdoc/>
            public Task<bool> CancelAsync(string jobID, CancellationToken cancellationToken)
            {
                return Task.FromResult(true);
            }

            /// <inheritdoc/>
            public Task<RemoteUpdateStatus> CheckAsync(
                RemoteUpdateRequest request,
                CancellationToken cancellationToken)
            {
                return Task.FromResult(
                    new RemoteUpdateStatus
                    {
                        State            = RemoteUpdateJobState.UpdateAvailable,
                        CurrentVersion   = "1.0.0",
                        AvailableVersion = "2.0.0",
                        UpdatedAt        = DateTimeOffset.UtcNow,
                    });
            }

            /// <inheritdoc/>
            public Task LaunchAsync(RemoteUpdateRequest request, string jobID, CancellationToken cancellationToken)
            {
                LastTimeoutSeconds = request.UserCancellationTimeoutSeconds;

                return Task.CompletedTask;
            }

            #endregion
        }

        #endregion
    }
}

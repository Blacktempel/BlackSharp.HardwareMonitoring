// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.ApplicationUpdates.CommandLine;
using BlackSharp.HardwareMonitoring.ApplicationUpdates.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Protocol.Messages;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;
using BlackSharp.HardwareMonitoring.Service.Backends;
using BlackSharp.HardwareMonitoring.Service.Hosting;
using BlackSharp.HardwareMonitoring.Service.Tests.Hosting;
using BlackSharp.HardwareMonitoring.Service.Updates;
using System.Diagnostics;
using System.Net;
using System.Reflection;

namespace BlackSharp.HardwareMonitoring.Service.Tests.Infrastructure
{
    /// <summary>
    /// Verifies the process-launch boundary used by service updates.
    /// </summary>
    [TestClass]
    public sealed class ServiceInfrastructureTests
    {
        #region Public

        /// <summary>
        /// Verifies that canceling the wait does not complete the operation being observed.
        /// </summary>
        [TestMethod]
        public async Task CompatibilityWaitCancelsObserversWithoutCompletingTheSource()
        {
            // Arrange
            using var cancellation = new CancellationTokenSource();
            var source             = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);

            // Act
            var waitWithResult = ServiceFrameworkCompatibility.WaitAsync(source.Task, cancellation.Token);
            var wait           = ServiceFrameworkCompatibility.WaitAsync((Task)source.Task, cancellation.Token);
            cancellation.Cancel();

            // Assert
            var genericCancellation = await Assert.ThrowsExactlyAsync<OperationCanceledException>(() => waitWithResult);
            var waitCancellation    = await Assert.ThrowsExactlyAsync<OperationCanceledException>(() => wait);

            Assert.AreEqual(cancellation.Token, genericCancellation.CancellationToken);
            Assert.AreEqual(cancellation.Token, waitCancellation.CancellationToken);
            Assert.IsFalse(source.Task.IsCompleted);
        }

        /// <summary>
        /// Verifies that waits retain the result or original fault of a completed operation.
        /// </summary>
        [TestMethod]
        public async Task CompatibilityWaitPreservesCompletedResultsAndFaults()
        {
            // Arrange
            var source  = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
            var failure = new IOException("Simulated I/O failure.");

            // Act
            var pendingResult = ServiceFrameworkCompatibility.WaitAsync(source.Task, CancellationToken.None);
            source.SetResult(42);

            // Assert
            Assert.AreEqual(42, await pendingResult);
            Assert.AreEqual(42, await ServiceFrameworkCompatibility.WaitAsync(source.Task, CancellationToken.None));

            var exception = await Assert.ThrowsExactlyAsync<IOException>(() =>
                ServiceFrameworkCompatibility.WaitAsync(Task.FromException(failure), CancellationToken.None));

            Assert.AreSame(failure, exception);
        }

        /// <summary>
        /// Verifies launcher metadata validation and cancellation marker handling.
        /// </summary>
        [TestMethod]
        public async Task RemoteUpdateLauncherValidatesAndCreatesCancellationMarkers()
        {
            // Arrange
            var directory  = Path.Combine(Path.GetTempPath(), "hardware-monitor-launcher-tests", Guid.NewGuid().ToString("N"));
            var statusPath = Path.Combine(directory, "status.json");

            // Act and assert
            try
            {
                Assert.ThrowsExactly<ArgumentException>(() => new HardwareMonitorRemoteUpdateLauncher(" ", CreateProduct()));
                Assert.ThrowsExactly<ArgumentNullException>(() => new HardwareMonitorRemoteUpdateLauncher(statusPath, null));

                foreach (var missingProperty in new[] { "Owner", "Repository", "ProductToken", "UpdaterAssemblyName", "UpdaterExecutableName" })
                {
                    Assert.ThrowsExactly<ArgumentException>(() =>
                        new HardwareMonitorRemoteUpdateLauncher(statusPath, CreateProduct(missingProperty)));
                }

                var launcher = new HardwareMonitorRemoteUpdateLauncher(statusPath, CreateProduct());

                Assert.IsFalse(await launcher.CancelAsync(string.Empty, CancellationToken.None));

                Assert.IsTrue(await launcher.CancelAsync("job-1", CancellationToken.None));

                var cancellationPath = statusPath + ".job-1.cancel";

                Assert.IsTrue(File.Exists(cancellationPath));
                Assert.IsTrue(DateTimeOffset.TryParse(File.ReadAllText(cancellationPath), out _));

                using var cancellation = new CancellationTokenSource();

                cancellation.Cancel();
                await Assert.ThrowsAsync<OperationCanceledException>(() => launcher.CancelAsync("job", cancellation.Token));
                await Assert.ThrowsAsync<OperationCanceledException>(() => launcher.LaunchAsync(null, "job", cancellation.Token));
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
        /// Verifies updater executable selection, command-line options and missing-updater reporting.
        /// </summary>
        [TestMethod]
        public async Task RemoteUpdateLauncherSelectsAvailableUpdaterForms()
        {
            // Arrange
            var directory        = Path.Combine(Path.GetTempPath(), "hardware-monitor-launch-tests", Guid.NewGuid().ToString("N"));
            var statusPath       = Path.Combine(directory, "status.json");
            var updaterAssembly  = Path.Combine(directory, "updater.dll");
            var updaterAppHost   = Path.Combine(directory, "updater.exe");
            var applicationPath  = Path.Combine(directory, "application.exe");

            Directory.CreateDirectory(directory);

            try
            {
                File.WriteAllBytes(updaterAssembly, Array.Empty<byte>());
                File.WriteAllBytes(applicationPath, Array.Empty<byte>());

                var missingProduct = CreateProduct(
                    updaterAssemblyName: Path.Combine(directory, "missing-updater.dll"),
                    updaterExecutableName: updaterAppHost);

                var missingLauncher = new HardwareMonitorRemoteUpdateLauncher(statusPath, missingProduct);

                // Act and assert
                await Assert.ThrowsExactlyAsync<FileNotFoundException>(() =>
                    missingLauncher.LaunchAsync(new RemoteUpdateRequest(), "missing", CancellationToken.None));

                var product  = CreateProduct(updaterAssemblyName: updaterAssembly, updaterExecutableName: updaterAppHost);
                var launcher = new HardwareMonitorRemoteUpdateLauncher(statusPath, product);

                var assemblyStart = launcher.CreateUpdaterStartInfo(
                    new RemoteUpdateRequest
                    {
                        Repair                         = true,
                        UserCancellationTimeoutSeconds = 1,
                    },
                    "assembly-job");

                Assert.AreEqual("dotnet", assemblyStart.FileName);
                Assert.IsFalse(assemblyStart.UseShellExecute);

                AssertProcessArgument(assemblyStart, updaterAssembly);
                AssertProcessArgument(assemblyStart, UpdateCommandLine.StartRemoteUpdateArg);
                AssertProcessArgument(assemblyStart, UpdateCommandLine.RepairArg);
                AssertProcessArgument(assemblyStart, $"{UpdateCommandLine.UserCancellationTimeoutArg}=5");

                File.WriteAllBytes(updaterAppHost, Array.Empty<byte>());

                var executableStart = launcher.CreateUpdaterStartInfo(
                    new RemoteUpdateRequest { UserCancellationTimeoutSeconds = 500 },
                    "executable-job");

                Assert.AreEqual(updaterAppHost, executableStart.FileName);
                Assert.IsFalse(executableStart.UseShellExecute);

                AssertProcessArgument(executableStart, $"{UpdateCommandLine.UserCancellationTimeoutArg}=300");
                AssertProcessArgument(executableStart, $"{UpdateCommandLine.RemoteUpdateStatusPathArg}={statusPath}");

                var applicationExecutableLauncher = new HardwareMonitorRemoteUpdateLauncher(
                    statusPath,
                    CreateProduct(applicationExecutableName: applicationPath));

                Assert.AreEqual(applicationPath, InvokeLauncherPath(applicationExecutableLauncher, "ResolveApplicationPath"));

                var applicationAssemblyPath = typeof(HardwareMonitorRemoteUpdateLauncher).Assembly.Location;
                var applicationAssemblyLauncher = new HardwareMonitorRemoteUpdateLauncher(
                    statusPath,
                    CreateProduct(
                        applicationAssemblyName: applicationAssemblyPath,
                        applicationExecutableName: "missing-application.exe"));

                Assert.AreEqual(applicationAssemblyPath, InvokeLauncherPath(applicationAssemblyLauncher, "ResolveApplicationPath"));

                var missingApplicationLauncher = new HardwareMonitorRemoteUpdateLauncher(statusPath, CreateProduct());
                var invocationException = Assert.ThrowsExactly<TargetInvocationException>(() =>
                    InvokeLauncherPath(missingApplicationLauncher, "ResolveApplicationPath"));

                Assert.IsInstanceOfType<FileNotFoundException>(invocationException.InnerException);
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
        /// Checks the server constructor's required dependencies and option defaults.
        /// Startup rejects invalid option values.
        /// </summary>
        [TestMethod]
        public async Task TcpServerValidatesConstructionAndStartupOptions()
        {
            // Arrange
            var factory  = new MinimalBackendFactory("backend");
            var launcher = new MinimalUpdateLauncher();
            using var localListener = new TestLocalListener();

            // Act and assert
            Assert.ThrowsExactly<ArgumentNullException>(() =>
                new HardwareMonitorTcpServer(null, new[] { factory }, localListener, remoteUpdateLauncher: launcher));
            Assert.ThrowsExactly<ArgumentNullException>(() =>
                new HardwareMonitorTcpServer(CreateServerOptions(string.Empty), null, localListener, remoteUpdateLauncher: launcher));
            Assert.ThrowsExactly<ArgumentNullException>(() =>
                new HardwareMonitorTcpServer(CreateServerOptions(string.Empty), new[] { factory }, null, remoteUpdateLauncher: launcher));
            Assert.ThrowsExactly<InvalidOperationException>(() =>
                new HardwareMonitorTcpServer(CreateServerOptions(string.Empty), Array.Empty<IHardwareMonitorBackendFactory>(), localListener, remoteUpdateLauncher: launcher));
            Assert.ThrowsExactly<InvalidOperationException>(() =>
                new HardwareMonitorTcpServer(
                    CreateServerOptions(string.Empty),
                    new IHardwareMonitorBackendFactory[] { factory, new MinimalBackendFactory("other") },
                    localListener,
                    remoteUpdateLauncher: launcher));
            Assert.ThrowsExactly<ArgumentNullException>(() =>
                new HardwareMonitorTcpServer(CreateServerOptions(string.Empty), new[] { factory }, localListener));

            var directory = Path.Combine(Path.GetTempPath(), "hardware-monitor-server-validation", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);

            try
            {
                var defaultOptions = CreateServerOptions(Path.Combine(directory, "defaults.json"));
                defaultOptions.ServiceUpdateInterval = TimeSpan.Zero;

                using var defaultServer = new HardwareMonitorTcpServer(
                    defaultOptions,
                    new[] { factory },
                    localListener,
                    remoteUpdateLauncher: launcher);

                Assert.AreEqual("backend", defaultOptions.BackendID);
                Assert.AreEqual(HardwareMonitorProtocolDefaults.DefaultServiceUpdateInterval, defaultOptions.ServiceUpdateInterval);

                var invalidOptions = new[]
                {
                    CreateServerOptions(Path.Combine(directory, "local-role-token.json")),
                    CreateServerOptions(Path.Combine(directory, "invalid-port.json"), 0),
                    CreateServerOptions(Path.Combine(directory, "invalid-interval.json"), updateInterval: TimeSpan.FromMilliseconds(1)),
                    CreateServerOptions(Path.Combine(directory, "invalid-tls.json"), useTLS: true),
                };
                invalidOptions[0].Credentials = new List<HardwareMonitorCredentialOptions>
                {
                    CreateCredential(HardwareMonitorAccessRole.Local),
                };

                // Start a server with each invalid configuration and check that startup rejects it.
                foreach (var options in invalidOptions)
                {
                    using var server = new HardwareMonitorTcpServer(
                        options,
                        new[] { factory },
                        localListener,
                        remoteUpdateLauncher: launcher);
                    await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
                        server.RunAsync(CancellationToken.None));
                }

            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        /// <summary>
        /// Verifies that an unhandled snapshot polling error ends the server run loop.
        /// </summary>
        [TestMethod]
        public async Task TcpServerClosesWhenPollingTaskFaults()
        {
            // Arrange
            var failure   = new InvalidOperationException("The polling backend failed.");
            var directory = Path.Combine(Path.GetTempPath(), "hardware-monitor-polling-fault", Guid.NewGuid().ToString("N"));
            var options   = CreateServerOptions(Path.Combine(directory, "service.json"));
            var factory   = new MinimalBackendFactory("backend", failure);

            options.UpdateWithoutSubscribers = true;

            using var localListener = new TestLocalListener();
            using var cancellation  = new CancellationTokenSource();

            try
            {
                using var server = new HardwareMonitorTcpServer(
                    options, new[] { factory }, localListener, remoteUpdateLauncher: new MinimalUpdateLauncher());

                // Act
                var serverTask = server.RunAsync(cancellation.Token);

                try
                {
                    var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(
                        () => serverTask.WaitAsync(TimeSpan.FromSeconds(5)));

                    // Assert
                    Assert.AreSame(failure, exception);
                }
                finally
                {
                    cancellation.Cancel();
                    try
                    {
                        await serverTask;
                    }
                    catch (InvalidOperationException ex) when (ReferenceEquals(ex, failure))
                    {
                    }
                }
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
        /// Verifies that an update delivery failure closes the affected client connection.
        /// </summary>
        [TestMethod]
        public async Task FailedSnapshotDeliveryClosesClientConnection()
        {
            // Arrange
            var directory = Path.Combine(Path.GetTempPath(), "hardware-monitor-delivery-fault", Guid.NewGuid().ToString("N"));
            var options   = CreateServerOptions(Path.Combine(directory, "service.json"));

            var factory   = new MinimalBackendFactory("backend")
            {
                SnapshotDeliveryFailure = new InvalidOperationException("The update could not be sent."),
            };

            using var localListener = new TestLocalListener();
            using var cancellation  = new CancellationTokenSource();
            using var deadline      = new CancellationTokenSource(TimeSpan.FromSeconds(5));

            try
            {
                using var server = new HardwareMonitorTcpServer(
                    options, new[] { factory }, localListener, remoteUpdateLauncher: new MinimalUpdateLauncher());

                var serverTask = server.RunAsync(cancellation.Token);

                try
                {
                    using var stream = await localListener.ConnectAsync(deadline.Token);

                    await HardwareMonitorProtocolStream.WriteMessageAsync(
                        stream, new HelloProtocolMessage { RequestID = 1 }, deadline.Token);

                    await HardwareMonitorProtocolStream.ReadMessageAsync(stream, deadline.Token);

                    // Act
                    await HardwareMonitorProtocolStream.WriteMessageAsync(
                        stream, new SubscribeUpdatesProtocolMessage { RequestID = 2 }, deadline.Token);

                    // Assert
                    await Assert.ThrowsAsync<IOException>(async () =>
                    {
                        var response = await HardwareMonitorProtocolStream.ReadMessageAsync(stream, deadline.Token);
                        Assert.IsInstanceOfType<CommandResultProtocolMessage>(response);

                        // The subscription acknowledgement may arrive before the connection closes.
                        await HardwareMonitorProtocolStream.ReadMessageAsync(stream, deadline.Token);
                    });

                    Assert.IsFalse(serverTask.IsCompleted);
                }
                finally
                {
                    cancellation.Cancel();
                    await serverTask;
                }
            }
            finally
            {
                if (Directory.Exists(directory))
                {
                    Directory.Delete(directory, true);
                }
            }
        }

        #endregion

        #region Private

        /// <summary>
        /// Verifies that a process configuration contains the expected argument.
        /// </summary>
        /// <param name="startInfo">The process configuration.</param>
        /// <param name="argument">The expected argument.</param>
        private static void AssertProcessArgument(ProcessStartInfo startInfo, string argument)
        {
#if NETFRAMEWORK
            StringAssert.Contains(startInfo.Arguments, argument);
#else
            Assert.Contains(argument, startInfo.ArgumentList);
#endif
        }

        private static ApplicationUpdateProduct CreateProduct(
            string missingProperty = null,
            string updaterAssemblyName = null,
            string updaterExecutableName = null,
            string applicationAssemblyName = null,
            string applicationExecutableName = null)
        {
            return new ApplicationUpdateProduct
            {
                ApplicationAssemblyName   = applicationAssemblyName ?? "missing-application.dll",
                ApplicationExecutableName = applicationExecutableName ?? "missing-application.exe",
                Owner                     = missingProperty == "Owner" ? string.Empty : "owner",
                ProductToken              = missingProperty == "ProductToken" ? string.Empty : "Product",
                Repository                = missingProperty == "Repository" ? string.Empty : "repository",
                ServiceAssemblyName       = "BlackSharp.HardwareMonitoring.Service.dll",
                ServiceExecutableName     = "missing-service.exe",
                UpdaterAssemblyName      = missingProperty == "UpdaterAssemblyName"
                    ? string.Empty
                    : updaterAssemblyName ?? "BlackSharp.HardwareMonitoring.ApplicationUpdates.dll",
                UpdaterExecutableName    = missingProperty == "UpdaterExecutableName"
                    ? string.Empty
                    : updaterExecutableName ?? "missing-updater.exe",
            };
        }

        private static string InvokeLauncherPath(HardwareMonitorRemoteUpdateLauncher launcher, string methodName)
        {
            var method = typeof(HardwareMonitorRemoteUpdateLauncher).GetMethod(
                methodName,
                BindingFlags.Instance | BindingFlags.NonPublic)
                ?? throw new InvalidOperationException("Launcher method was not found.");

            return (string)method.Invoke(launcher, null);
        }

        private static HardwareMonitorCredentialOptions CreateCredential(HardwareMonitorAccessRole role)
        {
            return new HardwareMonitorCredentialOptions
            {
                ID        = role.ToString().ToLowerInvariant(),
                Name      = role.ToString(),
                TokenHash = HardwareMonitorAuthenticationToken.ComputeHash("server-validation-token-with-at-least-32-characters"),
                Role      = role,
            };
        }

        private static HardwareMonitorServiceOptions CreateServerOptions(
            string configurationPath,
            int port = 43210,
            TimeSpan? updateInterval = null,
            bool useTLS = false)
        {
            return new HardwareMonitorServiceOptions
            {
                Host                   = IPAddress.Loopback.ToString(),
                Port                   = port,
                ConfigurationPath      = configurationPath,
                ServiceUpdateInterval  = updateInterval ?? TimeSpan.FromMilliseconds(100),
                AllowRemoteConnections = useTLS,
                UseTLS                 = useTLS,
            };
        }

        #endregion

        #region Nested Types

        sealed class MinimalBackend : IHardwareMonitorBackend
        {
            #region Properties

            /// <summary>
            /// Gets the fixture snapshot or throws the configured read failure.
            /// </summary>
            public HardwareMonitorSnapshot CurrentSnapshot =>
                SnapshotReadFailure == null ? Snapshot : throw SnapshotReadFailure;

            /// <summary>
            /// Gets the snapshot returned by the backend.
            /// </summary>
            public HardwareMonitorSnapshot Snapshot { get; init; } = HardwareMonitorSnapshot.Empty;

            /// <summary>
            /// Gets the optional exception thrown by snapshot reads.
            /// </summary>
            public Exception SnapshotReadFailure { get; init; }

            /// <summary>
            /// Gets the optional exception thrown when recording a delivery.
            /// </summary>
            public Exception SnapshotDeliveryFailure { get; init; }

            public HardwareMonitorHardwareOptions HardwareOptions { get; set; } = new();

            public string ID { get; init; }

            public bool IncludeHiddenSensors { get; set; }

            public TimeSpan RediscoveryInterval { get; set; }

            #endregion

            #region Public

            public Task<HardwareMonitorSnapshot> DiscoverHardwareAsync(CancellationToken cancellationToken)
            {
                return Task.FromResult(CurrentSnapshot);
            }

            public void Dispose()
            {
            }

            public Task<HardwareMonitorReportResult> GetHardwareReportAsync(HardwareMonitorReportKind reportKind, CancellationToken cancellationToken)
            {
                return Task.FromResult(new HardwareMonitorReportResult { ReportKind = reportKind, Snapshot = CurrentSnapshot });
            }

            /// <inheritdoc/>
            public Task<HardwareMonitorReportResult> GetHardwareReportAsync(HardwareMonitorReportOptions options, CancellationToken cancellationToken)
            {
                return GetHardwareReportAsync(options.ReportKind, cancellationToken);
            }

            /// <inheritdoc/>
            public Task<ACPITableSnapshot> GetACPITablesAsync(CancellationToken cancellationToken)
            {
                return Task.FromResult(new ACPITableSnapshot());
            }

            /// <inheritdoc/>
            public void RecordHardwareUpdateDelivery(bool isDelta, string fullSnapshotReason = null)
            {
                if (SnapshotDeliveryFailure != null)
                {
                    throw SnapshotDeliveryFailure;
                }
            }

            public Task<HardwareMonitorSnapshot> RefreshHardwareAsync(CancellationToken cancellationToken)
            {
                return Task.FromResult(CurrentSnapshot);
            }

            /// <inheritdoc/>
            public Task<HardwareMonitorSnapshot> RefreshHardwareAsync(
                IReadOnlyCollection<HardwareKind> hardwareKinds,
                CancellationToken cancellationToken)
            {
                return RefreshHardwareAsync(cancellationToken);
            }

            public Task<HardwareMonitorCommandResult> TrySetAutomaticFanControlAsync(string hardwareID, string controlID, CancellationToken cancellationToken)
            {
                return Task.FromResult(HardwareMonitorCommandResult.Failed(string.Empty));
            }

            public Task<HardwareMonitorCommandResult> TrySetManualFanDutyPercentAsync(string hardwareID, string controlID, int dutyPercent, CancellationToken cancellationToken)
            {
                return Task.FromResult(HardwareMonitorCommandResult.Failed(string.Empty));
            }

            #endregion
        }

        sealed class MinimalBackendFactory : IHardwareMonitorBackendFactory
        {
            #region Constructor

            /// <summary>
            /// Initializes the factory with a backend ID and an optional snapshot read failure.
            /// </summary>
            /// <param name="id">The backend ID.</param>
            /// <param name="snapshotReadFailure">The optional exception thrown by snapshot reads.</param>
            public MinimalBackendFactory(string id, Exception snapshotReadFailure = null)
            {
                ID                   = id;
                _snapshotReadFailure = snapshotReadFailure;
            }

            #endregion

            #region Fields

            /// <summary>
            /// Holds the optional exception injected into snapshot reads.
            /// </summary>
            private readonly Exception _snapshotReadFailure;

            #endregion

            #region Properties

            public string ID { get; }

            /// <summary>
            /// Gets the optional delivery failure assigned to the backend.
            /// </summary>
            public Exception SnapshotDeliveryFailure { get; init; }

            #endregion

            #region Public

            /// <inheritdoc/>
            public IHardwareMonitorBackend Create(HardwareMonitorServiceOptions options)
            {
                return new MinimalBackend
                {
                    ID                      = ID,
                    SnapshotDeliveryFailure = SnapshotDeliveryFailure,
                    SnapshotReadFailure     = _snapshotReadFailure,
                    Snapshot                = SnapshotDeliveryFailure == null
                        ? HardwareMonitorSnapshot.Empty
                        : new HardwareMonitorSnapshot { SnapshotRevision = 1 },
                };
            }

            #endregion
        }

        sealed class MinimalUpdateLauncher : IRemoteUpdateLauncher
        {
            #region Public

            public Task<bool> CancelAsync(string jobID, CancellationToken cancellationToken)
            {
                return Task.FromResult(false);
            }

            public Task<RemoteUpdateStatus> CheckAsync(RemoteUpdateRequest request, CancellationToken cancellationToken)
            {
                return Task.FromResult(new RemoteUpdateStatus());
            }

            public Task LaunchAsync(RemoteUpdateRequest request, string jobID, CancellationToken cancellationToken)
            {
                return Task.CompletedTask;
            }

            #endregion
        }

        #endregion
    }
}

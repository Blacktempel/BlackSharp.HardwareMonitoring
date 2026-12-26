// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Interop.Linux.Native;
using BlackSharp.Core.Logging;
using BlackSharp.HardwareMonitoring.Client.Services;
using BlackSharp.HardwareMonitoring.Client.Transport;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Protocol.Messages;
using BlackSharp.HardwareMonitoring.Contracts.Reporting;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;
using BlackSharp.HardwareMonitoring.DataAccess.Models;
using BlackSharp.HardwareMonitoring.DataAccess.Sqlite;
using BlackSharp.HardwareMonitoring.Service.Backends;
using BlackSharp.HardwareMonitoring.Service.Hosting;
using BlackSharp.HardwareMonitoring.Service.Runtime;
using BlackSharp.HardwareMonitoring.Service.Updates;
using BlackSharp.HardwareMonitoring.Tests;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using PlatformOperatingSystem = BlackSharp.Core.Platform.OperatingSystem;

namespace BlackSharp.HardwareMonitoring.Service.Tests.Hosting
{
    /// <summary>
    /// Verifies the behavior of hardware monitor tcp server authorization.
    /// </summary>
    [TestClass]
    public sealed class HardwareMonitorTcpServerAuthorizationTests
    {
        #region Fields

        /// <summary>
        /// Identifies the test hardware backend in generated snapshots.
        /// </summary>
        private const string TestBackendID = "BlackSharp";

        /// <summary>
        /// Defines the test ACPI table length in bytes.
        /// </summary>
        private const int ACPITestTableLength = HardwareMonitorProtocolDefaults.ACPITableChunkSize + 7;

        #endregion

        #region Public

        /// <summary>
        /// Verifies that an IPC-only server authenticates a local session with its TCP port already bound.
        /// </summary>
        /// <returns>A task that checks the Hello response over IPC.</returns>
        [TestMethod]
        public async Task IpcOnlyServerDoesNotBindTcpPort()
        {
            // Arrange
            var tcpListener = new TcpListener(IPAddress.IPv6Any, 0);
            tcpListener.Server.DualMode = true;
            tcpListener.Start();

            try
            {
                var options = new HardwareMonitorServiceOptions
                {
                    Port               = ((IPEndPoint)tcpListener.LocalEndpoint).Port,
                    ConfigurationPath  = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "service.json"),
                    HardwareOptions    = CreateEmptyHardwareOptions(),
                };

                using var localListener = new TestLocalListener();

                using var server = new HardwareMonitorTcpServer(
                    options, [new TestBackendFactory()], localListener, remoteUpdateLauncher: new TestRemoteUpdateLauncher());

                using var serverSource = new CancellationTokenSource();
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));

                // Act
                var serverTask = server.RunAsync(serverSource.Token);

                try
                {
                    using var stream = await localListener.ConnectAsync(timeout.Token);

                    await HardwareMonitorProtocolStream.WriteMessageAsync(
                        stream, new HelloProtocolMessage { RequestID = 1 }, timeout.Token);

                    var response = await HardwareMonitorProtocolStream.ReadMessageAsync(stream, timeout.Token);

                    // Assert
                    Assert.AreEqual(HardwareMonitorProtocolMessageKind.HelloResult, response.Kind);
                    Assert.AreEqual(HardwareMonitorAccessRole.Local,
                        response.ToMessage<HelloResultProtocolMessage>().Capabilities.AccessRole);
                }
                finally
                {
                    serverSource.Cancel();
                    await serverTask.WaitAsync(TimeSpan.FromSeconds(5));
                }
            }
            finally
            {
                tcpListener.Stop();
            }
        }

        /// <summary>
        /// Verifies that an oversized unauthenticated frame is rejected immediately and the service remains usable.
        /// </summary>
        /// <returns>A task that completes after the rejected connection and the next valid authentication are verified.</returns>
        [TestMethod]
        public async Task OversizedHelloClosesConnectionAndDoesNotPreventNextAuthentication()
        {
            // Arrange
            const string token = "user-test-token-with-at-least-32-characters";

            var options = new HardwareMonitorServiceOptions
            {
                Host                   = IPAddress.Loopback.ToString(),
                ConfigurationPath      = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "service.json"),
                HardwareOptions        = CreateEmptyHardwareOptions(),
                AllowRemoteConnections = true,
                Credentials            = [CreateCredential("user", "User", HardwareMonitorAccessRole.User, token)],
            };

            using var localListener = new TestLocalListener();
            using var server = new HardwareMonitorTcpServer(
                options,
                [new TestBackendFactory()],
                localListener,
                remoteUpdateLauncher: new TestRemoteUpdateLauncher());

            using var source  = new CancellationTokenSource();
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));

            var serverTask = server.RunAsync(source.Token, true);

            try
            {
                using (var attacker = new TcpClient())
                {
                    await attacker.ConnectAsync(IPAddress.Loopback, options.Port);

                    using var stream = attacker.GetStream();

                    var prefix = new byte[]
                    {
                        1, 0, 0, 0,
                    };

                    // Act
                    await stream.WriteAsync(prefix, 0, prefix.Length, timeout.Token);

                    var result = await stream.ReadAsync(new byte[1], 0, 1, timeout.Token);

                    // Assert
                    Assert.AreEqual(0, result);
                }

                // Act
                using var client = await ConnectAsync(options.Port, token);

                // Assert
                Assert.AreEqual(HardwareMonitorAccessRole.User, client.Capabilities.AccessRole);
            }
            finally
            {
                source.Cancel();

                await serverTask.WaitAsync(TimeSpan.FromSeconds(5));
            }
        }

        /// <summary>
        /// Checks that local-role and tray handshakes require IPC.
        /// A tray connected over IPC receives the service shutdown notification.
        /// </summary>
        /// <returns>A task that completes when the shutdown notification is received.</returns>
        [TestMethod]
        public async Task TrayAndLocalRoleRequireIPC()
        {
            // Arrange
            var options = new HardwareMonitorServiceOptions
            {
                Host                   = IPAddress.Loopback.ToString(),
                ConfigurationPath      = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "service.json"),
                HardwareOptions        = CreateEmptyHardwareOptions(),
                AllowRemoteConnections = true,
            };

            using var localListener = new TestLocalListener();
            using var server = new HardwareMonitorTcpServer(
                options,
                [new TestBackendFactory()],
                localListener,
                remoteUpdateLauncher: new TestRemoteUpdateLauncher());

            using var serverSource = new CancellationTokenSource();
            using var timeout      = new CancellationTokenSource(TimeSpan.FromSeconds(10));

            var serverTask = server.RunAsync(serverSource.Token, true);

            try
            {
                // Act
                using var tcpClient = new TcpClient();
                await tcpClient.ConnectAsync(IPAddress.Loopback, options.Port);

                await HardwareMonitorProtocolStream.WriteMessageAsync(
                    tcpClient.GetStream(), new TrayHelloProtocolMessage { RequestID = 40 }, timeout.Token);

                var tcpResponse = await HardwareMonitorProtocolStream.ReadMessageAsync(tcpClient.GetStream(), timeout.Token);

                using var tcpHelloClient = new TcpClient();
                await tcpHelloClient.ConnectAsync(IPAddress.Loopback, options.Port);

                await HardwareMonitorProtocolStream.WriteMessageAsync(
                    tcpHelloClient.GetStream(), new HelloProtocolMessage { RequestID = 41 }, timeout.Token);

                var tcpHelloResponse = await HardwareMonitorProtocolStream.ReadMessageAsync(tcpHelloClient.GetStream(), timeout.Token);

                using var localClient = await localListener.ConnectAsync(timeout.Token);

                await HardwareMonitorProtocolStream.WriteMessageAsync(
                    localClient, new HelloProtocolMessage { RequestID = 42 }, timeout.Token);

                var localResponse = await HardwareMonitorProtocolStream.ReadMessageAsync(localClient, timeout.Token);

                using var stream = await localListener.ConnectAsync(timeout.Token);

                await HardwareMonitorProtocolStream.WriteMessageAsync(
                    stream,
                    new TrayHelloProtocolMessage
                    {
                        RequestID = 41,
                    },
                    timeout.Token);

                var ready = await HardwareMonitorProtocolStream.ReadMessageAsync(stream, timeout.Token);

                serverSource.Cancel();

                var stopped = await HardwareMonitorProtocolStream.ReadMessageAsync(stream, timeout.Token);

                // Assert
                Assert.AreEqual(HardwareMonitorProtocolMessageKind.Error, tcpResponse.Kind);
                Assert.AreEqual(HardwareMonitorProtocolMessageKind.Error, tcpHelloResponse.Kind);
                Assert.AreEqual(HardwareMonitorProtocolMessageKind.HelloResult, localResponse.Kind);
                Assert.AreEqual(HardwareMonitorAccessRole.Local, localResponse.ToMessage<HelloResultProtocolMessage>().Capabilities.AccessRole);
                Assert.AreEqual(HardwareMonitorProtocolMessageKind.TrayReady, ready.Kind);
                Assert.AreEqual(41, ready.RequestID);
                Assert.AreEqual(HardwareMonitorProtocolMessageKind.ServiceStopping, stopped.Kind);
            }
            finally
            {
                serverSource.Cancel();

                await serverTask.WaitAsync(TimeSpan.FromSeconds(5));
            }
        }

        /// <summary>
        /// Verifies that access roles govern service polling interval changes.
        /// Verifies that the server persists credential updates in its default JSON file.
        /// </summary>
        /// <remarks>
        /// The configuration update applies the service culture to the entire test process.
        /// </remarks>
        /// <returns>A task that completes after both access roles are exercised.</returns>
        [TestMethod]
        [DoNotParallelize]
        public async Task UserIsReadOnlyAndAdministratorCanPersistServiceInterval()
        {
            // Arrange
            const string adminToken = "admin-test-token-with-at-least-32-characters";
            const string userToken  = "user-test-token-with-at-least-32-characters";
            var directory           = Path.Combine(Path.GetTempPath(), "hardware-monitor-service-tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);

            var configurationPath = Path.Combine(directory, "service.json");
            var options           = new HardwareMonitorServiceOptions
            {
                Host                   = IPAddress.Loopback.ToString(),
                ConfigurationPath      = configurationPath,
                ServiceUpdateInterval  = TimeSpan.FromMilliseconds(100),
                AllowRemoteConnections = true,
                UseTLS                 = false,
                HardwareOptions        = CreateEmptyHardwareOptions(),
                Credentials            =
                [
                    CreateCredential("admin", "Administrator", HardwareMonitorAccessRole.Administrator, adminToken),
                    CreateCredential("user", "User", HardwareMonitorAccessRole.User, userToken),
                ],
            };

            var startupRegistration = new TestStartupRegistration();

            using var localListener = new TestLocalListener();
            using var server = new HardwareMonitorTcpServer(
                options,
                [
                    new TestBackendFactory(),
                ],
                localListener,
                startupRegistration: startupRegistration,
                remoteUpdateLauncher: new TestRemoteUpdateLauncher());

            using var serverSource = new CancellationTokenSource();

            // Act
            var serverTask = server.RunAsync(serverSource.Token, true);

            // Assert
            try
            {
                using (var userClient = await ConnectAsync(options.Port, userToken))
                {
                    Assert.AreEqual(HardwareMonitorAccessRole.User , userClient.Capabilities.AccessRole );
                    Assert.AreEqual(HardwareMonitorPermissions.User, userClient.Capabilities.Permissions);

                    await HardwareMonitorProtocolStream.WriteMessageAsync(
                        userClient.Stream,
                        new PingProtocolMessage
                        {
                            RequestID = 6,
                        },
                        CancellationToken.None);
                    var pong = await ReadResponseAsync(userClient.Stream, 6);

                    Assert.AreEqual(HardwareMonitorProtocolMessageKind.Pong, pong.Kind);

                    await HardwareMonitorProtocolStream.WriteMessageAsync(
                        userClient.Stream,
                        new SubscribeUpdatesProtocolMessage
                        {
                            RequestID        = 2,
                            DeliveryInterval = TimeSpan.FromMilliseconds(1),
                        },
                        CancellationToken.None);
                    var pushedUpdate = await ReadSubscriptionAndUpdateAsync(userClient.Stream, 2);

                    Assert.AreEqual(TimeSpan.FromMilliseconds(100), pushedUpdate.ServiceUpdateInterval);

                    Assert.IsTrue(pushedUpdate.Snapshot != null || pushedUpdate.Delta != null);

                    foreach (var reportKind in new[]
                    {
                        HardwareMonitorReportKind.Standard,
                        HardwareMonitorReportKind.Extended,
                    })
                    {
                        var requestID = reportKind == HardwareMonitorReportKind.Standard ? 3 : 4;
                        await HardwareMonitorProtocolStream.WriteMessageAsync(
                            userClient.Stream,
                            new GetHardwareReportProtocolMessage
                            {
                                RequestID  = requestID,
                                ReportKind = reportKind,
                            },
                            CancellationToken.None);
                        var report = await ReadResponseAsync(userClient.Stream, requestID);

                        Assert.AreEqual(HardwareMonitorProtocolMessageKind.HardwareReport, report.Kind);
                    }

                    await HardwareMonitorProtocolStream.WriteMessageAsync(
                        userClient.Stream,
                        new SetServiceUpdateIntervalProtocolMessage
                        {
                            RequestID             = 5,
                            ServiceUpdateInterval = TimeSpan.FromMilliseconds(200),
                        },
                        CancellationToken.None);
                    var denied = await ReadResponseAsync(userClient.Stream, 5);

                    Assert.AreEqual(HardwareMonitorProtocolMessageKind.Error, denied.Kind                  );
                    Assert.AreEqual(TimeSpan.FromMilliseconds(100)          , options.ServiceUpdateInterval);

                    await HardwareMonitorProtocolStream.WriteMessageAsync(
                        userClient.Stream,
                        new SetHardwareCategoryUpdateIntervalsProtocolMessage
                        {
                            RequestID = 6,
                            HardwareCategoryUpdateIntervals = new HardwareCategoryUpdateIntervals
                            {
                                CPU = TimeSpan.FromMilliseconds(100),
                            },
                        },
                        CancellationToken.None);
                    var deniedCategoryIntervals = await ReadResponseAsync(userClient.Stream, 6);

                    Assert.AreEqual(HardwareMonitorProtocolMessageKind.Error, deniedCategoryIntervals.Kind);
                    Assert.IsNull(options.HardwareCategoryUpdateIntervals.CPU);

                    await HardwareMonitorProtocolStream.WriteMessageAsync(
                        userClient.Stream,
                        new CheckRemoteUpdateProtocolMessage
                        {
                            RequestID = 7,
                        },
                        CancellationToken.None);
                    var updateDenied = await ReadResponseAsync(userClient.Stream, 7);

                    Assert.AreEqual(HardwareMonitorProtocolMessageKind.Error, updateDenied.Kind);
                }

                using (var adminClient = await ConnectAsync(options.Port, adminToken))
                {
                    Assert.AreEqual(HardwareMonitorAccessRole.Administrator, adminClient.Capabilities.AccessRole);

                    await HardwareMonitorProtocolStream.WriteMessageAsync(
                        adminClient.Stream,
                        new SetServiceUpdateIntervalProtocolMessage
                        {
                            RequestID             = 2,
                            ServiceUpdateInterval = TimeSpan.FromMilliseconds(200),
                        },
                        CancellationToken.None);
                    var accepted = await ReadResponseAsync(adminClient.Stream, 2);

                    Assert.IsTrue(accepted.ToMessage<CommandResultProtocolMessage>().Result?.IsSuccess == true);

                    Assert.AreEqual(TimeSpan.FromMilliseconds(200), options.ServiceUpdateInterval);

                    await HardwareMonitorProtocolStream.WriteMessageAsync(
                        adminClient.Stream,
                        new SetHardwareCategoryUpdateIntervalsProtocolMessage
                        {
                            RequestID = 20,
                            HardwareCategoryUpdateIntervals = new HardwareCategoryUpdateIntervals
                            {
                                CPU     = TimeSpan.FromMilliseconds(100),
                                Storage = TimeSpan.FromSeconds(30),
                            },
                        },
                        CancellationToken.None);
                    var acceptedCategoryIntervals = await ReadResponseAsync(adminClient.Stream, 20);

                    Assert.IsTrue(acceptedCategoryIntervals.ToMessage<CommandResultProtocolMessage>().Result?.IsSuccess == true);

                    Assert.AreEqual(TimeSpan.FromMilliseconds(100), options.HardwareCategoryUpdateIntervals.CPU);
                    Assert.AreEqual(TimeSpan.FromSeconds(30)      , options.HardwareCategoryUpdateIntervals.Storage);

                    await HardwareMonitorProtocolStream.WriteMessageAsync(
                        adminClient.Stream,
                        new CheckRemoteUpdateProtocolMessage
                        {
                            RequestID = 3,
                        },
                        CancellationToken.None);
                    var updateAccepted = await ReadResponseAsync(adminClient.Stream, 3);

                    Assert.AreEqual(RemoteUpdateJobState.UpdateAvailable,
                        updateAccepted.ToMessage<RemoteUpdateStatusProtocolMessage>().RemoteUpdateStatus?.State);

                    await HardwareMonitorProtocolStream.WriteMessageAsync(
                        adminClient.Stream,
                        new UpdateServiceConfigurationProtocolMessage
                        {
                            RequestID = 4,
                            ServiceConfiguration = new HardwareMonitorServiceConfiguration
                            {
                                Host                     = IPAddress.Loopback.ToString(),
                                Port                     = options.Port,
                                BackendID                = "invalid-backend",
                                ServiceUpdateInterval    = TimeSpan.FromMilliseconds(400),
                                RediscoveryInterval      = TimeSpan.FromMinutes(1),
                                UpdateWithoutSubscribers = true,
                                HardwareOptions          = CreateEmptyHardwareOptions(),
                                InfluencePolicy          = HardwareMonitorServiceInfluencePolicy.All,
                                AllowRemoteConnections   = true,
                            },
                        },
                        CancellationToken.None);
                    var invalidConfiguration = await ReadResponseAsync(adminClient.Stream, 4);

                    Assert.AreEqual(HardwareMonitorProtocolMessageKind.Error, invalidConfiguration.Kind    );
                    Assert.AreEqual(TimeSpan.FromMilliseconds(200)          , options.ServiceUpdateInterval);

                    await HardwareMonitorProtocolStream.WriteMessageAsync(
                        adminClient.Stream,
                        new UpdateServiceConfigurationAndCredentialsProtocolMessage
                        {
                            RequestID = 5,
                            ServiceConfiguration = new HardwareMonitorServiceConfiguration
                            {
                                Host                     = IPAddress.Loopback.ToString(),
                                Port                     = options.Port,
                                BackendID                = TestBackendID,
                                ServiceUpdateInterval    = TimeSpan.FromMilliseconds(250),
                                RediscoveryInterval      = TimeSpan.FromMinutes(1),
                                UpdateWithoutSubscribers = true,
                                HardwareOptions          = CreateEmptyHardwareOptions(),
                                StartWithOperatingSystem = true,
                                InfluencePolicy          = HardwareMonitorServiceInfluencePolicy.All,
                                AllowRemoteConnections   = true,
                            },
                            CredentialUpdates =
                            [
                                new HardwareMonitorCredentialUpdate
                                {
                                    ID      = "admin",
                                    Name    = "Updated administrator",
                                    Role    = HardwareMonitorAccessRole.Administrator,
                                    Enabled = true,
                                },
                                new HardwareMonitorCredentialUpdate
                                {
                                    ID      = "user",
                                    Name    = "User",
                                    Role    = HardwareMonitorAccessRole.User,
                                    Enabled = true,
                                },
                            ],
                        },
                        CancellationToken.None);
                    var combined = await ReadResponseAsync(adminClient.Stream, 5);

                    Assert.IsTrue(combined.ToMessage<CommandResultProtocolMessage>().Result?.IsSuccess == true);

                    Assert.AreEqual(TimeSpan.FromMilliseconds(250), options.ServiceUpdateInterval);

                    Assert.IsTrue(options.StartWithOperatingSystem);
                    Assert.IsTrue(startupRegistration.Enabled);

                    Assert.AreEqual(configurationPath, startupRegistration.ConfigurationPath);
                    Assert.AreEqual(
                        "Updated administrator",
                        options.Credentials.Single(item => item.ID == "admin").Name);
                }

                var persisted = File.ReadAllText(configurationPath);

                Assert.DoesNotContain(adminToken, persisted, StringComparison.Ordinal);
                Assert.DoesNotContain(userToken, persisted, StringComparison.Ordinal);

                Assert.Contains("TokenHash", persisted, StringComparison.Ordinal);
            }
            finally
            {
                serverSource.Cancel();

                try
                {
                    await serverTask.WaitAsync(TimeSpan.FromSeconds(10));
                }
                catch (OperationCanceledException)
                {
                }

                if (Directory.Exists(directory))
                {
                    Directory.Delete(directory, true);
                }
            }
        }

        /// <summary>
        /// Verifies that a configuration update persists the language preference returned by the host.
        /// </summary>
        /// <param name="requestedLanguage">The language preference sent by the client.</param>
        /// <param name="expectedLanguage">The preference returned by the host.</param>
        /// <returns>A task that checks the saved preference and the protocol response.</returns>
        [TestMethod]
        [DataRow(" ", "")]
        [DataRow(" de-DE ", "de-DE")]
        public async Task ServiceConfigurationPersistsHostLanguagePreference(string requestedLanguage, string expectedLanguage)
        {
            // Arrange
            var options = new HardwareMonitorServiceOptions
            {
                ConfigurationPath = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "service.json"),
                HardwareOptions   = CreateEmptyHardwareOptions(),
                Language          = "en-US",
            };

            var policy = new TestLanguagePolicy();

            using var localListener = new TestLocalListener();
            using var server = new HardwareMonitorTcpServer(
                options, [new TestBackendFactory()], localListener, policy, null, new TestRemoteUpdateLauncher());

            using var source = new CancellationTokenSource(TimeSpan.FromSeconds(10));

            var serverTask = server.RunAsync(source.Token);

            try
            {
                using var stream = await localListener.ConnectAsync(source.Token);

                await HardwareMonitorProtocolStream.WriteMessageAsync(
                    stream, new HelloProtocolMessage { RequestID = 1 }, source.Token);

                await ReadResponseAsync(stream, 1);

                var request = new UpdateServiceConfigurationProtocolMessage
                {
                    RequestID            = 2,
                    ServiceConfiguration = new HardwareMonitorServiceConfiguration
                    {
                        BackendID       = options.BackendID,
                        HardwareOptions = CreateEmptyHardwareOptions(),
                        Language        = requestedLanguage,
                        Port            = options.Port,
                    },
                };

                // Act
                await HardwareMonitorProtocolStream.WriteMessageAsync(stream, request, source.Token);
                var result = (await ReadResponseAsync(stream, 2)).ToMessage<CommandResultProtocolMessage>();

                await HardwareMonitorProtocolStream.WriteMessageAsync(
                    stream, new GetServiceConfigurationProtocolMessage { RequestID = 3 }, source.Token);

                var configuration = (await ReadResponseAsync(stream, 3))
                    .ToMessage<ServiceConfigurationProtocolMessage>().ServiceConfiguration;

                // Assert
                Assert.IsTrue(result.Result.IsSuccess);

                Assert.AreEqual(1, policy.ApplyCount);
                Assert.AreEqual(requestedLanguage, policy.RequestedLanguage);
                Assert.AreEqual(1, policy.SaveCount);
                Assert.AreEqual(expectedLanguage, policy.SavedLanguage);
                Assert.AreEqual(expectedLanguage, configuration.Language);
            }
            finally
            {
                source.Cancel();
                await serverTask.WaitAsync(TimeSpan.FromSeconds(5));
            }
        }

        /// <summary>
        /// Verifies that authenticated local sessions refresh inherited language preferences.
        /// </summary>
        /// <param name="language">The existing service language preference.</param>
        /// <param name="expectedRefreshes">The expected number of refreshes after two local sessions.</param>
        /// <returns>A task that checks local and remote authentication.</returns>
        [TestMethod]
        [DataRow("", 2)]
        [DataRow("en-US", 0)]
        public async Task LocalHelloRefreshesOnlyInheritedServiceLanguage(string language, int expectedRefreshes)
        {
            // Arrange
            const string token = "user-test-token-with-at-least-32-characters";

            var options = new HardwareMonitorServiceOptions
            {
                AllowRemoteConnections = true,
                ConfigurationPath      = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "service.json"),
                Credentials            = [CreateCredential("user", "User", HardwareMonitorAccessRole.User, token)],
                HardwareOptions        = CreateEmptyHardwareOptions(),
                Host                   = IPAddress.Loopback.ToString(),
                Language               = language,
            };

            var policy = new TestLanguagePolicy();

            using var localListener = new TestLocalListener();
            using var server = new HardwareMonitorTcpServer(
                options, [new TestBackendFactory()], localListener, policy, null, new TestRemoteUpdateLauncher());

            using var source = new CancellationTokenSource(TimeSpan.FromSeconds(10));

            var serverTask = server.RunAsync(source.Token, true);

            try
            {
                // Act
                using var remote = await ConnectAsync(options.Port, token);
                var remoteRefreshes = policy.ApplyCount;

                // Open two authenticated IPC sessions to exercise reconnect behavior.
                for (int attempt = 0; attempt < 2; ++attempt)
                {
                    using var stream = await localListener.ConnectAsync(source.Token);

                    await HardwareMonitorProtocolStream.WriteMessageAsync(
                        stream, new HelloProtocolMessage { RequestID = 1 }, source.Token);

                    var response = await ReadResponseAsync(stream, 1);

                    Assert.AreEqual(HardwareMonitorProtocolMessageKind.HelloResult, response.Kind);
                    Assert.AreEqual(HardwareMonitorAccessRole.Local,
                        response.ToMessage<HelloResultProtocolMessage>().Capabilities.AccessRole);
                }

                // Assert
                Assert.AreEqual(HardwareMonitorAccessRole.User, remote.Capabilities.AccessRole);
                Assert.AreEqual(0, remoteRefreshes);
                Assert.AreEqual(expectedRefreshes, policy.ApplyCount);
                Assert.AreEqual(0, policy.SaveCount);
                Assert.AreEqual(language, options.Language);
            }
            finally
            {
                source.Cancel();
                await serverTask.WaitAsync(TimeSpan.FromSeconds(5));
            }
        }

        /// <summary>
        /// Verifies that a host settings notification refreshes an inherited service language.
        /// </summary>
        /// <param name="language">The existing service language preference.</param>
        /// <param name="expectedRefreshes">The expected number of requests to refresh the language.</param>
        [TestMethod]
        [DataRow("", 1)]
        [DataRow("en-US", 0)]
        public void RefreshInheritedLanguageKeepsExplicitServiceLanguage(string language, int expectedRefreshes)
        {
            // Arrange
            var options = new HardwareMonitorServiceOptions
            {
                HardwareOptions = CreateEmptyHardwareOptions(),
                Language        = language,
            };

            var policy = new TestLanguagePolicy();

            using var localListener = new TestLocalListener();
            using var server = new HardwareMonitorTcpServer(
                options, [new TestBackendFactory()], localListener, policy, null, new TestRemoteUpdateLauncher());

            // Act
            server.RefreshInheritedLanguage();

            // Assert
            Assert.AreEqual(expectedRefreshes, policy.ApplyCount);
            Assert.AreEqual(0, policy.SaveCount);
            Assert.AreEqual(language, options.Language);
        }

        /// <summary>
        /// Verifies the effective backend culture at server startup.
        /// </summary>
        [TestMethod]
        [DoNotParallelize] // Changes the process-wide default UI culture.
        public async Task BackendReceivesEffectiveCultureAtStartupAndWhenInheritedLanguageChanges()
        {
            // Arrange
            var originalCulture = CultureInfo.DefaultThreadCurrentUICulture;
            var startupCulture  = CultureInfo.GetCultureInfo("en-US");
            var updatedCulture  = CultureInfo.GetCultureInfo("de-DE");

            var backend = new LocalizedTestBackend();
            var policy  = new TestLanguagePolicy { EffectiveCulture = startupCulture };

            var options         = new HardwareMonitorServiceOptions
            {
                AllowRemoteConnections   = false,
                ConfigurationPath        = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "service.json"),
                HardwareOptions          = CreateEmptyHardwareOptions(),
                Language                 = string.Empty,
                UpdateWithoutSubscribers = false,
            };

            using var listener = new TestLocalListener();
            using var source   = new CancellationTokenSource(TimeSpan.FromSeconds(10));

            using var server   = new HardwareMonitorTcpServer(
                options, [new TestBackendFactory(backend)], listener, policy, null, new TestRemoteUpdateLauncher());

            CultureInfo.DefaultThreadCurrentUICulture = startupCulture;

            try
            {
                // Act
                var serverTask = server.RunAsync(source.Token);

                try
                {
                    // Assert
                    Assert.AreEqual(startupCulture, backend.Culture);

                    // Act
                    policy.EffectiveCulture = updatedCulture;
                    server.RefreshInheritedLanguage();

                    var refreshed = await backend.RefreshedCulture.WaitAsync(TimeSpan.FromSeconds(5));

                    // Assert
                    Assert.AreEqual(updatedCulture, refreshed);
                    Assert.AreEqual(string.Empty, options.Language);
                    Assert.AreEqual(0L, backend.SnapshotRevision);
                }
                finally
                {
                    source.Cancel();
                    await serverTask.WaitAsync(TimeSpan.FromSeconds(5));
                }
            }
            finally
            {
                CultureInfo.DefaultThreadCurrentUICulture = originalCulture;
            }
        }

        /// <summary>
        /// Verifies when a priority update changes the service startup registration.
        /// </summary>
        /// <param name="initiallyEnabled">The current state of the autostart option.</param>
        /// <param name="enabled">The requested state of the autostart option.</param>
        /// <param name="priority">The requested priority, or null to keep the current priority.</param>
        /// <param name="expectedRegistrationChanges">The expected number of registrations or removals.</param>
        /// <returns>A task that checks the applied configuration.</returns>
        [TestMethod]
        [DataRow(true, true, HardwareMonitorServiceStartupPriority.High, 1)]
        [DataRow(false, false, HardwareMonitorServiceStartupPriority.High, 0)]
        [DataRow(true, false, HardwareMonitorServiceStartupPriority.High, 1)]
        [DataRow(false, true, null, 1)]
        [DataRow(true, true, null, 0)]
        public async Task StartupPriorityUpdatesRegistrationOnlyWhenNeeded(
            bool initiallyEnabled,
            bool enabled,
            HardwareMonitorServiceStartupPriority? priority,
            int expectedRegistrationChanges)
        {
            // Arrange
            var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));

            var options = new HardwareMonitorServiceOptions
            {
                ConfigurationPath        = Path.Combine(directory, "service.json"),
                HardwareOptions          = CreateEmptyHardwareOptions(),
                StartWithOperatingSystem = initiallyEnabled,
                ServiceStartupPriority   = HardwareMonitorServiceStartupPriority.Low,
            };

            var registration = new TestStartupPriorityRegistration();
            var persistence  = new TestLanguagePolicy();

            using var localListener = new TestLocalListener();

            using var server = new HardwareMonitorTcpServer(
                options, [new TestBackendFactory()], localListener, persistence, registration, new TestRemoteUpdateLauncher());

            using var source = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            var serverTask = server.RunAsync(source.Token);

            try
            {
                using var stream = await localListener.ConnectAsync(source.Token);

                await HardwareMonitorProtocolStream.WriteMessageAsync(
                    stream, new HelloProtocolMessage { RequestID = 1 }, source.Token);

                var hello = (await ReadResponseAsync(stream, 1)).ToMessage<HelloResultProtocolMessage>();

                // Act
                await HardwareMonitorProtocolStream.WriteMessageAsync(
                    stream,
                    CreateStartupConfigurationUpdate(options, enabled, priority),
                    source.Token);

                var result = await ReadResponseAsync(stream, 2);

                await HardwareMonitorProtocolStream.WriteMessageAsync(
                    stream, new GetServiceConfigurationProtocolMessage { RequestID = 3 }, source.Token);

                var configuration = (await ReadResponseAsync(stream, 3))
                    .ToMessage<ServiceConfigurationProtocolMessage>().ServiceConfiguration;

                // Assert
                var expectedPriority = priority ?? HardwareMonitorServiceStartupPriority.Low;

                Assert.AreEqual(HardwareMonitorServiceStartupPriority.Low, hello.Capabilities.ServiceStartupPriority);
                Assert.IsTrue(result.ToMessage<CommandResultProtocolMessage>().Result.IsSuccess);

                Assert.AreEqual(enabled, configuration.StartWithOperatingSystem);
                Assert.AreEqual(expectedPriority, configuration.ServiceStartupPriority);
                Assert.AreEqual(expectedPriority, options.ServiceStartupPriority);
                Assert.AreEqual(1, persistence.SaveCount);
                Assert.AreEqual(expectedRegistrationChanges, registration.ChangeCount);

                if (expectedRegistrationChanges != 0)
                {
                    Assert.AreEqual(enabled, registration.Enabled);
                    Assert.AreEqual(expectedPriority, registration.Priority);
                    Assert.AreEqual(options.ConfigurationPath, registration.ConfigurationPath);
                }
            }
            finally
            {
                source.Cancel();
                await serverTask.WaitAsync(TimeSpan.FromSeconds(5));

                if (Directory.Exists(directory))
                {
                    Directory.Delete(directory, true);
                }
            }
        }

        /// <summary>
        /// Verifies that invalid or unsupported priority requests do not alter the configuration.
        /// </summary>
        /// <param name="supportsPriority">Whether the startup registrar supports setting a priority.</param>
        /// <param name="priority">The priority requested by the client.</param>
        /// <param name="expectedError">The error expected from the service.</param>
        /// <returns>A task that checks the rejected update.</returns>
        [TestMethod]
        [DataRow(true, (HardwareMonitorServiceStartupPriority)99, "Service startup priority is invalid.")]
        [DataRow(false, HardwareMonitorServiceStartupPriority.High, "Service startup priority configuration is unavailable.")]
        public async Task InvalidOrUnsupportedStartupPriorityLeavesConfigurationUnchanged(
            bool supportsPriority,
            HardwareMonitorServiceStartupPriority priority,
            string expectedError)
        {
            // Arrange
            var directory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));

            var options = new HardwareMonitorServiceOptions
            {
                ConfigurationPath = Path.Combine(directory, "service.json"),
                HardwareOptions   = CreateEmptyHardwareOptions(),
            };

            var registration = supportsPriority ? new TestStartupPriorityRegistration() : new TestStartupRegistration();
            var persistence = new TestLanguagePolicy();
            using var localListener = new TestLocalListener();

            using var server = new HardwareMonitorTcpServer(
                options, [new TestBackendFactory()], localListener, persistence, registration, new TestRemoteUpdateLauncher());

            using var source = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            var serverTask = server.RunAsync(source.Token);

            try
            {
                using var stream = await localListener.ConnectAsync(source.Token);

                await HardwareMonitorProtocolStream.WriteMessageAsync(
                    stream, new HelloProtocolMessage { RequestID = 1 }, source.Token);

                var hello = (await ReadResponseAsync(stream, 1)).ToMessage<HelloResultProtocolMessage>();

                // Act and assert
                await AssertRequestRejectedAsync(
                    stream, CreateStartupConfigurationUpdate(options, true, priority), expectedError);

                // Assert
                Assert.AreEqual(
                    supportsPriority ? HardwareMonitorServiceStartupPriority.Normal : (HardwareMonitorServiceStartupPriority?)null,
                    hello.Capabilities.ServiceStartupPriority);

                Assert.IsFalse(registration.Enabled);
                Assert.IsFalse(options.StartWithOperatingSystem);

                Assert.AreEqual(HardwareMonitorServiceStartupPriority.Normal, options.ServiceStartupPriority);
                Assert.AreEqual(0, persistence.SaveCount);
            }
            finally
            {
                source.Cancel();
                await serverTask.WaitAsync(TimeSpan.FromSeconds(5));

                if (Directory.Exists(directory))
                {
                    Directory.Delete(directory, true);
                }
            }
        }

        /// <summary>
        /// Verifies that background polling records sensor history with zero connected clients.
        /// </summary>
        /// <returns>A task that completes after the history round trip is checked.</returns>
        [TestMethod]
        public async Task RecordingContinuesWithoutConnectedClientsWhenPollingIsEnabled()
        {
            // Arrange
            const string token = "history-test-token-with-at-least-32-characters";

            // The polling coordinator admits one iteration at a time.
            const int requiredPostDisconnectRevisions = 2;

            var directory    = Path.Combine(Path.GetTempPath(), "BlackSharp-History-Service-" + Guid.NewGuid().ToString("N"));
            var databasePath = Path.Combine(directory, SqliteSensorHistoryRepositoryFactory.DefaultDatabaseFileName);

            Directory.CreateDirectory(directory);

            var options = new HardwareMonitorServiceOptions
            {
                Host                     = IPAddress.Loopback.ToString(),
                ConfigurationPath        = Path.Combine(directory, "service.json"),
                ServiceUpdateInterval    = TimeSpan.FromMilliseconds(100),
                UpdateWithoutSubscribers = true,
                HardwareOptions          = CreateEmptyHardwareOptions(),
                AllowRemoteConnections   = true,
                Credentials              = [CreateCredential("admin", "Administrator", HardwareMonitorAccessRole.Administrator, token)],
                SensorHistoryRecording   = new SensorHistoryRecordingOptions
                {
                    Enabled          = true,
                    SamplingInterval = TimeSpan.FromSeconds(30),
                    Retention        = TimeSpan.FromDays(1),
                },
            };

            var backend = new TestBackend(true);

            using var localListener = new TestLocalListener();

            using var server = new HardwareMonitorTcpServer(
                options,
                [new TestBackendFactory(backend)],
                localListener,
                remoteUpdateLauncher: new TestRemoteUpdateLauncher());

            using var serverSource = new CancellationTokenSource();
            var serverTask = server.RunAsync(serverSource.Token, true);

            try
            {
                var startUtc = DateTime.SpecifyKind(DateTime.MinValue, DateTimeKind.Utc);
                var endUtc   = DateTime.SpecifyKind(DateTime.MaxValue, DateTimeKind.Utc);

                using (var client = await ConnectAsync(options.Port, token))
                {
                    Assert.IsTrue(client.Capabilities.SupportsRecordedSensorHistory);
                    Assert.IsTrue(options.SensorHistoryRecording.FollowServiceUpdateInterval);

                    await HardwareMonitorProtocolStream.WriteMessageAsync(
                        client.Stream,
                        new SubscribeUpdatesProtocolMessage { RequestID = 2 },
                        CancellationToken.None);

                    await ReadSubscriptionAndUpdateAsync(client.Stream, 2);

                    await HardwareMonitorProtocolStream.WriteMessageAsync(
                        client.Stream,
                        new GetRecordedSensorHistoryProtocolMessage
                        {
                            RequestID             = 3,
                            HardwareID            = "device",
                            SensorID              = "temperature",
                            HistoryStartUtc       = startUtc,
                            HistoryEndUtc         = endUtc,
                            HistoryMaximumSamples = 16,
                        },
                        CancellationToken.None);

                    var response = await ReadResponseAsync(client.Stream, 3);

                    Assert.AreEqual(HardwareMonitorProtocolMessageKind.RecordedSensorHistory, response.Kind);
                }

                // Act
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
                var demand = (IHardwareMonitorPollingDemand)server;

                // Wait for the service to remove the closed subscription.
                while (demand.HasSubscribers)
                {
                    await Task.Delay(20, timeout.Token);
                }

                var lastObservedRevision = backend.SnapshotRevision;

                IReadOnlyList<RecordedSensorSample> savedReadings;
                int postDisconnectRevisionCount;

                // Read the saved samples and count distinct revisions newer than the observed revision.
                do
                {
                    timeout.Token.ThrowIfCancellationRequested();
                    await Task.Delay(20, timeout.Token);

                    using var repository = new SqliteSensorHistoryRepository(databasePath);

                    savedReadings = await repository.ReadAsync(
                        "device", "temperature", startUtc, endUtc,
                        HardwareMonitorProtocolDefaults.MaximumRecordedHistorySamples, timeout.Token);

                    postDisconnectRevisionCount = savedReadings
                        .Select(reading => reading.Value)
                        .Where(revision => revision > lastObservedRevision)
                        .Distinct()
                        .Take(requiredPostDisconnectRevisions)
                        .Count();
                }
                while (postDisconnectRevisionCount < requiredPostDisconnectRevisions);

                // Assert
                Assert.IsFalse(demand.HasSubscribers);

                Assert.AreEqual(requiredPostDisconnectRevisions, postDisconnectRevisionCount);
                Assert.IsTrue(savedReadings.All(reading => reading.Value.HasValue));
            }
            finally
            {
                serverSource.Cancel();
                await serverTask.WaitAsync(TimeSpan.FromSeconds(3));

                server.Dispose();
                SqliteHistoryTestPool.Clear(databasePath);

                Directory.Delete(directory, true);
            }
        }

        /// <summary>
        /// Verifies that a relative PFX path enables TLS with explicit opt-in to an untrusted certificate.
        /// </summary>
        [TestMethod]
        public async Task TlsEndpointAcceptsAnUntrustedCertificateOnlyWithClientOptIn()
        {
            // Arrange
            const string token           = "tls-admin-token-with-at-least-32-characters";
            const string certificateName = "service.pfx";
            const string password        = "temporary-test-certificate";

            var directory = Path.Combine(Path.GetTempPath(), "BlackSharp-Tls-" + Guid.NewGuid().ToString("N"));
            var now       = DateTimeOffset.UtcNow;
            Directory.CreateDirectory(directory);

            try
            {
                using var key = RSA.Create();
                key.KeySize = 2048;
                var request = new CertificateRequest("CN=localhost", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
                using var certificate = request.CreateSelfSigned(now.AddDays(-1), now.AddDays(1));

                File.WriteAllBytes(Path.Combine(directory, certificateName), certificate.Export(X509ContentType.Pfx, password));

                var options = new HardwareMonitorServiceOptions
                {
                    Host                      = IPAddress.Loopback.ToString(),
                    ConfigurationPath         = Path.Combine(directory, "service.json"),
                    UpdateWithoutSubscribers  = false,
                    AllowRemoteConnections    = true,
                    UseTLS                    = true,
                    ServerCertificatePath     = certificateName,
                    ServerCertificatePassword = password,
                    HardwareOptions           = CreateEmptyHardwareOptions(),
                    Credentials               = [CreateCredential("admin", "Administrator", HardwareMonitorAccessRole.Administrator, token)],
                };

                using var localListener = new TestLocalListener();
                using var server = new HardwareMonitorTcpServer(
                    options,
                    new[] { new TestBackendFactory() },
                    localListener,
                    remoteUpdateLauncher: new TestRemoteUpdateLauncher());

                using var source = new CancellationTokenSource(TimeSpan.FromSeconds(12));
                var serverTask   = server.RunAsync(source.Token, true);

                try
                {
                    var connection = new HardwareMonitorConnectionOptions
                    {
                        Host                = options.Host,
                        Port                = options.Port,
                        UseTLS              = true,
                        AuthenticationToken = token,
                    };
                    var strictClient = new TcpRemoteUpdateClient(connection);

                    // Act and assert
                    await Assert.ThrowsAsync<AuthenticationException>(() => strictClient.CheckAsync(false, source.Token));

                    connection.AllowUntrustedServerCertificate = true;
                    var permissiveClient = new TcpRemoteUpdateClient(connection);
                    var status           = await permissiveClient.CheckAsync(false, source.Token);

                    // Assert
                    Assert.AreEqual(RemoteUpdateJobState.UpdateAvailable, status.State);
                }
                finally
                {
                    source.Cancel();
                    await serverTask.WaitAsync(TimeSpan.FromSeconds(5));
                }
            }
            finally
            {
                Directory.Delete(directory, true);
            }
        }

        /// <summary>
        /// Verifies that the typed client receives recorded history responses followed by a successful shutdown result.
        /// </summary>
        [TestMethod]
        public async Task TypedClientQueriesRecordedHistoryAndShutsDownWithoutRestarting()
        {
            if (PlatformOperatingSystem.IsLinux() && LibC.geteuid() != 0)
            {
                Assert.Inconclusive("The Linux client requires an elevated service process.");
            }

            // Arrange
            const string token = "typed-history-admin-token-with-at-least-32-characters";

            var directory = Path.Combine(Path.GetTempPath(), "BlackSharp-TypedClient-" + Guid.NewGuid().ToString("N"));
            var options   = new HardwareMonitorServiceOptions
            {
                Host                     = IPAddress.Loopback.ToString(),
                ConfigurationPath        = Path.Combine(directory, "service.json"),
                UpdateWithoutSubscribers = false,
                AllowRemoteConnections   = true,
                HardwareOptions          = CreateEmptyHardwareOptions(),
                Credentials              = [CreateCredential("admin", "Administrator", HardwareMonitorAccessRole.Administrator, token)],
            };

            using var localListener = new TestLocalListener();
            using var server        = new HardwareMonitorTcpServer(
                options,
                new[] { new TestBackendFactory() },
                localListener,
                remoteUpdateLauncher: new TestRemoteUpdateLauncher());

            using var source        = new CancellationTokenSource(TimeSpan.FromSeconds(10));

            var serverTask = server.RunAsync(source.Token, true);

            using var client        = new TcpHardwareMonitorClient(
                new HardwareMonitorConnectionOptions
                {
                    Host                = IPAddress.Loopback.ToString(),
                    Port                = options.Port,
                    AuthenticationToken = token,
                },
                null,
                null);

            var endUtc     = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);

            try
            {
                // Act
                var history = await client.GetRecordedSensorHistoryAsync(
                    "missing-hardware", "missing-sensor", endUtc.AddMinutes(-1), endUtc, 16, source.Token);
                var result  = await client.ShutdownServiceAsync(source.Token);

                await serverTask.WaitAsync(TimeSpan.FromSeconds(5));

                // Assert
                Assert.IsEmpty(history);
                Assert.IsTrue(result.IsSuccess);
                Assert.IsFalse(server.RestartRequested);
            }
            finally
            {
                source.Cancel();
                await serverTask.WaitAsync(TimeSpan.FromSeconds(5));

                if (Directory.Exists(directory))
                {
                    Directory.Delete(directory, true);
                }
            }
        }

        /// <summary>
        /// Verifies typed monitoring and remote-update workflows against the service.
        /// </summary>
        /// <returns>A task that represents the asynchronous test operation.</returns>
        [TestMethod]
        public async Task TypedClientsExerciseServiceProtocols()
        {
            if (PlatformOperatingSystem.IsLinux() && LibC.geteuid() != 0)
            {
                Assert.Inconclusive("The Linux client correctly requires the service process to run as root.");
            }

            // Arrange
            const string adminToken = "typed-client-admin-token-with-at-least-32-characters";
            var directory           = Path.Combine(Path.GetTempPath(), "hardware-monitor-client-tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);

            var options = new HardwareMonitorServiceOptions
            {
                Host                   = IPAddress.Loopback.ToString(),
                ConfigurationPath      = Path.Combine(directory, "service.json"),
                ServiceUpdateInterval  = TimeSpan.FromMilliseconds(100),
                AllowRemoteConnections = true,
                UseTLS                 = false,
                HardwareOptions        = CreateEmptyHardwareOptions(),
                Credentials            = new List<HardwareMonitorCredentialOptions>
                {
                    CreateCredential("admin", "Administrator", HardwareMonitorAccessRole.Administrator, adminToken),
                },
            };

            var localServiceManager = new TestLocalServiceManager();
            var optionsPersistence  = new TestLanguagePolicy();
            var backend             = new TestBackend(false);

            using var localListener = new TestLocalListener();

            using var server = new HardwareMonitorTcpServer(
                options,
                new IHardwareMonitorBackendFactory[]
                {
                    new TestBackendFactory(backend),
                },
                localListener,
                optionsPersistence,
                new TestStartupRegistration(),
                new TestRemoteUpdateLauncher());

            using var serverSource = new CancellationTokenSource();
            using var timeout      = new CancellationTokenSource(TimeSpan.FromSeconds(30));

            var requestToken = timeout.Token;
            var serverTask   = server.RunAsync(serverSource.Token, true);

            var connectionOptions = new HardwareMonitorConnectionOptions
            {
                Host                = IPAddress.Loopback.ToString(),
                Port                = options.Port,
                AuthenticationToken = adminToken,
            };

            var subscriptionOptions = new HardwareMonitorSubscriptionOptions
            {
                UpdateMode           = HardwareMonitorUpdateMode.Delta,
                UpdateInterval       = TimeSpan.FromMilliseconds(20),
                RediscoveryInterval  = TimeSpan.FromSeconds(2),
                IncludeHiddenSensors = true,
                HardwareOptions      = CreateEmptyHardwareOptions(),
            };

            // Act and assert
            try
            {
                using var client = new TcpHardwareMonitorClient(
                    connectionOptions,
                    localServiceManager,
                    subscriptionOptions);

                Assert.AreEqual(HardwareMonitorAccessRole.None , client.AccessRole            );
                Assert.AreEqual(HardwareMonitorPermissions.None, client.Permissions           );
                Assert.AreEqual(string.Empty                   , client.ServiceOperatingSystem);
                Assert.AreEqual(connectionOptions.Port         , client.ConnectionOptions.Port);

                Assert.IsTrue(client.IncludeHiddenSensors);

                Assert.AreEqual(subscriptionOptions.UpdateInterval     , client.UpdateInterval     );
                Assert.AreEqual(subscriptionOptions.RediscoveryInterval, client.RediscoveryInterval);

                var discovered = await client.DiscoverHardwareAsync(requestToken);
                client.UpdateInterval = TimeSpan.FromMilliseconds(25);

                var refreshed = await client.RefreshHardwareAsync(requestToken);
                var latency   = await client.MeasureRoundTripDurationAsync(requestToken);

                Assert.IsGreaterThan(0L, discovered.SnapshotRevision);

                Assert.IsGreaterThanOrEqualTo(discovered.SnapshotRevision, refreshed.SnapshotRevision);
                Assert.IsGreaterThanOrEqualTo(0L, latency);
                Assert.AreEqual(HardwareMonitorAccessRole.Administrator, client.AccessRole );
                Assert.AreEqual(HardwareMonitorPermissions.All         , client.Permissions);

                Assert.IsFalse(string.IsNullOrWhiteSpace(client.ServiceOperatingSystem));

                // Request consecutive CPU samples through the typed client on the live service connection.
                Assert.IsTrue(client.Capabilities?.SupportsServiceProcessCpuSampling == true);
                IHardwareMonitorProcessDiagnosticsClient diagnosticsClient = client;

                var previousCpuSample = await diagnosticsClient.GetServiceProcessCpuSampleAsync(requestToken);
                var currentCpuSample  = await diagnosticsClient.GetServiceProcessCpuSampleAsync(requestToken);

                Assert.AreEqual(Environment.ProcessorCount, currentCpuSample.ProcessorCount);

                Assert.IsGreaterThanOrEqualTo(0L, previousCpuSample.TotalProcessorTimeTicks);
                Assert.IsGreaterThanOrEqualTo(previousCpuSample.TotalProcessorTimeTicks, currentCpuSample.TotalProcessorTimeTicks);

                Assert.IsGreaterThan(0L, previousCpuSample.ElapsedTimeTicks);
                Assert.IsGreaterThanOrEqualTo(previousCpuSample.ElapsedTimeTicks, currentCpuSample.ElapsedTimeTicks);

                Assert.AreEqual(1, localServiceManager.EnsureStartedCount);

                // Exercise the administrator's warning-rule requests through the TCP protocol.
                var warningRule = new SensorWarningRule
                {
                    ID         = "warning-rule",
                    HardwareID = "hardware",
                    SensorID   = "sensor",
                    Comparison = SensorWarningComparison.Above,
                    Threshold  = 50,
                };

                Assert.IsEmpty(await client.GetSensorWarningRulesAsync(requestToken));

                await client.UpsertSensorWarningRuleAsync(warningRule, requestToken);

                var savedWarningRules = await client.GetSensorWarningRulesAsync(requestToken);

                Assert.HasCount(1, savedWarningRules);

                Assert.AreEqual(warningRule.ID       , savedWarningRules[0].ID       );
                Assert.AreEqual(warningRule.Threshold, savedWarningRules[0].Threshold);

                Assert.IsGreaterThan(0, optionsPersistence.SaveCount);

                await client.RemoveSensorWarningRuleAsync(warningRule.ID, requestToken);

                Assert.IsEmpty(await client.GetSensorWarningRulesAsync(requestToken));

                var report = await client.GetHardwareReportAsync(
                    new HardwareMonitorReportOptions
                    {
                        Categories      = [HardwareKind.Memory],
                        IncludeUserName = true,
                        ReportKind      = HardwareMonitorReportKind.Extended,
                    },
                    requestToken);

                Assert.AreEqual(HardwareMonitorReportKind.Extended, report.ReportKind);
                Assert.AreEqual(HardwareKind.Memory, backend.LastReportOptions.Categories.Single());

                Assert.IsTrue(backend.LastReportOptions.IncludeUserName);
                Assert.IsFalse(backend.LastReportOptions.IncludeComputerName);
                Assert.IsFalse(report.ReportText.Contains(connectionOptions.Host));

                StringAssert.Contains(report.ReportText, "Test hardware report");
                StringAssert.Contains(report.ReportText, "HardwareMonitorClientConfiguration");

                var acpi = await client.GetACPITablesAsync(requestToken);

                Assert.HasCount(1, acpi.Tables);
                Assert.HasCount(1, acpi.Issues);

                Assert.AreEqual("Generated/SSDT", acpi.Tables[0].Name);
                Assert.AreEqual("SSDT", acpi.Tables[0].Signature);
                Assert.AreEqual(ACPITestTableLength, acpi.Tables[0].Data.Length);
                Assert.AreEqual((byte)'S', acpi.Tables[0].Data[0]);
                Assert.AreEqual((byte)0xA5, acpi.Tables[0].Data[ACPITestTableLength - 1]);

                var automatic = await client.TrySetAutomaticFanControlAsync("hardware", "control", requestToken);
                var manual    = await client.TrySetManualFanDutyPercentAsync("hardware", "control", 37, requestToken);

                Assert.IsFalse(automatic.IsSuccess);
                Assert.IsFalse(manual.IsSuccess);

                await client.SetServiceUpdateIntervalAsync(TimeSpan.FromMilliseconds(200), requestToken);

                Assert.AreEqual(TimeSpan.FromMilliseconds(200), client.ServiceUpdateInterval);

                await client.SetHardwareCategoryUpdateIntervalsAsync(
                    new HardwareCategoryUpdateIntervals
                    {
                        PowerMonitor = TimeSpan.FromMilliseconds(100),
                        Storage      = TimeSpan.FromSeconds(30),
                    },
                    requestToken);

                Assert.AreEqual(TimeSpan.FromMilliseconds(100), client.HardwareCategoryUpdateIntervals.PowerMonitor);
                Assert.AreEqual(TimeSpan.FromSeconds(30)      , client.HardwareCategoryUpdateIntervals.Storage);

                await client.UpdateHardwareMonitoringAsync(
                    new HardwareMonitorSubscriptionOptions
                    {
                        UpdateMode           = HardwareMonitorUpdateMode.FullSnapshot,
                        UpdateInterval       = TimeSpan.FromMilliseconds(30),
                        RediscoveryInterval  = TimeSpan.FromSeconds(3),
                        IncludeHiddenSensors = false,
                        HardwareOptions      = CreateEmptyHardwareOptions(),
                    },
                    requestToken);

                var serviceConfiguration = await client.GetServiceConfigurationAsync(requestToken);

                Assert.IsNotNull(serviceConfiguration.Configuration);

                Assert.HasCount(1, serviceConfiguration.Credentials);

                var updatedConfiguration = new HardwareMonitorServiceConfiguration
                {
                    Language                  = "en-US",
                    LogLevel                  = LogLevel.Debug,
                    EnableIoctlLogging        = true,
                    Host                      = IPAddress.Loopback.ToString(),
                    Port                      = options.Port,
                    BackendID                 = TestBackendID,
                    ServiceUpdateInterval     = TimeSpan.FromMilliseconds(250),
                    RediscoveryInterval       = TimeSpan.FromMinutes(1),
                    UpdateWithoutSubscribers  = true,
                    IncludeHiddenSensors      = true,
                    HardwareOptions           = CreateEmptyHardwareOptions(),
                    KeepServiceRunningOnExit  = true,
                    StartWithOperatingSystem  = false,
                    InfluencePolicy           = HardwareMonitorServiceInfluencePolicy.All,
                    AllowRemoteConnections    = true,
                    UseTLS                    = false,
                    ServerCertificatePassword = "preserved-password",
                };
                await client.UpdateServiceConfigurationAsync(updatedConfiguration, requestToken);

                Assert.AreEqual(updatedConfiguration.ServiceUpdateInterval, client.ServiceUpdateInterval);
                Assert.AreEqual(LogLevel.Debug, options.LogLevel);

                Assert.IsTrue(options.EnableIoctlLogging);

                var appliedConfiguration = await client.GetServiceConfigurationAsync(requestToken);

                Assert.AreEqual(LogLevel.Debug, appliedConfiguration.Configuration.LogLevel);

                Assert.IsTrue(appliedConfiguration.Configuration.EnableIoctlLogging);

                Assert.IsGreaterThan(0, optionsPersistence.SaveCount);

                var updateClient   = new TcpRemoteUpdateClient(connectionOptions);
                var checkedStatus  = await updateClient.CheckAsync(true, requestToken);
                var startedStatus  = await updateClient.StartAsync(string.Empty, false, requestToken, 1);
                var currentStatus  = await updateClient.GetStatusAsync(requestToken);
                var canceledStatus = await updateClient.CancelAsync(startedStatus.JobID, requestToken);

                Assert.AreEqual(RemoteUpdateJobState.UpdateAvailable, checkedStatus.State );
                Assert.AreEqual(RemoteUpdateJobState.WaitingForUser , startedStatus.State );
                Assert.AreEqual(startedStatus.JobID                 , currentStatus.JobID );
                Assert.AreEqual(RemoteUpdateJobState.Canceled       , canceledStatus.State);

                var credentialUpdates = new[]
                {
                    new HardwareMonitorCredentialUpdate
                    {
                        ID      = "admin",
                        Name    = "Renamed administrator",
                        Role    = HardwareMonitorAccessRole.Administrator,
                        Enabled = true,
                    },
                };
                await client.UpdateCredentialsAsync(credentialUpdates, requestToken);
                client.ApplyConnectionOptions(connectionOptions);

                Assert.IsGreaterThanOrEqualTo(0L, await client.MeasureRoundTripDurationAsync(requestToken));

                await client.UpdateServiceConfigurationAndCredentialsAsync(
                    updatedConfiguration,
                    credentialUpdates,
                    requestToken);

                Assert.AreEqual(updatedConfiguration.ServiceUpdateInterval, client.ServiceUpdateInterval);

                client.ApplyConnectionOptions(connectionOptions);

                Assert.IsGreaterThanOrEqualTo(0L, await client.MeasureRoundTripDurationAsync(requestToken));

                var restart = await client.RestartServiceAsync(requestToken);

                Assert.IsTrue(restart.IsSuccess);

                // The response precedes the restart flag; wait for server completion, not a fixed delay.
                await serverTask.WaitAsync(TimeSpan.FromSeconds(2));

                Assert.IsTrue(server.RestartRequested);

                client.Dispose();
                client.Dispose();

                Assert.ThrowsExactly<ObjectDisposedException>(() => client.ApplyConnectionOptions(connectionOptions));
                Assert.ThrowsExactly<ArgumentNullException>(() => new TcpHardwareMonitorClient(null, null, null));
                Assert.ThrowsExactly<ArgumentNullException>(() => new TcpRemoteUpdateClient(null));
            }
            finally
            {
                serverSource.Cancel();

                try
                {
                    await serverTask.WaitAsync(TimeSpan.FromSeconds(10));
                }
                catch (OperationCanceledException)
                {
                }

                if (Directory.Exists(directory))
                {
                    Directory.Delete(directory, true);
                }
            }
        }

        /// <summary>
        /// Verifies authorization boundaries for remote connection access changes.
        /// </summary>
        [TestMethod]
        public void RemoteAdministratorCannotChangeRemoteConnectionAccess()
        {
            // Act and assert
            Assert.ThrowsExactly<UnauthorizedAccessException>(() =>
                HardwareMonitorTcpServer.EnsureRemoteConnectionAccessCanBeChanged(false, true, false));

            HardwareMonitorTcpServer.EnsureRemoteConnectionAccessCanBeChanged(false, true, true);

            HardwareMonitorTcpServer.EnsureRemoteConnectionAccessCanBeChanged(true, true, false);
        }

        /// <summary>
        /// Checks that malformed administration requests return protocol errors without ending the session.
        /// </summary>
        [TestMethod]
        public async Task InvalidAdministrationRequestsReturnProtocolErrors()
        {
            // Arrange
            const string adminToken = "validation-admin-token-with-at-least-32-characters";
            var directory           = Path.Combine(Path.GetTempPath(), "hardware-monitor-validation-tests", Guid.NewGuid().ToString("N"));

            Directory.CreateDirectory(directory);

            var options = new HardwareMonitorServiceOptions
            {
                Host                     = IPAddress.Loopback.ToString(),
                ConfigurationPath        = Path.Combine(directory, "service.json"),
                ServiceUpdateInterval    = TimeSpan.FromMilliseconds(100),
                AllowRemoteConnections   = true,
                UpdateWithoutSubscribers = false,
                HardwareOptions          = CreateEmptyHardwareOptions(),
                Credentials = new List<HardwareMonitorCredentialOptions>
                {
                    CreateCredential("admin", "Administrator", HardwareMonitorAccessRole.Administrator, adminToken),
                },
            };

            using var localListener = new TestLocalListener();

            using var server = new HardwareMonitorTcpServer(
                options,
                new IHardwareMonitorBackendFactory[] { new TestBackendFactory() },
                localListener,
                remoteUpdateLauncher: new TestRemoteUpdateLauncher());

            using var serverSource = new CancellationTokenSource();

            var serverTask = server.RunAsync(serverSource.Token, true);

            // Act and assert
            try
            {
                using (var invalidHelloClient = new TcpClient())
                {
                    await invalidHelloClient.ConnectAsync(IPAddress.Loopback, options.Port);
                    var stream = invalidHelloClient.GetStream();
                    await HardwareMonitorProtocolStream.WriteMessageAsync(
                        stream,
                        new PingProtocolMessage
                        {
                            RequestID = 1,
                        },
                        CancellationToken.None);

                    Assert.AreEqual(HardwareMonitorProtocolMessageKind.Error, (await ReadResponseAsync(stream, 1)).Kind);
                }

                using (var rejectedClient = new TcpClient())
                {
                    await rejectedClient.ConnectAsync(IPAddress.Loopback, options.Port);
                    var stream = rejectedClient.GetStream();
                    await HardwareMonitorProtocolStream.WriteMessageAsync(
                        stream,
                        new HelloProtocolMessage
                        {
                            RequestID           = 1,
                            AuthenticationToken = "wrong-token-with-at-least-32-characters",
                        },
                        CancellationToken.None);

                    Assert.AreEqual(HardwareMonitorProtocolMessageKind.Error, (await ReadResponseAsync(stream, 1)).Kind);
                }

                using var client = await ConnectAsync(options.Port, adminToken);

                long requestID = 10L;

                // Reject malformed request data before invoking hardware or repository operations.
                await AssertRequestRejectedAsync(
                    client.Stream,
                    new GetRecordedSensorHistoryProtocolMessage { RequestID = requestID++ },
                    "Recorded sensor-history query is invalid.");
                await AssertRequestRejectedAsync(
                    client.Stream,
                    new RemoveSensorWarningRuleProtocolMessage { RequestID = requestID++ },
                    "Sensor warning rule ID is required.");
                await AssertRequestRejectedAsync(
                    client.Stream,
                    new UpsertSensorWarningRuleProtocolMessage { RequestID = requestID++ },
                    "Sensor warning rule is invalid.");
                await AssertRequestRejectedAsync(
                    client.Stream,
                    new SetHardwareCategoryUpdateIntervalsProtocolMessage { RequestID = requestID++ },
                    "Hardware-category update intervals are required.");
                await AssertRequestRejectedAsync(
                    client.Stream,
                    new SetHardwareCategoryUpdateIntervalsProtocolMessage
                    {
                        RequestID                       = requestID++,
                        HardwareCategoryUpdateIntervals = new HardwareCategoryUpdateIntervals
                        {
                            CPU = TimeSpan.FromMilliseconds(1),
                        },
                    },
                    "The CPU update interval is outside the supported range.");

                // Reject reads that do not refer to an available table or a valid byte offset.
                await AssertRequestRejectedAsync(
                    client.Stream,
                    new GetACPITableChunkProtocolMessage { RequestID = requestID++ },
                    "The ACPI table snapshot is unavailable.");

                var snapshotRequest = new GetACPITableSnapshotProtocolMessage { RequestID = requestID++ };
                await HardwareMonitorProtocolStream.WriteMessageAsync(client.Stream, snapshotRequest, CancellationToken.None);
                var tableManifest = (await ReadResponseAsync(client.Stream, snapshotRequest.RequestID))
                    .ToMessage<ACPITableSnapshotProtocolMessage>();

                await AssertRequestRejectedAsync(
                    client.Stream,
                    new GetACPITableChunkProtocolMessage
                    {
                        RequestID       = requestID++,
                        ACPISnapshotID  = tableManifest.ACPISnapshotID,
                        ACPITableOffset = -1,
                    },
                    "The ACPI table chunk offset is invalid.");

                await AssertRequestRejectedAsync(
                    client.Stream,
                    new SetServiceUpdateIntervalProtocolMessage
                    {
                        RequestID = requestID++,
                    });
                await AssertRequestRejectedAsync(
                    client.Stream,
                    new SetServiceUpdateIntervalProtocolMessage
                    {
                        RequestID             = requestID++,
                        ServiceUpdateInterval = TimeSpan.FromMilliseconds(1),
                    });

                options.InfluencePolicy &= ~HardwareMonitorServiceInfluencePolicy.ChangeUpdateInterval;
                await AssertRequestRejectedAsync(
                    client.Stream,
                    new SetServiceUpdateIntervalProtocolMessage
                    {
                        RequestID             = requestID++,
                        ServiceUpdateInterval = TimeSpan.FromMilliseconds(200),
                    });
                options.InfluencePolicy = HardwareMonitorServiceInfluencePolicy.All;

                // Submit each invalid service configuration and verify the error response.
                foreach (var invalidConfiguration in new[]
                {
                    (HardwareMonitorServiceConfiguration)null,
                    CreateServiceConfiguration(options, 0),
                    CreateServiceConfiguration(options, useTLS: true, serverCertificatePath: string.Empty),
                    CreateServiceConfiguration(options, host: "not-an-ip-address"),
                    CreateServiceConfiguration(options, updateInterval: TimeSpan.FromMilliseconds(1)),
                    CreateServiceConfiguration(options, rediscoveryInterval: TimeSpan.FromSeconds(1)),
                    CreateServiceConfiguration(options, backendID: "missing"),
                    CreateServiceConfiguration(options, influencePolicy: (HardwareMonitorServiceInfluencePolicy)int.MaxValue),
                })
                {
                    await AssertRequestRejectedAsync(
                        client.Stream,
                        new UpdateServiceConfigurationProtocolMessage
                        {
                            RequestID            = requestID++,
                            ServiceConfiguration = invalidConfiguration,
                        });
                }

                var existingCredential = new HardwareMonitorCredentialUpdate
                {
                    ID      = "admin",
                    Name    = "Administrator",
                    Role    = HardwareMonitorAccessRole.Administrator,
                    Enabled = true,
                };

                var invalidCredentials = new IReadOnlyList<HardwareMonitorCredentialUpdate>[]
                {
                    new[]
                    {
                        new HardwareMonitorCredentialUpdate
                        {
                            ID                  = "local",
                            Name                = "Local",
                            Role                = HardwareMonitorAccessRole.Local,
                            AuthenticationToken = "rejected-local-token-with-at-least-32-characters",
                        },
                    },
                    new[]
                    {
                        new HardwareMonitorCredentialUpdate
                        {
                            ID                  = "new-user",
                            Name                = "User",
                            Role                = HardwareMonitorAccessRole.User,
                            Enabled             = true,
                            AuthenticationToken = "short",
                        },
                    },
                    new[]
                    {
                        new HardwareMonitorCredentialUpdate
                        {
                            ID      = "bad id!",
                            Name    = "User",
                            Role    = HardwareMonitorAccessRole.User,
                            Enabled = true,
                        },
                    },
                    new[]
                    {
                        new HardwareMonitorCredentialUpdate
                        {
                            ID                  = "user",
                            Name                = new string('X', 300),
                            Role                = HardwareMonitorAccessRole.None,
                            Enabled             = true,
                            AuthenticationToken = "new-user-token-with-at-least-32-characters",
                        },
                    },
                    new[] { existingCredential, existingCredential },
                    Enumerable.Range(0, 300)
                        .Select(index => new HardwareMonitorCredentialUpdate
                        {
                            ID                  = "credential-" + index,
                            Name                = "Credential " + index,
                            Role                = HardwareMonitorAccessRole.User,
                            Enabled             = true,
                            AuthenticationToken = "new-credential-token-with-at-least-32-characters-" + index,
                        })
                        .ToArray(),
                };

                // Submit each invalid credential list and verify the error response.
                foreach (var credentials in invalidCredentials)
                {
                    await AssertRequestRejectedAsync(
                        client.Stream,
                        new UpdateCredentialsProtocolMessage
                        {
                            RequestID         = requestID++,
                            CredentialUpdates = credentials,
                        });
                }

                await HardwareMonitorProtocolStream.WriteMessageAsync(
                    client.Stream,
                    new UpdateSubscriptionProtocolMessage
                    {
                        RequestID        = requestID,
                        DeliveryInterval = TimeSpan.FromDays(30),
                        UpdateMode       = HardwareMonitorUpdateMode.FullSnapshot,
                    },
                    CancellationToken.None);

                Assert.IsTrue((await ReadResponseAsync(client.Stream, requestID))
                    .ToMessage<CommandResultProtocolMessage>().Result?.IsSuccess == true);
            }
            finally
            {
                serverSource.Cancel();

                try
                {
                    await serverTask.WaitAsync(TimeSpan.FromSeconds(10));
                }
                catch (OperationCanceledException)
                {
                }

                if (Directory.Exists(directory))
                {
                    Directory.Delete(directory, true);
                }
            }
        }

        #endregion

        #region Private

        /// <summary>
        /// Creates a test credential with a hashed authentication token.
        /// </summary>
        /// <param name="id">The credential identifier.</param>
        /// <param name="name">The credential's display name.</param>
        /// <param name="role">The access role granted by the credential.</param>
        /// <param name="token">The authentication token to hash.</param>
        /// <returns>A credential for authorization tests.</returns>
        private static HardwareMonitorCredentialOptions CreateCredential(
            string id,
            string name,
            HardwareMonitorAccessRole role,
            string token)
        {
            return new HardwareMonitorCredentialOptions
            {
                ID        = id,
                Name      = name,
                TokenHash = HardwareMonitorAuthenticationToken.ComputeHash(token),
                Role      = role,
            };
        }

        /// <summary>
        /// Creates hardware options with every category disabled.
        /// </summary>
        /// <returns>Hardware options with every category disabled.</returns>
        private static HardwareMonitorHardwareOptions CreateEmptyHardwareOptions()
        {
            return new HardwareMonitorHardwareOptions
            {
                IncludeACPI                 = false,
                IncludeAuxiliaryControllers = false,
                IncludeBattery              = false,
                IncludeCooler               = false,
                IncludeCPU                  = false,
                IncludeDisplay              = false,
                IncludeEmbeddedController   = false,
                IncludeGPU                  = false,
                IncludeMemory               = false,
                IncludeStorage              = false,
                IncludeNetwork              = false,
                IncludeOther                = false,
                IncludePowerMonitor         = false,
                IncludePSU                  = false,
                IncludeSMBIOS               = false,
                IncludeSuperIO              = false,
            };
        }

        /// <summary>
        /// Connects a test client and completes protocol authentication.
        /// </summary>
        /// <param name="port">The test server's TCP port.</param>
        /// <param name="token">The authentication token for the connection.</param>
        /// <returns>The authenticated test client.</returns>
        private static async Task<TestClient> ConnectAsync(int port, string token)
        {
            var client = new TcpClient();
            await client.ConnectAsync(IPAddress.Loopback, port);
            var stream = client.GetStream();
            await HardwareMonitorProtocolStream.WriteMessageAsync(
                stream,
                new HelloProtocolMessage
                {
                    RequestID           = 1,
                    AuthenticationToken = token,
                },
                CancellationToken.None);
            var response = await ReadResponseAsync(stream, 1);

            Assert.AreEqual(HardwareMonitorProtocolMessageKind.HelloResult, response.Kind);
            var hello = response.ToMessage<HelloResultProtocolMessage>();
            Assert.IsNotNull(hello.Capabilities);

            return new TestClient(client, stream, hello.Capabilities);
        }

        /// <summary>
        /// Reads the response matching a test request identifier.
        /// </summary>
        /// <param name="stream">The test client's protocol stream.</param>
        /// <param name="requestID">The request identifier.</param>
        /// <returns>The matching protocol response.</returns>
        private static async Task<HardwareMonitorProtocolMessage> ReadResponseAsync(Stream stream, long requestID)
        {
            using var timeoutSource = new CancellationTokenSource(TimeSpan.FromSeconds(10));

            while (true)
            {
                var message = await HardwareMonitorProtocolStream.ReadMessageAsync(stream, timeoutSource.Token);

                if (message.RequestID == requestID)
                {
                    return message;
                }
            }
        }

        /// <summary>
        /// Sends a protocol request and checks that the server reports an error.
        /// </summary>
        /// <param name="stream">The authenticated client stream.</param>
        /// <param name="request">The request expected to fail.</param>
        /// <param name="expectedError">The exact error, or null to accept any non-empty error.</param>
        /// <returns>A task that completes when the rejection has been checked.</returns>
        private static async Task AssertRequestRejectedAsync(
            Stream stream,
            HardwareMonitorProtocolMessage request,
            string expectedError = null)
        {
            await HardwareMonitorProtocolStream.WriteMessageAsync(stream, request, CancellationToken.None);
            var response = await ReadResponseAsync(stream, request.RequestID);
            Assert.AreEqual(HardwareMonitorProtocolMessageKind.Error, response.Kind);

            var error = response.ToMessage<ErrorProtocolMessage>().ErrorMessage;

            Assert.IsFalse(string.IsNullOrWhiteSpace(error));

            if (expectedError != null)
            {
                Assert.AreEqual(expectedError, error);
            }
        }

        /// <summary>
        /// Creates a configuration request with the selected autostart settings.
        /// </summary>
        /// <param name="options">The service options providing the backend and listener port.</param>
        /// <param name="enabled">The requested autostart state.</param>
        /// <param name="priority">The requested priority, or null to preserve the current value.</param>
        /// <returns>The configuration request.</returns>
        private static UpdateServiceConfigurationProtocolMessage CreateStartupConfigurationUpdate(
            HardwareMonitorServiceOptions options,
            bool enabled,
            HardwareMonitorServiceStartupPriority? priority)
        {
            return new UpdateServiceConfigurationProtocolMessage
            {
                RequestID            = 2,
                ServiceConfiguration = new HardwareMonitorServiceConfiguration
                {
                    Port                     = options.Port,
                    BackendID                = options.BackendID,
                    HardwareOptions          = CreateEmptyHardwareOptions(),
                    StartWithOperatingSystem = enabled,
                    ServiceStartupPriority   = priority,
                },
            };
        }

        private static HardwareMonitorServiceConfiguration CreateServiceConfiguration(
            HardwareMonitorServiceOptions options,
            int? port = null,
            string host = null,
            bool useTLS = false,
            string serverCertificatePath = null,
            TimeSpan? updateInterval = null,
            TimeSpan? rediscoveryInterval = null,
            string backendID = null,
            HardwareMonitorServiceInfluencePolicy influencePolicy = HardwareMonitorServiceInfluencePolicy.All)
        {
            return new HardwareMonitorServiceConfiguration
            {
                Host                     = host ?? IPAddress.Loopback.ToString(),
                Port                     = port ?? options.Port,
                BackendID                = backendID ?? TestBackendID,
                ServiceUpdateInterval    = updateInterval ?? TimeSpan.FromMilliseconds(100),
                RediscoveryInterval      = rediscoveryInterval ?? TimeSpan.FromMinutes(1),
                UpdateWithoutSubscribers = true,
                HardwareOptions          = CreateEmptyHardwareOptions(),
                InfluencePolicy          = influencePolicy,
                AllowRemoteConnections   = true,
                UseTLS                   = useTLS,
                ServerCertificatePath    = serverCertificatePath ?? string.Empty,
            };
        }

        /// <summary>
        /// Reads the subscription response and its first hardware update.
        /// </summary>
        /// <param name="stream">The test client's protocol stream.</param>
        /// <param name="requestID">The request identifier.</param>
        /// <returns>The received hardware update.</returns>
        private static async Task<HardwareUpdateProtocolMessage> ReadSubscriptionAndUpdateAsync(Stream stream, long requestID)
        {
            using var timeoutSource = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            bool acknowledged       = false;

            HardwareUpdateProtocolMessage update = null;

            // Read protocol messages until both the subscription acknowledgement and its first update arrive.
            while (!acknowledged || update == null)
            {
                var message = await HardwareMonitorProtocolStream.ReadMessageAsync(stream, timeoutSource.Token);

                if (message.RequestID == requestID
                 && message is CommandResultProtocolMessage { Result: { IsSuccess: true } })
                {
                    acknowledged = true;
                }
                else if (message is HardwareUpdateProtocolMessage hardwareUpdate)
                {
                    update = hardwareUpdate;
                }
            }

            return update;
        }

        #endregion

        #region Nested Types

        /// <summary>
        /// Owns an authenticated test connection and its advertised capabilities.
        /// </summary>
        sealed class TestClient : IDisposable
        {
            #region Constructor

            /// <summary>
            /// Initializes a new instance of the <see cref="TestClient"/> class.
            /// </summary>
            /// <param name="client">The connected test socket.</param>
            /// <param name="stream">The authenticated protocol stream.</param>
            /// <param name="capabilities">The capabilities advertised by the test server.</param>
            public TestClient(TcpClient client, Stream stream, HardwareMonitorProtocolCapabilities capabilities)
            {
                _client      = client;
                Stream       = stream;
                Capabilities = capabilities;
            }

            #endregion

            #region Fields

            /// <summary>
            /// Owns the test client's TCP socket.
            /// </summary>
            private readonly TcpClient _client;

            #endregion

            #region Properties

            /// <summary>
            /// Gets the capabilities advertised to this test client.
            /// </summary>
            public HardwareMonitorProtocolCapabilities Capabilities { get; }

            /// <summary>
            /// Gets the transport stream for protocol requests and responses.
            /// </summary>
            public Stream Stream { get; }

            #endregion

            #region Public

            /// <inheritdoc/>
            public void Dispose()
            {
                Stream.Dispose();
                _client.Dispose();
            }

            #endregion
        }

        /// <summary>
        /// Captures local service startup requests and contributes timing diagnostics to reports.
        /// </summary>
        sealed class TestLocalServiceManager : IHardwareMonitorLocalServiceManager
        {
            #region Properties

            /// <summary>
            /// Gets the number of startup checks performed by the client.
            /// </summary>
            public int EnsureStartedCount { get; private set; }

            #endregion

            #region Public

            /// <inheritdoc/>
            public bool CanManageConnection(HardwareMonitorConnectionOptions connectionOptions)
            {
                return HardwareMonitorHost.IsLoopback(connectionOptions.Host);
            }

            /// <inheritdoc/>
            public HardwareMonitorClientTimingDiagnostics CreateTimingDiagnostics()
            {
                return new HardwareMonitorClientTimingDiagnostics
                {
                    LastLocalServiceProbeAttemptCount = 1,
                };
            }

            /// <inheritdoc/>
            public Task EnsureStartedAsync(
                HardwareMonitorConnectionOptions connectionOptions,
                CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();
                EnsureStartedCount++;

                return Task.CompletedTask;
            }

            #endregion
        }

        /// <summary>
        /// Records the host language policy calls made by the test server.
        /// </summary>
        sealed class TestLanguagePolicy : IHardwareMonitorServiceOptionsPersistence, IHardwareMonitorServiceLanguagePolicy
        {
            #region Properties

            /// <summary>
            /// Gets the number of language requests.
            /// </summary>
            public int ApplyCount { get; private set; }

            /// <summary>
            /// Gets the most recent language request.
            /// </summary>
            public string RequestedLanguage { get; private set; }

            /// <summary>
            /// Gets or sets the optional culture applied to the process.
            /// </summary>
            internal CultureInfo EffectiveCulture { get; set; }

            /// <summary>
            /// Gets the number of captured saves.
            /// </summary>
            public int SaveCount { get; private set; }

            /// <summary>
            /// Gets the language preference from the most recent save.
            /// </summary>
            public string SavedLanguage { get; private set; }

            #endregion

            #region Public

            /// <inheritdoc/>
            public string ApplyLanguage(string language)
            {
                ++ApplyCount;

                RequestedLanguage = language;

                if (EffectiveCulture != null)
                {
                    CultureInfo.DefaultThreadCurrentUICulture = EffectiveCulture;
                }

                return language?.Trim() ?? string.Empty;
            }

            /// <inheritdoc/>
            public void Save(HardwareMonitorServiceOptions options)
            {
                ++SaveCount;

                SavedLanguage = options.Language;
            }

            #endregion
        }

        /// <summary>
        /// Records remote update launch requests made by the test server.
        /// </summary>
        sealed class TestRemoteUpdateLauncher : IRemoteUpdateLauncher
        {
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
                    });
            }

            /// <inheritdoc/>
            public Task LaunchAsync(RemoteUpdateRequest request, string jobID, CancellationToken cancellationToken)
            {
                return Task.CompletedTask;
            }

            #endregion
        }

        /// <summary>
        /// Captures requested operating-system startup registration changes in memory.
        /// </summary>
        class TestStartupRegistration : IHardwareMonitorServiceStartupRegistration
        {
            #region Properties

            /// <summary>
            /// Gets the configuration path supplied by the service.
            /// </summary>
            public string ConfigurationPath { get; private set; } = string.Empty;

            /// <summary>
            /// Gets a value indicating whether startup was enabled.
            /// </summary>
            public bool Enabled { get; private set; }

            #endregion

            #region Public

            /// <inheritdoc/>
            public void SetEnabled(bool enabled, string configurationPath)
            {
                Enabled           = enabled;
                ConfigurationPath = configurationPath;
            }

            #endregion
        }

        /// <summary>
        /// Captures requests that include a startup priority.
        /// </summary>
        sealed class TestStartupPriorityRegistration : TestStartupRegistration, IHardwareMonitorServiceStartupPriorityRegistration
        {
            #region Properties

            /// <summary>
            /// Gets the priority from the last request.
            /// </summary>
            public HardwareMonitorServiceStartupPriority Priority { get; private set; }

            /// <summary>
            /// Gets the number of requests that included a priority.
            /// </summary>
            public int ChangeCount { get; private set; }

            #endregion

            #region Public

            /// <inheritdoc/>
            public void SetEnabled(bool enabled, string configurationPath, HardwareMonitorServiceStartupPriority priority)
            {
                base.SetEnabled(enabled, configurationPath);
                Priority = priority;

                ++ChangeCount;
            }

            #endregion
        }

        /// <summary>
        /// Creates synthetic hardware backends.
        /// </summary>
        sealed class TestBackendFactory : IHardwareMonitorBackendFactory
        {
            #region Constructor

            /// <summary>
            /// Initializes a backend factory with an optional test backend.
            /// </summary>
            /// <param name="backend">The test backend to return, or <see langword="null"/> to create one.</param>
            public TestBackendFactory(TestBackend backend = null)
            {
                _backend = backend;
            }

            #endregion

            #region Fields

            /// <summary>
            /// The test backend supplied to the factory, or <see langword="null"/>.
            /// </summary>
            private readonly TestBackend _backend;

            #endregion

            #region Properties

            /// <inheritdoc/>
            public string ID => TestBackendID;

            #endregion

            #region Public

            /// <inheritdoc/>
            public IHardwareMonitorBackend Create(HardwareMonitorServiceOptions options)
            {
                return _backend ?? new TestBackend(false);
            }

            #endregion
        }

        /// <summary>
        /// Captures the service culture used by a metadata refresh.
        /// </summary>
        private sealed class LocalizedTestBackend : TestBackend, IHardwareMonitorCultureBackend, IHardwareMonitorLocalizedSnapshotBackend
        {
            #region Constructor

            /// <summary>
            /// Initializes the backend with an empty snapshot.
            /// </summary>
            internal LocalizedTestBackend()
                : base(false)
            {
            }

            #endregion

            #region Fields

            /// <summary>
            /// Stores the last culture supplied by the service.
            /// </summary>
            private CultureInfo _culture;

            /// <summary>
            /// Signals the culture observed by a presentation refresh.
            /// </summary>
            private readonly TaskCompletionSource<CultureInfo> _refreshedCulture = new(TaskCreationOptions.RunContinuationsAsynchronously);

            #endregion

            #region Properties

            /// <summary>
            /// Gets the last culture supplied by the service.
            /// </summary>
            internal CultureInfo Culture => Volatile.Read(ref _culture);

            /// <summary>
            /// Gets the culture observed by the first presentation refresh.
            /// </summary>
            internal Task<CultureInfo> RefreshedCulture => _refreshedCulture.Task;

            #endregion

            #region Public

            /// <inheritdoc/>
            public void SetCulture(CultureInfo culture)
            {
                Volatile.Write(ref _culture, culture);
            }

            /// <inheritdoc/>
            public Task<HardwareMonitorSnapshot> RefreshLocalizedSnapshotAsync(CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();

                _refreshedCulture.TrySetResult(Culture);

                return Task.FromResult(CurrentSnapshot);
            }

            #endregion
        }

        /// <summary>
        /// Supplies deterministic hardware snapshots for server authorization tests.
        /// </summary>
        private class TestBackend : IHardwareMonitorBackend
        {
            #region Constructor

            /// <summary>
            /// Initializes a backend with an optional synthetic sensor.
            /// </summary>
            /// <param name="includeSensor">Whether snapshots contain a sensor.</param>
            public TestBackend(bool includeSensor)
            {
                _includeSensor = includeSensor;
            }

            #endregion

            #region Fields

            /// <summary>
            /// Selects whether snapshots contain a synthetic sensor.
            /// </summary>
            private readonly bool _includeSensor;

            /// <summary>
            /// Supplies increasing snapshot revisions in test responses.
            /// </summary>
            private long _revision;

            #endregion

            #region Properties

            /// <inheritdoc/>
            public HardwareMonitorSnapshot CurrentSnapshot { get; private set; } =
                HardwareMonitorSnapshot.Empty;

            /// <inheritdoc/>
            public HardwareMonitorHardwareOptions HardwareOptions { get; set; } = new();

            /// <inheritdoc/>
            public string ID => TestBackendID;

            /// <inheritdoc/>
            public bool IncludeHiddenSensors { get; set; }

            /// <inheritdoc/>
            public TimeSpan RediscoveryInterval { get; set; } = TimeSpan.FromMinutes(1);

            /// <summary>
            /// Gets the latest revision assigned to a snapshot.
            /// </summary>
            internal long SnapshotRevision => Interlocked.Read(ref _revision);

            #endregion

            #region Public

            /// <inheritdoc/>
            public Task<HardwareMonitorSnapshot> DiscoverHardwareAsync(CancellationToken cancellationToken)
            {
                return RefreshHardwareAsync(cancellationToken);
            }

            /// <inheritdoc/>
            public void Dispose()
            {
            }

            /// <summary>
            /// Gets the last report selection received by the backend.
            /// </summary>
            public HardwareMonitorReportOptions LastReportOptions { get; private set; }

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
                cancellationToken.ThrowIfCancellationRequested();

                LastReportOptions = options;

                return Task.FromResult(new HardwareMonitorReportResult
                {
                    ReportText = "Test hardware report",
                    ReportKind = options.ReportKind,
                    Snapshot   = CurrentSnapshot,
                });
            }

            /// <inheritdoc/>
            public Task<ACPITableSnapshot> GetACPITablesAsync(CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var data = new byte[ACPITestTableLength];

                data[0] = (byte)'S';
                data[ACPITestTableLength - 1] = 0xA5;

                return Task.FromResult(new ACPITableSnapshot
                {
                    Tables =
                    [
                        new ACPITableSnapshotEntry
                        {
                            Name      = "Generated/SSDT",
                            Signature = "SSDT",
                            Length    = data.Length,
                            Data      = data,
                        },
                    ],
                    Issues =
                    [
                        new ACPITableSnapshotIssue
                        {
                            Name   = "Generated/missing",
                            Reason = "ReadFailed",
                        },
                    ],
                });
            }

            /// <inheritdoc/>
            public void RecordHardwareUpdateDelivery(bool isDelta, string fullSnapshotReason = null)
            {
            }

            /// <inheritdoc/>
            public Task<HardwareMonitorSnapshot> RefreshHardwareAsync(CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var revision = Interlocked.Increment(ref _revision);

                CurrentSnapshot = new HardwareMonitorSnapshot
                {
                    SnapshotRevision = revision,
                    TimestampUtc     = DateTime.UtcNow,
                    Hardware         = _includeSensor
                        ? [new HardwareModel
                        {
                            HardwareID = "device",
                            Sensors    = [new SensorModel
                            {
                                SensorID = "temperature",
                                Value    = revision,
                            }],
                        }]
                        : Array.Empty<HardwareModel>(),
                };

                return Task.FromResult(CurrentSnapshot);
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
                cancellationToken.ThrowIfCancellationRequested();

                return Task.FromResult(HardwareMonitorCommandResult.Failed("Not supported."));
            }

            /// <inheritdoc/>
            public Task<HardwareMonitorCommandResult> TrySetManualFanDutyPercentAsync(
                string hardwareID,
                string controlID,
                int dutyPercent,
                CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();

                return Task.FromResult(HardwareMonitorCommandResult.Failed("Not supported."));
            }

            #endregion
        }

        #endregion
    }
}

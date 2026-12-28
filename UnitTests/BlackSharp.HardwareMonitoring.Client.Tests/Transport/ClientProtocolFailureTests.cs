// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Client.Transport;
using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Protocol.Messages;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;

namespace BlackSharp.HardwareMonitoring.Client.Tests.Transport
{
    /// <summary>
    /// Verifies client-side handling of malformed, incompatible or canceled responses.
    /// </summary>
    [TestClass]
    public sealed class ClientProtocolFailureTests
    {
        #region Public

        /// <summary>
        /// Verifies that a canceled CPU request leaves the connection usable after its response arrives.
        /// </summary>
        [TestMethod]
        public async Task CanceledProcessCpuSampleLeavesConnectionUsable()
        {
            // Arrange
            using var timeout      = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            using var sampleSource = new CancellationTokenSource();

            var sampleReceived = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var sendLateSample = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var listener       = new TcpListener(IPAddress.Loopback, 0);

            using var sampleObservation = timeout.Token.Register(() => sampleReceived.TrySetCanceled());
            listener.Start();

            using var stopAccept = timeout.Token.Register(listener.Stop);

            var serverTask = RunProcessCpuSampleServerAsync(listener, sampleReceived, sendLateSample.Task, timeout.Token);

            try
            {
                using var client = new TcpHardwareMonitorClient(
                    new HardwareMonitorConnectionOptions
                    {
                        Host = IPAddress.Loopback.ToString(),
                        Port = ((IPEndPoint)listener.LocalEndpoint).Port,
                    },
                    null,
                    null);

                // Act
                _ = await client.MeasureRoundTripDurationAsync(timeout.Token);
                var sampleTask = client.GetServiceProcessCpuSampleAsync(sampleSource.Token);
                await sampleReceived.Task;
                sampleSource.Cancel();

                // Assert
                await Assert.ThrowsAsync<OperationCanceledException>(() => sampleTask);
                sendLateSample.TrySetResult(true);

                var ping = await client.MeasureRoundTripDurationAsync(timeout.Token);
                Assert.IsGreaterThanOrEqualTo(0L, ping);
                await serverTask;
            }
            finally
            {
                sendLateSample.TrySetResult(true);
                await StopTestServerAsync(timeout, serverTask);
            }
        }

        /// <summary>
        /// Verifies the configured server-certificate trust policy.
        /// </summary>
        [TestMethod]
        public void ServerCertificatePolicyHonorsStrictAndPermissiveModes()
        {
            // Act and assert
            Assert.ThrowsExactly<ArgumentNullException>(() => ServerCertificateValidation.Create(null));

            var strict = ServerCertificateValidation.Create(new HardwareMonitorConnectionOptions());
            var permissive = ServerCertificateValidation.Create(
                new HardwareMonitorConnectionOptions { AllowUntrustedServerCertificate = true });

            Assert.IsTrue(strict(null, null, null, SslPolicyErrors.None));

            Assert.IsFalse(strict(null, null, null, SslPolicyErrors.RemoteCertificateNameMismatch));

            Assert.IsTrue(permissive(null, null, null, SslPolicyErrors.RemoteCertificateChainErrors));
        }

        /// <summary>
        /// Verifies monitoring-client rejection of failed, incompatible, and non-elevated handshakes.
        /// </summary>
        [TestMethod]
        public async Task MonitoringClientRejectsInvalidHelloResponses()
        {
            // Act and assert
            await AssertMonitoringHelloFailsAsync(
                new ErrorProtocolMessage
                {
                    ErrorMessage = "Rejected",
                },
                "Rejected");
            await AssertMonitoringHelloFailsAsync(
                new HelloResultProtocolMessage
                {
                    Capabilities = new HardwareMonitorProtocolCapabilities
                    {
                        ProtocolVersion = HardwareMonitorProtocolDefaults.ProtocolVersion + 1,
                    },
                },
                "Unsupported service protocol version.");
            await AssertMonitoringHelloFailsAsync(
                new HelloResultProtocolMessage
                {
                    Capabilities = new HardwareMonitorProtocolCapabilities
                    {
                        ServiceOperatingSystem = "Linux test",
                        ServiceIsElevated      = false,
                    },
                },
                "root privileges");

            using var client = new TcpHardwareMonitorClient(
                new HardwareMonitorConnectionOptions(),
                null,
                null);

            Assert.ThrowsExactly<ArgumentNullException>(() => client.ApplyConnectionOptions(null));
        }

        /// <summary>
        /// Verifies that a request error is returned verbatim and the failed stream is disconnected.
        /// </summary>
        [TestMethod]
        public async Task MonitoringClientDisconnectsAfterARejectedRequest()
        {
            // Arrange
            const string message = "The server rejected this request.";

            await RunOneShotServerAsync(
                CreateValidHelloResponse(),
                new ErrorProtocolMessage { ErrorMessage = message },
                async port =>
                {
                    using var client = new TcpHardwareMonitorClient(
                        new HardwareMonitorConnectionOptions
                        {
                            Host = IPAddress.Loopback.ToString(),
                            Port = port,
                        },
                        null,
                        null);
                    using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));

                    // Act
                    var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(
                        () => client.MeasureRoundTripDurationAsync(timeout.Token));

                    // Assert
                    Assert.AreEqual(message, exception.Message);
                    Assert.IsNull(client.Capabilities);
                    Assert.AreEqual(HardwareMonitorPermissions.None, client.Permissions);
                });
        }

        /// <summary>
        /// Verifies that a stale snapshot disconnects the client despite a successful ping.
        /// Verifies that the next connection accepts a new snapshot baseline.
        /// </summary>
        [TestMethod]
        public async Task SilentSnapshotStreamTimesOutAndReconnectUsesNewBaseline()
        {
            // Arrange
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();

            using var stopAccept = timeout.Token.Register(listener.Stop);

            var interval         = HardwareMonitorProtocolDefaults.MinimumServiceUpdateInterval;
            var lastSnapshotDate = new DateTime(2026, 12, 2, 14, 0, 0, DateTimeKind.Utc);
            var newSnapshotDate  = lastSnapshotDate.AddMinutes(1);
            var finishServer     = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var clock            = new ManualSnapshotClock();

            var serverTask = RunSnapshotRecoveryServerAsync(
                listener, interval, lastSnapshotDate, newSnapshotDate, finishServer.Task, timeout.Token);

            try
            {
                using var client = new TcpHardwareMonitorClient(
                    new HardwareMonitorConnectionOptions
                    {
                        Host = IPAddress.Loopback.ToString(),
                        Port = ((IPEndPoint)listener.LocalEndpoint).Port,
                    },
                    null,
                    new HardwareMonitorSubscriptionOptions { UpdateInterval = interval },
                    clock);

                // Act
                var previous = await client.DiscoverHardwareAsync(timeout.Token);

                // Advance the snapshot clock past the freshness deadline.
                clock.Advance(TimeSpan.FromMinutes(3));

                var ping = await client.MeasureRoundTripDurationAsync(timeout.Token);

                var failure = await Assert.ThrowsExactlyAsync<TimeoutException>(
                    () => client.RefreshHardwareAsync(timeout.Token));

                var detached = client.CurrentSnapshot;
                var restored = await client.DiscoverHardwareAsync(timeout.Token);

                // Assert
                Assert.AreEqual(42L, previous.SnapshotRevision);
                Assert.IsTrue(ping >= 0);

                StringAssert.Contains(failure.Message, "hardware snapshot");
                Assert.AreSame(HardwareMonitorSnapshot.Empty, detached);

                Assert.AreEqual(1L, restored.SnapshotRevision);
                Assert.AreEqual(newSnapshotDate, restored.TimestampUtc);

                finishServer.TrySetResult(true);
                await serverTask;
            }
            finally
            {
                finishServer.TrySetResult(true);
                await StopTestServerAsync(timeout, serverTask);
            }
        }

        /// <summary>
        /// Verifies remote-update client rejection of all invalid response phases.
        /// </summary>
        [TestMethod]
        public async Task RemoteUpdateClientRejectsInvalidResponses()
        {
            // Act and assert
            await AssertRemoteUpdateFailsAsync(
                new ErrorProtocolMessage
                {
                    ErrorMessage = "Authentication failed",
                },
                null,
                "Authentication failed");
            await AssertRemoteUpdateFailsAsync(
                new HelloResultProtocolMessage
                {
                    Capabilities = new HardwareMonitorProtocolCapabilities
                    {
                        RemoteUpdateProtocolVersion = HardwareMonitorProtocolDefaults.RemoteUpdateProtocolVersion + 1,
                    },
                },
                null,
                "compatible remote update protocol");
            await AssertRemoteUpdateFailsAsync(
                CreateValidHelloResponse(),
                new ErrorProtocolMessage
                {
                    ErrorMessage = "Update rejected",
                },
                "Update rejected");
            await AssertRemoteUpdateFailsAsync(
                CreateValidHelloResponse(),
                new PongProtocolMessage
                {
                },
                "invalid update response");
        }

#endregion

        #region Private

        /// <summary>
        /// Serves one snapshot and a ping on the first connection. Sends a different snapshot on the second connection.
        /// </summary>
        /// <param name="listener">The loopback listener.</param>
        /// <param name="interval">The reported service polling interval.</param>
        /// <param name="firstSnapshotTime">The first connection's snapshot timestamp.</param>
        /// <param name="secondSnapshotTime">The replacement connection's snapshot timestamp.</param>
        /// <param name="finish">Controls when the replacement connection closes.</param>
        /// <param name="cancellationToken">Cancels protocol I/O.</param>
        /// <returns>A task that completes when both connections close.</returns>
        private static async Task RunSnapshotRecoveryServerAsync(
            TcpListener listener,
            TimeSpan interval,
            DateTime firstSnapshotTime,
            DateTime secondSnapshotTime,
            Task finish,
            CancellationToken cancellationToken)
        {
            using (var connection = await listener.AcceptTcpClientAsync())
            using (var stream     = connection.GetStream())
            {
                await SendSnapshotBaselineAsync(stream, interval, 42, firstSnapshotTime, cancellationToken);

                var ping = await HardwareMonitorProtocolStream.ReadMessageAsync(stream, cancellationToken);

                Assert.IsInstanceOfType<PingProtocolMessage>(ping);

                await HardwareMonitorProtocolStream.WriteMessageAsync(
                    stream, new PongProtocolMessage { RequestID = ping.RequestID }, cancellationToken);

                var received = await stream.ReadAsync(new byte[1], 0, 1, cancellationToken);

                Assert.AreEqual(0, received);
            }

            using var reconnected = await listener.AcceptTcpClientAsync();
            using var replacement = reconnected.GetStream();

            await SendSnapshotBaselineAsync(replacement, interval, 1, secondSnapshotTime, cancellationToken);
            await finish;
        }

        /// <summary>
        /// Accepts the handshake and subscription. Sends a full snapshot on the supplied transport.
        /// </summary>
        /// <param name="stream">The connected test transport.</param>
        /// <param name="interval">The advertised polling interval.</param>
        /// <param name="revision">The snapshot revision.</param>
        /// <param name="timestampUtc">The snapshot timestamp.</param>
        /// <param name="cancellationToken">Cancels protocol I/O.</param>
        /// <returns>A task that completes when the snapshot has been written.</returns>
        private static async Task SendSnapshotBaselineAsync(
            Stream stream, TimeSpan interval, long revision, DateTime timestampUtc, CancellationToken cancellationToken)
        {
            var hello = await HardwareMonitorProtocolStream.ReadMessageAsync(stream, cancellationToken);

            Assert.IsInstanceOfType<HelloProtocolMessage>(hello);

            await HardwareMonitorProtocolStream.WriteMessageAsync(stream,
                new HelloResultProtocolMessage
                {
                    RequestID = hello.RequestID,
                    Capabilities = new HardwareMonitorProtocolCapabilities { ServiceUpdateInterval = interval },
                }, cancellationToken);

            var request = await HardwareMonitorProtocolStream.ReadMessageAsync(stream, cancellationToken);

            Assert.IsInstanceOfType<SubscribeUpdatesProtocolMessage>(request);

            await HardwareMonitorProtocolStream.WriteMessageAsync(stream,
                new CommandResultProtocolMessage
                {
                    RequestID = request.RequestID,
                    Result    = HardwareMonitorCommandResult.Successful(),
                }, cancellationToken);

            await HardwareMonitorProtocolStream.WriteMessageAsync(stream,
                new HardwareUpdateProtocolMessage
                {
                    Snapshot = new HardwareMonitorSnapshot
                    {
                        SnapshotRevision = revision,
                        TimestampUtc     = timestampUtc,
                    },
                }, cancellationToken);
        }

        /// <summary>
        /// Negotiates CPU sampling, answers the initial ping, then waits to answer the CPU request.
        /// </summary>
        /// <param name="listener">The listener for the test client.</param>
        /// <param name="sampleReceived">Signals receipt of the CPU request.</param>
        /// <param name="sendLateSample">Releases the CPU response.</param>
        /// <param name="cancellationToken">The timeout for protocol reads and writes.</param>
        /// <returns>A task that completes after answering the final ping.</returns>
        private static async Task RunProcessCpuSampleServerAsync(
            TcpListener listener,
            TaskCompletionSource<bool> sampleReceived,
            Task sendLateSample,
            CancellationToken cancellationToken)
        {
            using var connection = await listener.AcceptTcpClientAsync();
            using var stream     = connection.GetStream();

            var hello = await HardwareMonitorProtocolStream.ReadMessageAsync(stream, cancellationToken);

            await HardwareMonitorProtocolStream.WriteMessageAsync(
                stream,
                new HelloResultProtocolMessage
                {
                    RequestID    = hello.RequestID,
                    Capabilities = new HardwareMonitorProtocolCapabilities
                    {
                        ServiceIsElevated                 = true,
                        SupportsServiceProcessCpuSampling = true,
                    },
                },
                cancellationToken);

            var initialPing = await HardwareMonitorProtocolStream.ReadMessageAsync(stream, cancellationToken);

            await HardwareMonitorProtocolStream.WriteMessageAsync(
                stream, new PongProtocolMessage { RequestID = initialPing.RequestID }, cancellationToken);

            // Hold the diagnostic reply until the request no longer has a client-side waiter.
            var request = await HardwareMonitorProtocolStream.ReadMessageAsync(stream, cancellationToken);

            Assert.AreEqual(HardwareMonitorProtocolMessageKind.GetServiceProcessCpuSample, request.Kind);

            sampleReceived.TrySetResult(true);
            await sendLateSample;

            await HardwareMonitorProtocolStream.WriteMessageAsync(
                stream,
                new ServiceProcessCpuSampleProtocolMessage
                {
                    RequestID = request.RequestID,
                    Sample    = new HardwareMonitorProcessCpuSample { ProcessorCount = 1 },
                },
                cancellationToken);

            // Answer a new ping on the original connection after sending the late sample.
            var finalPing = await HardwareMonitorProtocolStream.ReadMessageAsync(stream, cancellationToken);

            Assert.AreEqual(HardwareMonitorProtocolMessageKind.Ping, finalPing.Kind);

            await HardwareMonitorProtocolStream.WriteMessageAsync(
                stream, new PongProtocolMessage { RequestID = finalPing.RequestID }, cancellationToken);
        }

        private static async Task AssertMonitoringHelloFailsAsync(
            HardwareMonitorProtocolMessage helloResponse,
            string expectedMessage)
        {
            await RunOneShotServerAsync(
                helloResponse,
                null,
                async port =>
                {
                    using var client = new TcpHardwareMonitorClient(
                        new HardwareMonitorConnectionOptions
                        {
                            Host = IPAddress.Loopback.ToString(),
                            Port = port,
                        },
                        null,
                        null);
                    var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(
                        () => client.MeasureRoundTripDurationAsync(CancellationToken.None));
                    StringAssert.Contains(exception.Message, expectedMessage);
                });
        }

        private static async Task AssertRemoteUpdateFailsAsync(
            HardwareMonitorProtocolMessage helloResponse,
            HardwareMonitorProtocolMessage requestResponse,
            string expectedMessage)
        {
            await RunOneShotServerAsync(
                helloResponse,
                requestResponse,
                async port =>
                {
                    var client = new TcpRemoteUpdateClient(
                        new HardwareMonitorConnectionOptions
                        {
                            Host = IPAddress.Loopback.ToString(),
                            Port = port,
                        });
                    var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(
                        () => client.CheckAsync(false, CancellationToken.None));
                    StringAssert.Contains(exception.Message, expectedMessage);
                });
        }

        private static HardwareMonitorProtocolMessage CreateValidHelloResponse()
        {
            return new HelloResultProtocolMessage
            {
                Capabilities = new HardwareMonitorProtocolCapabilities(),
            };
        }

        private static async Task RunOneShotServerAsync(
            HardwareMonitorProtocolMessage helloResponse,
            HardwareMonitorProtocolMessage requestResponse,
            Func<int, Task> clientAction)
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            var listener = new TcpListener(IPAddress.Loopback, 0);

            listener.Start();

            using var stopAccept = timeout.Token.Register(listener.Stop);
            var port = ((IPEndPoint)listener.LocalEndpoint).Port;

            var serverTask = RespondOnceAsync(listener, helloResponse, requestResponse, timeout.Token);

            try
            {
                await clientAction(port);
                await serverTask;
            }
            finally
            {
                await StopTestServerAsync(timeout, serverTask);
            }
        }

        /// <summary>
        /// Replies to the Hello message on one connection.
        /// Sends a second response when a request response is supplied.
        /// </summary>
        /// <param name="listener">The listening TCP endpoint.</param>
        /// <param name="helloResponse">The reply to the Hello message.</param>
        /// <param name="requestResponse">The reply to the next request, or null for a Hello exchange only.</param>
        /// <param name="cancellationToken">Cancels the exchange by closing the accepted socket.</param>
        /// <returns>A task that completes when the exchange ends.</returns>
        private static async Task RespondOnceAsync(
            TcpListener listener,
            HardwareMonitorProtocolMessage helloResponse,
            HardwareMonitorProtocolMessage requestResponse,
            CancellationToken cancellationToken)
        {
            using var serverClient = await listener.AcceptTcpClientAsync();
            using var stream       = serverClient.GetStream();
            using var stopClient   = cancellationToken.Register(serverClient.Dispose);
            var helloRequest       = await HardwareMonitorProtocolStream.ReadMessageAsync(stream, cancellationToken);

            helloResponse.RequestID = helloRequest.RequestID;
            await HardwareMonitorProtocolStream.WriteMessageAsync(stream, helloResponse, cancellationToken);

            if (requestResponse != null)
            {
                var request = await HardwareMonitorProtocolStream.ReadMessageAsync(stream, cancellationToken);
                requestResponse.RequestID = request.RequestID;
                await HardwareMonitorProtocolStream.WriteMessageAsync(stream, requestResponse, cancellationToken);
            }
        }

        /// <summary>
        /// Cancels server I/O and drains the server task.
        /// </summary>
        /// <param name="cancellation">The server I/O cancellation source.</param>
        /// <param name="serverTask">The server task to drain.</param>
        private static async Task StopTestServerAsync(
            CancellationTokenSource cancellation, Task serverTask)
        {
            cancellation.Cancel();

            try
            {
                await serverTask;
            }
            catch
            {
                // Preserve the exception from the test body during cleanup.
            }
        }

        #endregion
    }
}

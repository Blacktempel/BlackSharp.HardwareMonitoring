// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using Microsoft.Win32.SafeHandles;
using System.IO.Pipes;
using System.Net;
using System.Net.Sockets;
using System.Security.AccessControl;
using System.Security.Authentication;
using System.Security.Principal;
using PlatformOperatingSystem = BlackSharp.Core.Platform.OperatingSystem;

namespace BlackSharp.HardwareMonitoring.Contracts.Tests.Configuration
{
    /// <summary>
    /// Tests local pipe identity verification and connection handling.
    /// </summary>
    [TestClass]
    public sealed class HardwareMonitorLocalTransportTests
    {
        #region Public

        /// <summary>
        /// Rejects invalid endpoint names consistently for the client and listener.
        /// </summary>
        /// <param name="applicationID">The invalid endpoint identifier.</param>
        [TestMethod]
        [DataRow("")]
        [DataRow("has spaces")]
        [DataRow("directory/file")]
        public async Task InvalidEndpointIdentifierIsRejectedBeforeAccessingIPC(string applicationID)
        {
            // Arrange
            const int port = 8000;

            // Act and assert
            var listenerError = Assert.ThrowsExactly<ArgumentException>(() =>
                HardwareMonitorLocalTransport.Listen(port, "unused-account", applicationID));
            var clientError = await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
                HardwareMonitorLocalTransport.ConnectAsync(port, CancellationToken.None, applicationID));

            // Assert
            Assert.AreEqual("applicationID", listenerError.ParamName);
            Assert.AreEqual("applicationID", clientError.ParamName);
        }

        /// <summary>
        /// Rejects out-of-range ports consistently for the client and listener.
        /// </summary>
        /// <param name="port">The invalid endpoint port.</param>
        [TestMethod]
        [DataRow(0)]
        [DataRow(65536)]
        public async Task InvalidPortIsRejectedBeforeAccessingIPC(int port)
        {
            // Act and assert
            var listenerError = Assert.ThrowsExactly<ArgumentOutOfRangeException>(() =>
                HardwareMonitorLocalTransport.Listen(port, "unused-account"));
            var clientError = await Assert.ThrowsExactlyAsync<ArgumentOutOfRangeException>(() =>
                HardwareMonitorLocalTransport.ConnectAsync(port, CancellationToken.None));

            // Assert
            Assert.AreEqual("port", listenerError.ParamName);
            Assert.AreEqual("port", clientError.ParamName);
        }

        /// <summary>
        /// Checks that an ordinary Windows account cannot claim an authenticated service endpoint.
        /// </summary>
        [TestMethod]
        public void ProtectedPipeListenerRejectsAnUnelevatedCreator()
        {
            if (!PlatformOperatingSystem.IsWindows())
            {
                return;
            }

            // Arrange
            using var identity = WindowsIdentity.GetCurrent();

            if (identity.IsSystem || new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator))
            {
                Assert.Inconclusive("This test requires an unelevated Windows account.");
            }

            var name    = $"SampleApplication.Tests.{Guid.NewGuid():N}";
            var account = identity.User.Value;

            // Act and assert
            var error = Assert.ThrowsExactly<UnauthorizedAccessException>(() =>
                HardwareMonitorLocalTransport.Listen(8000, account, name));

            // Assert
            StringAssert.Contains(error.Message, "must run elevated");
        }

        /// <summary>
        /// Verifies that a pipe owned by an ordinary account is rejected for each application identifier.
        /// </summary>
        /// <param name="applicationID">The application identifier in the pipe name.</param>
        /// <param name="useProbe">Whether to probe the endpoint.</param>
        /// <returns>A task that completes when the pipe rejection has been checked.</returns>
        [TestMethod]
        [DataRow(HardwareMonitorLocalTransport.DefaultApplicationID, false)]
        [DataRow("SampleApplication.Tests", false)]
        [DataRow("SampleApplication.Tests", true)]
        public async Task RejectsPipeOwnedByAnOrdinaryAccount(string applicationID, bool useProbe)
        {
            if (!PlatformOperatingSystem.IsWindows())
            {
                return;
            }

            using var identity = WindowsIdentity.GetCurrent();

            if (identity.IsSystem)
            {
                Assert.Inconclusive("This test requires a non-SYSTEM process.");
            }

            // Arrange

            // Reserve a unique endpoint name and create a pipe owned by the current user.
            using var reservation = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            reservation.Bind(new IPEndPoint(IPAddress.Loopback, 0));

            var port = ((IPEndPoint)reservation.LocalEndPoint).Port;
            var name = FormattableString.Invariant($"{applicationID}.Local.v1.{port}");

            var security = new PipeSecurity();
            security.SetOwner(identity.User);
            security.AddAccessRule(new PipeAccessRule(
                identity.User, (PipeAccessRights)WindowsHardwareMonitorLocalListener.ClientRights, AccessControlType.Allow));

#if NETFRAMEWORK
            using var server = new NamedPipeServerStream(
                name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 0, 0, security);
#else
            using var server = NamedPipeServerStreamAcl.Create(
                name,
                PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.FirstPipeInstance,
                0, 0, security);
#endif

            // Act and assert

            // The production client rights must allow opening the pipe before owner verification rejects it.
            var exception = await Assert.ThrowsExactlyAsync<AuthenticationException>(() =>
                useProbe
                    ? HardwareMonitorLocalTransport.TryConnectAsync(port, CancellationToken.None, applicationID)
                    : HardwareMonitorLocalTransport.ConnectAsync(port, CancellationToken.None, applicationID));

            Assert.AreEqual("The local service pipe is not owned by SYSTEM or Administrators.", exception.Message);
        }

        /// <summary>
        /// Checks that probing a missing Windows pipe returns no stream.
        /// </summary>
        /// <returns>A task that completes after both connection attempts.</returns>
        [TestMethod]
        public async Task MissingPipeIsAProbeResultButAConnectionTimeout()
        {
            if (!PlatformOperatingSystem.IsWindows())
            {
                return;
            }

            // Arrange
            const int port = 8000;
            var applicationID = $"SampleApplication.Tests.{Guid.NewGuid():N}";

            // Act
            using var stream = await HardwareMonitorLocalTransport.TryConnectAsync(port, CancellationToken.None, applicationID);

            // Assert
            Assert.IsNull(stream);

            await Assert.ThrowsExactlyAsync<TimeoutException>(() =>
                HardwareMonitorLocalTransport.ConnectAsync(port, CancellationToken.None, applicationID));
        }

        /// <summary>
        /// Verifies that cancellation interrupts a pending connection to an unavailable local pipe.
        /// </summary>
        /// <param name="useProbe">Whether to probe the endpoint.</param>
        /// <returns>A task that completes when the connection cancellation has been checked.</returns>
        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public async Task CancelsConnectionToMissingPipe(bool useProbe)
        {
            if (!PlatformOperatingSystem.IsWindows())
            {
                return;
            }

            // Arrange

            // Reserve a unique endpoint name but do not start a named pipe.
            using var reservation = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            reservation.Bind(new IPEndPoint(IPAddress.Loopback, 0));

            var port = ((IPEndPoint)reservation.LocalEndPoint).Port;
            using var source = new CancellationTokenSource();

            // Act

            // Start the connection attempt against an absent pipe listener, then cancel it.
            var connection = useProbe
                ? HardwareMonitorLocalTransport.TryConnectAsync(port, source.Token)
                : HardwareMonitorLocalTransport.ConnectAsync(port, source.Token);

            source.Cancel();

            // Assert

            // Awaiting the connection reports cancellation.
            await Assert.ThrowsAsync<OperationCanceledException>(() => connection);
        }

        /// <summary>
        /// Verifies that the listener replaces an abandoned instance and accepts the next client.
        /// </summary>
        /// <returns>A task that completes when data has been read from the accepted client.</returns>
        [TestMethod]
        public async Task AcceptsNextClientAfterFirstClientClosesBeforeAccept()
        {
            if (!PlatformOperatingSystem.IsWindows())
            {
                return;
            }

            // Arrange
            var name = $"SampleApplication.Tests.{Guid.NewGuid():N}";
            using var firstPipe = CreateWaitingPipe(name);

            var replacement = new TestPipeReplacement(name, firstPipe.SafePipeHandle);

            using var listener = new WindowsHardwareMonitorLocalListener(firstPipe, replacement);

            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));

            // Close the first client before the listener starts waiting for a connection.
            using (var abandonedClient = new NamedPipeClientStream(".", name, PipeDirection.InOut))
            {
                await abandonedClient.ConnectAsync(timeout.Token);
            }

            // Act
            var accept = listener.AcceptAsync(timeout.Token);
            using var client = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.Asynchronous);

            await client.ConnectAsync(timeout.Token);
            using var stream = await accept;

            byte marker = 42;
            var buffer = new byte[1];

            var read = stream.ReadAsync(buffer, 0, buffer.Length, timeout.Token);
            await client.WriteAsync(new[] { marker }, 0, 1, timeout.Token);

            var count = await read;

            // Assert
            CollectionAssert.AreEqual(new[] { true, false }, replacement.PredecessorOpenStates);

            Assert.AreEqual(1, count);
            Assert.AreEqual(marker, buffer[0]);
        }

        /// <summary>
        /// Verifies that a replacement failure is propagated and releases the abandoned instance.
        /// </summary>
        /// <returns>A task that completes when the replacement failure has been checked.</returns>
        [TestMethod]
        public async Task PropagatesPipeCreationFailureAfterClientClosesBeforeAccept()
        {
            if (!PlatformOperatingSystem.IsWindows())
            {
                return;
            }

            // Arrange
            var name = $"SampleApplication.Tests.{Guid.NewGuid():N}";
            using var firstPipe = CreateWaitingPipe(name);

            var firstHandle = firstPipe.SafePipeHandle;
            var failure = new IOException("Simulated pipe creation failure.", unchecked((int)0x800700E8));

            using var listener = new WindowsHardwareMonitorLocalListener(
                firstPipe, new TestPipeReplacement(name, firstHandle) { Failure = failure });

            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));

            using (var client = new NamedPipeClientStream(".", name, PipeDirection.InOut))
            {
                await client.ConnectAsync(timeout.Token);
            }

            // Act
            var accept = listener.AcceptAsync(timeout.Token);

            // Assert
            var exception = await Assert.ThrowsExactlyAsync<IOException>(() => accept);

            Assert.AreSame(failure, exception);

            Assert.IsTrue(firstHandle.IsClosed);
        }

        #endregion

        #region Private

        /// <summary>
        /// Creates an asynchronous byte-mode test pipe instance.
        /// </summary>
        /// <param name="name">The unique local test pipe name.</param>
        /// <returns>The waiting server stream.</returns>
        private static NamedPipeServerStream CreateWaitingPipe(string name)
        {
            return new NamedPipeServerStream(
                name, PipeDirection.InOut, NamedPipeServerStream.MaxAllowedServerInstances,
                PipeTransmissionMode.Byte, PipeOptions.Asynchronous);
        }

        #endregion

        #region Nested Types

        /// <summary>
        /// Opens test pipe instances and records whether the original handle remains open.
        /// </summary>
        private sealed class TestPipeReplacement : IWindowsLocalPipeFactory
        {
            #region Constructor

            /// <summary>
            /// Stores the pipe name and the original handle observed by the test.
            /// </summary>
            /// <param name="name">The unique test pipe name.</param>
            /// <param name="originalHandle">The original waiting pipe handle.</param>
            internal TestPipeReplacement(string name, SafePipeHandle originalHandle)
            {
                _name           = name;
                _originalHandle = originalHandle;
            }

            #endregion

            #region Fields

            /// <summary>
            /// The name used for the replacement instances.
            /// </summary>
            private readonly string _name;

            /// <summary>
            /// The original handle checked on each replacement attempt.
            /// </summary>
            private readonly SafePipeHandle _originalHandle;

            #endregion

            #region Properties

            /// <summary>
            /// Gets the original handle's open state for each replacement attempt.
            /// </summary>
            internal List<bool> PredecessorOpenStates { get; } = new();

            /// <summary>
            /// Gets or sets an error to throw on replacement.
            /// </summary>
            internal IOException Failure { get; set; }

            #endregion

            #region Public

            /// <inheritdoc/>
            public NamedPipeServerStream CreateWaitingPipe()
            {
                PredecessorOpenStates.Add(!_originalHandle.IsClosed);

                if (Failure != null)
                {
                    throw Failure;
                }

                return HardwareMonitorLocalTransportTests.CreateWaitingPipe(_name);
            }

            #endregion
        }

        #endregion
    }
}

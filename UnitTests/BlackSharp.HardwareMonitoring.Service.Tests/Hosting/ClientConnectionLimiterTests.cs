// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Protocol.Messages;
using BlackSharp.HardwareMonitoring.Service.Hosting;
using System.Buffers.Binary;
using System.Net;

namespace BlackSharp.HardwareMonitoring.Service.Tests.Hosting
{
    /// <summary>
    /// Verifies connection budgets and frame-size limits.
    /// </summary>
    [TestClass]
    public sealed class ClientConnectionLimiterTests
    {
        #region Public

        /// <summary>
        /// Verifies that the global handshake budget rejects excess connections and permits replacements after release.
        /// </summary>
        [TestMethod]
        public void RejectsGlobalHandshakeOverflowAndReleasesDisconnectedSlots()
        {
            // Arrange
            var limiter = new ClientConnectionLimiter(8, 2, 2);

            // Act
            using var first = limiter.TryReserve(IPAddress.Parse("192.0.2.1"));

            var second = limiter.TryReserve(IPAddress.Parse("192.0.2.2"));

            // Assert
            Assert.IsNotNull(first);
            Assert.IsNotNull(second);

            // Act and assert
            Assert.IsNull(limiter.TryReserve(IPAddress.Parse("192.0.2.3")));

            // Act
            second.Dispose();

            using var replacement = limiter.TryReserve(IPAddress.Parse("192.0.2.3"));

            // Assert
            Assert.IsNotNull(replacement);
        }

        /// <summary>
        /// Verifies that completing authentication retains the connection slot.
        /// </summary>
        [TestMethod]
        public void AuthenticationReleasesOnlyHandshakeSlotAndActiveLimitStillApplies()
        {
            // Arrange
            var limiter = new ClientConnectionLimiter(2, 1, 1);
            var first   = limiter.TryReserve(IPAddress.Loopback);

            Assert.IsNotNull(first);

            // Act
            first.CompleteAuthentication();
            first.CompleteAuthentication();

            using var second = limiter.TryReserve(IPAddress.Loopback);

            // Assert
            Assert.IsNotNull(second);

            // Act
            second.CompleteAuthentication();

            // Act and assert
            Assert.IsNull(limiter.TryReserve(IPAddress.Loopback));

            // Act
            first.Dispose();
            first.Dispose();

            using var replacement = limiter.TryReserve(IPAddress.Loopback);

            // Assert
            Assert.IsNotNull(replacement);
        }

        /// <summary>
        /// Verifies that addresses share a case-insensitive credential quota and disposing a lease releases its slot.
        /// </summary>
        [TestMethod]
        public void AuthenticatedCredentialQuotaIsSharedAcrossAddressesAndReleased()
        {
            // Arrange
            var limiter = new ClientConnectionLimiter(8, 8, 4, 1);

            using var first  = limiter.TryReserve(IPAddress.Parse("192.0.2.1"));
            using var second = limiter.TryReserve(IPAddress.Parse("192.0.2.2"));
            using var other  = limiter.TryReserve(IPAddress.Parse("192.0.2.2"));

            // Act and assert
            Assert.IsTrue (first .TryCompleteAuthentication("dashboard"));
            Assert.IsFalse(second.TryCompleteAuthentication("DASHBOARD"));
            Assert.IsTrue (other .TryCompleteAuthentication("other"));

            first.Dispose();
            Assert.IsTrue(second.TryCompleteAuthentication("dashboard"));
        }

        /// <summary>
        /// Verifies that IPv4 and IPv4-mapped IPv6 addresses share one sender budget.
        /// </summary>
        [TestMethod]
        public void IPv4MappedAddressSharesItsPerSenderHandshakeLimit()
        {
            // Arrange
            var limiter = new ClientConnectionLimiter(8, 8, 1);

            using var first = limiter.TryReserve(IPAddress.Parse("192.0.2.1"));

            Assert.IsNotNull(first);

            // Act and assert
            Assert.IsNull(limiter.TryReserve(IPAddress.Parse("::ffff:192.0.2.1")));

            // Act
            using var other = limiter.TryReserve(IPAddress.Parse("192.0.2.2"));

            // Assert
            Assert.IsNotNull(other);
        }

        /// <summary>
        /// Verifies that an oversized Hello is rejected.
        /// </summary>
        /// <returns>A task that completes when the length-prefix-only rejection has been verified.</returns>
        [TestMethod]
        public async Task OversizedHelloIsRejectedUsingOnlyItsLengthPrefix()
        {
            // Arrange
            var prefix = new byte[4];

            BinaryPrimitives.WriteInt32BigEndian(prefix, 16 * 1024 * 1024);

            using var stream = new MemoryStream(prefix);

            // Act and assert
            await Assert.ThrowsExactlyAsync<InvalidDataException>(() =>
                HardwareMonitorProtocolStream.ReadMessageAsync(stream, CancellationToken.None, 16 * 1024));

            // Assert
            Assert.AreEqual(4L, stream.Position);
        }

        /// <summary>
        /// Verifies that an ordinary Hello remains compatible with the restricted frame reader.
        /// </summary>
        /// <returns>A task that completes when the Hello has been written, read and checked.</returns>
        [TestMethod]
        public async Task SmallHelloStillRoundTripsWithLimitedReader()
        {
            // Arrange
            using var stream = new MemoryStream();

            // Act
            await HardwareMonitorProtocolStream.WriteMessageAsync(
                stream,
                new HelloProtocolMessage
                {
                    AuthenticationToken = "test-token",
                },
                CancellationToken.None);

            stream.Position = 0;

            var message = await HardwareMonitorProtocolStream.ReadMessageAsync(stream, CancellationToken.None, 16 * 1024);

            // Assert
            Assert.AreEqual(HardwareMonitorProtocolMessageKind.Hello, message.Kind);
            Assert.AreEqual("test-token", message.ToMessage<HelloProtocolMessage>().AuthenticationToken);
        }

        #endregion
    }
}

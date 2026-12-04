// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Protocol.Messages;
using System.Buffers.Binary;
using System.Text;
using System.Text.Json;

namespace BlackSharp.HardwareMonitoring.Contracts.Tests.Protocol
{
    /// <summary>
    /// Verifies concrete message selection and protocol frame validation.
    /// </summary>
    [TestClass]
    public sealed class HardwareMonitorProtocolMessageTests
    {
        #region Public

        /// <summary>
        /// Verifies that every defined protocol operation has generated message metadata.
        /// </summary>
        [TestMethod]
        public void EveryDefinedKindHasMessageMetadata()
        {
            // Arrange
            var kinds = Enum.GetValues(typeof(HardwareMonitorProtocolMessageKind))
                .Cast<HardwareMonitorProtocolMessageKind>();

            // Act and Assert
            // Check every defined operation except the unspecified marker.
            foreach (var kind in kinds)
            {
                if (kind == HardwareMonitorProtocolMessageKind.Unknown)
                {
                    continue;
                }

                Assert.IsNotNull(HardwareMonitorProtocolMessageTypes.GetTypeInfo(kind));
            }
        }

        /// <summary>
        /// Verifies that a received message retains its concrete payload type.
        /// </summary>
        /// <returns>A task that completes after the message is checked.</returns>
        [TestMethod]
        public async Task ReadMessageSelectsConcreteTypeFromKind()
        {
            // Arrange
            using var stream = new MemoryStream();
            var request = new SetManualFanDutyPercentProtocolMessage
            {
                RequestID   = 17,
                HardwareID  = "hardware",
                ControlID   = "fan",
                DutyPercent = 42,
            };

            await HardwareMonitorProtocolStream.WriteMessageAsync(stream, request, CancellationToken.None);
            stream.Position = 0;

            // Act
            var received = (await HardwareMonitorProtocolStream.ReadMessageAsync(stream, CancellationToken.None))
                .ToMessage<SetManualFanDutyPercentProtocolMessage>();

            // Assert
            Assert.AreEqual(17        , received.RequestID  );
            Assert.AreEqual("hardware", received.HardwareID );
            Assert.AreEqual("fan"     , received.ControlID  );
            Assert.AreEqual(42        , received.DutyPercent);
        }

        /// <summary>
        /// Verifies that a payload-free message serializes only shared fields.
        /// </summary>
        /// <returns>A task that completes after the JSON payload is checked.</returns>
        [TestMethod]
        public async Task PingMessageContainsOnlyKindAndRequestID()
        {
            // Arrange
            using var stream = new MemoryStream();

            // Act
            await HardwareMonitorProtocolStream.WriteMessageAsync(
                stream, new PingProtocolMessage { RequestID = 23 }, CancellationToken.None);

            using var document = JsonDocument.Parse(stream.ToArray().AsMemory(sizeof(int)));

            // Assert
            Assert.AreEqual(2, document.RootElement.EnumerateObject().Count());
            Assert.AreEqual((int)HardwareMonitorProtocolMessageKind.Ping, document.RootElement.GetProperty("Kind").GetInt32());
            Assert.AreEqual(23, document.RootElement.GetProperty("RequestID").GetInt64());
        }

        /// <summary>
        /// Verifies that an unknown message discriminator is rejected.
        /// </summary>
        /// <returns>A task that completes after the invalid frame is rejected.</returns>
        [TestMethod]
        public async Task ReadMessageRejectsUnknownKind()
        {
            // Arrange
            var payload = Encoding.UTF8.GetBytes("{\"Kind\":2147483647,\"RequestID\":1}");
            var frame = new byte[sizeof(int) + payload.Length];

            BinaryPrimitives.WriteInt32BigEndian(frame.AsSpan(0, sizeof(int)), payload.Length);

            payload.CopyTo(frame.AsSpan(sizeof(int)));
            using var stream = new MemoryStream(frame);

            // Act and Assert
            await Assert.ThrowsExactlyAsync<InvalidDataException>(
                () => HardwareMonitorProtocolStream.ReadMessageAsync(stream, CancellationToken.None));
        }

        /// <summary>
        /// Verifies that callers cannot disable or extend the transport's payload size ceiling.
        /// </summary>
        /// <param name="limit">The invalid frame limit in bytes.</param>
        [TestMethod]
        [DataRow(0)]
        [DataRow(int.MaxValue)]
        public async Task RejectsAnInvalidFrameLimitBeforeReading(int limit)
        {
            // Arrange
            using var stream = new MemoryStream(new byte[sizeof(int)]);

            // Act and assert
            var error = await Assert.ThrowsExactlyAsync<ArgumentOutOfRangeException>(
                () => HardwareMonitorProtocolStream.ReadMessageAsync(stream, CancellationToken.None, limit));

            // Assert
            Assert.AreEqual("maximumMessageSize", error.ParamName);
            Assert.AreEqual(0L, stream.Position);
        }

        /// <summary>
        /// Verifies that protocol frames must have an object payload with a numeric top-level kind.
        /// </summary>
        /// <param name="json">The malformed protocol body.</param>
        /// <param name="expectedError">The error identifying the malformed shape.</param>
        [TestMethod]
        [DataRow("[]", "Invalid protocol message.")]
        [DataRow("{\"nested\":{\"Kind\":1}}", "The protocol message kind is missing or invalid.")]
        [DataRow("{\"Kind\":\"Ping\"}", "The protocol message kind is missing or invalid.")]
        public async Task ReadMessageRejectsInvalidPayloadShape(string json, string expectedError)
        {
            // Arrange
            var bytes = Encoding.UTF8.GetBytes(json);
            var frame = new byte[sizeof(int) + bytes.Length];

            BinaryPrimitives.WriteInt32BigEndian(frame.AsSpan(0, sizeof(int)), bytes.Length);
            bytes.CopyTo(frame.AsSpan(sizeof(int)));

            using var stream = new MemoryStream(frame);

            // Act and assert
            var error = await Assert.ThrowsExactlyAsync<InvalidDataException>(
                () => HardwareMonitorProtocolStream.ReadMessageAsync(stream, CancellationToken.None));

            // Assert
            Assert.AreEqual(expectedError, error.Message);
        }

        /// <summary>
        /// Verifies that rejected message types cannot write even a partial frame.
        /// </summary>
        [TestMethod]
        public async Task WriteMessageRejectsMismatchedKindBeforeWritingTheFrame()
        {
            // Arrange
            using var stream = new MemoryStream();
            var message      = new MislabeledPingMessage();

            // Act and assert
            var error = await Assert.ThrowsExactlyAsync<InvalidDataException>(
                () => HardwareMonitorProtocolStream.WriteMessageAsync(stream, message, CancellationToken.None));

            // Assert
            Assert.AreEqual("The protocol message type does not match its kind.", error.Message);
            Assert.AreEqual(0L, stream.Length);
        }

        /// <summary>
        /// Verifies that casting to a different concrete message type fails.
        /// </summary>
        [TestMethod]
        public void ToMessageRejectsAnotherType()
        {
            // Arrange
            HardwareMonitorProtocolMessage message = new PingProtocolMessage();

            // Act and Assert
            Assert.ThrowsExactly<InvalidDataException>(() => message.ToMessage<PongProtocolMessage>());
        }

        #endregion

        #region Nested Types

        /// <summary>
        /// Advertises the ping discriminator on a different protocol message type.
        /// </summary>
        private sealed class MislabeledPingMessage : HardwareMonitorProtocolMessage
        {
            #region Properties

            /// <inheritdoc/>
            public override HardwareMonitorProtocolMessageKind Kind => HardwareMonitorProtocolMessageKind.Ping;

            #endregion
        }

        #endregion
    }
}

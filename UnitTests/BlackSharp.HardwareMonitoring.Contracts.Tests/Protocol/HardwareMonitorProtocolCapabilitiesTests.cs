// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Export;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Protocol.Messages;

namespace BlackSharp.HardwareMonitoring.Contracts.Tests.Protocol
{
    /// <summary>
    /// Verifies the behavior of hardware monitor protocol capabilities.
    /// </summary>
    [TestClass]
    public sealed class HardwareMonitorProtocolCapabilitiesTests
    {
        #region Public

        /// <summary>
        /// Verifies that service process metadata round trips.
        /// </summary>
        /// <returns>A task that completes after protocol serialization is verified.</returns>
        [TestMethod]
        public async Task ServiceProcessMetadataRoundTrips()
        {
            // Arrange
            var message = new HelloResultProtocolMessage
            {
                RequestID = 42,
                Capabilities = new HardwareMonitorProtocolCapabilities
                {
                    ProtocolVersion          = HardwareMonitorProtocolDefaults.ProtocolVersion,
                    ServiceIsElevated        = true,
                    ServiceProcessID         = 1234,
                    StartWithOperatingSystem = true,
                    ServiceStartupPriority   = HardwareMonitorServiceStartupPriority.High,
                    ServiceOperatingSystem   = "Ubuntu 24.04.2 LTS 64-Bit (Linux 6.8.0)",
                },
            };

            using var stream = new MemoryStream();

            await HardwareMonitorProtocolStream.WriteMessageAsync(stream, message, CancellationToken.None);

            stream.Position = 0;

            // Act
            var roundTrippedMessage =
                (await HardwareMonitorProtocolStream.ReadMessageAsync(stream, CancellationToken.None))
                    .ToMessage<HelloResultProtocolMessage>();

            // Assert
            Assert.IsNotNull(roundTrippedMessage.Capabilities);

            Assert.IsTrue(roundTrippedMessage.Capabilities.ServiceIsElevated);
            Assert.IsTrue(roundTrippedMessage.Capabilities.StartWithOperatingSystem);

            Assert.AreEqual(HardwareMonitorServiceStartupPriority.High, roundTrippedMessage.Capabilities.ServiceStartupPriority);
            Assert.AreEqual(1234, roundTrippedMessage.Capabilities.ServiceProcessID);
            Assert.AreEqual(
                "Ubuntu 24.04.2 LTS 64-Bit (Linux 6.8.0)",
                roundTrippedMessage.Capabilities.ServiceOperatingSystem);
        }

        /// <summary>
        /// Verifies that recorded sensor observations survive protocol serialization.
        /// </summary>
        /// <returns>A task that completes after the serialized observations are checked.</returns>
        [TestMethod]
        public async Task RecordedHistoryMessageRoundTrips()
        {
            // Arrange
            var observedUtc = new DateTime(2026, 10, 20, 12, 0, 0, DateTimeKind.Utc);

            var message = new RecordedSensorHistoryProtocolMessage
            {
                RequestID       = 43,
                RecordedHistory =
                [
                    new SensorHistoryPoint { TimestampUtc = observedUtc, Value = 42.5 },
                    new SensorHistoryPoint { TimestampUtc = observedUtc.AddSeconds(30), Value = null },
                ],
            };

            using var stream = new MemoryStream();
            await HardwareMonitorProtocolStream.WriteMessageAsync(stream, message, CancellationToken.None);
            stream.Position = 0;

            // Act
            var restored = (await HardwareMonitorProtocolStream.ReadMessageAsync(stream, CancellationToken.None))
                .ToMessage<RecordedSensorHistoryProtocolMessage>();

            // Assert
            Assert.AreEqual(HardwareMonitorProtocolMessageKind.RecordedSensorHistory, restored.Kind);
            Assert.AreEqual(43, restored.RequestID);

            Assert.HasCount(2, restored.RecordedHistory);

            Assert.AreEqual(observedUtc, restored.RecordedHistory[0].TimestampUtc);
            Assert.AreEqual(42.5, restored.RecordedHistory[0].Value);

            Assert.IsNull(restored.RecordedHistory[1].Value);
        }

#endregion
    }
}

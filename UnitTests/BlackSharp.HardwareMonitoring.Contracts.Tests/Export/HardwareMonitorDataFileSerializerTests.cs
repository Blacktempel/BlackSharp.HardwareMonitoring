// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Export;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace BlackSharp.HardwareMonitoring.Contracts.Tests.Export
{
    /// <summary>
    /// Verifies the strict hardware data JSON format.
    /// </summary>
    [TestClass]
    public sealed class HardwareMonitorDataFileSerializerTests
    {
        #region Public

        /// <summary>
        /// Verifies that a complete snapshot survives a JSON round trip.
        /// </summary>
        [TestMethod]
        public void RoundTripPreservesSnapshot()
        {
            // Arrange
            var source = CreateDataFile();

            // Act
            var json   = HardwareMonitorDataFileSerializer.SerializeToUtf8Bytes(source);
            var result = HardwareMonitorDataFileSerializer.Deserialize(json);

            // Assert
            Assert.AreEqual(source.CaptureID                , result.CaptureID                            );
            Assert.AreEqual(source.ReportHash               , result.ReportHash                           );
            Assert.AreEqual(source.ReportKind               , result.ReportKind                           );
            Assert.AreEqual(source.Snapshot.SnapshotRevision, result.Snapshot.SnapshotRevision            );
            Assert.AreEqual("CPU Package"                   , result.Snapshot.Hardware[0].Sensors[0].Name );
            Assert.AreEqual(52.5                            , result.Snapshot.Hardware[0].Sensors[0].Value);
            Assert.AreEqual((ushort)0x1234                  , result.Snapshot.SMBusCandidates[0].DeviceID );

            var processor = result.Snapshot.Hardware.Single();

            Assert.AreEqual("Family", processor.Information.Single().Children.Single().Name);
            Assert.AreEqual("enabled", processor.State.Single().Children.Single().RawValue);

            StringAssert.Contains(Encoding.UTF8.GetString(json), "\"hardwareKind\": \"CPU\"");
            StringAssert.Contains(Encoding.UTF8.GetString(json), "\"reportHash\":");

            Assert.IsFalse(Encoding.UTF8.GetString(json).Contains("\"sensorHistories\"", StringComparison.Ordinal));
        }

        /// <summary>
        /// Verifies that a different schema version is rejected as incompatible.
        /// </summary>
        [TestMethod]
        public void Deserialize_RejectsDifferentSchemaVersion()
        {
            // Arrange
            var json = Encoding.UTF8.GetString(
                HardwareMonitorDataFileSerializer.SerializeToUtf8Bytes(CreateDataFile()));

            json = json.Replace(
                "\"schemaVersion\": 1",
                "\"schemaVersion\": 2");

            // Act and assert
            Assert.ThrowsExactly<InvalidDataException>(() =>
                HardwareMonitorDataFileSerializer.Deserialize(Encoding.UTF8.GetBytes(json)));
        }

        /// <summary>
        /// Verifies that undeclared JSON fields are rejected during validation.
        /// </summary>
        [TestMethod]
        public void Deserialize_RejectsUnknownProperties()
        {
            // Arrange
            var json = Encoding.UTF8.GetString(
                HardwareMonitorDataFileSerializer.SerializeToUtf8Bytes(CreateDataFile()));

            json = json.Insert(json.IndexOf('{') + 1, "\"unsupported\":true,");

            // Act and assert
            Assert.ThrowsExactly<InvalidDataException>(() =>
                HardwareMonitorDataFileSerializer.Deserialize(Encoding.UTF8.GetBytes(json)));
        }

        /// <summary>
        /// Verifies that stream serialization and import retain the hardware snapshot.
        /// </summary>
        /// <returns>A task that completes after the streamed round trip.</returns>
        [TestMethod]
        public async Task StreamRoundTripPreservesSnapshot()
        {
            // Arrange
            var source = CreateDataFile();
            using var stream = new MemoryStream();

            // Act
            await HardwareMonitorDataFileSerializer.SerializeAsync(stream, source, CancellationToken.None);
            stream.Position = 0;

            var result = HardwareMonitorDataFileSerializer.Deserialize(stream);

            // Assert
            Assert.AreEqual(source.CaptureID, result.CaptureID);
            Assert.AreEqual(source.Snapshot.SnapshotRevision, result.Snapshot.SnapshotRevision);
        }

        /// <summary>
        /// Verifies that stream import rejects missing, malformed or incomplete data.
        /// </summary>
        /// <param name="payload">The invalid JSON supplied by the capture file.</param>
        [TestMethod]
        [DataRow("")]
        [DataRow("{")]
        [DataRow("null")]
        public void StreamImportRejectsInvalidCapture(string payload)
        {
            // Arrange
            using var stream = new MemoryStream(Encoding.UTF8.GetBytes(payload));

            // Act and assert
            Assert.ThrowsExactly<InvalidDataException>(() => HardwareMonitorDataFileSerializer.Deserialize(stream));
        }

        /// <summary>
        /// Verifies that import rejects hashes that cannot represent a SHA3-512 digest.
        /// </summary>
        /// <param name="character">The character used in the invalid hash.</param>
        /// <param name="length">The length of the invalid hash.</param>
        [TestMethod]
        [DataRow('A', 127)]
        [DataRow('Z', 128)]
        public void DeserializeRejectsInvalidReportHash(char character, int length)
        {
            // Arrange
            var source = CreateDataFile();
            var json   = Encoding.UTF8.GetString(HardwareMonitorDataFileSerializer.SerializeToUtf8Bytes(source));
            var input  = Encoding.UTF8.GetBytes(json.Replace(source.ReportHash, new string(character, length)));

            // Act and assert
            var exception = Assert.ThrowsExactly<InvalidDataException>(() => HardwareMonitorDataFileSerializer.Deserialize(input));

            // Assert
            StringAssert.Contains(exception.Message, "SHA3-512");
        }

        /// <summary>
        /// Rejects damaged capture headers even when the snapshot itself is valid.
        /// </summary>
        /// <param name="property">The JSON metadata property to replace.</param>
        /// <param name="value">The replacement JSON value.</param>
        /// <param name="expectedError">The error identifying the invalid metadata.</param>
        [TestMethod]
        [DataRow("formatIdentifier", "\"other-format\"", "format identifier")]
        [DataRow("captureID"       , "\"not-a-guid\""  , "capture identifier")]
        [DataRow("capturedUtc"     , "\"0001-01-01T00:00:00Z\"", "capture timestamp")]
        [DataRow("reportKind"      , "12000"           , "report kind")]
        [DataRow("snapshot"        , "null"            , "hardware snapshot")]
        public void DeserializeRejectsDamagedCaptureMetadata(string property, string value, string expectedError)
        {
            // Arrange
            var original = HardwareMonitorDataFileSerializer.SerializeToUtf8Bytes(CreateDataFile());
            var document = JsonNode.Parse(original).AsObject();

            document[property] = JsonNode.Parse(value);

            var input = JsonSerializer.SerializeToUtf8Bytes(document);

            // Act and assert
            var exception = Assert.ThrowsExactly<InvalidDataException>(() => HardwareMonitorDataFileSerializer.Deserialize(input));

            // Assert
            StringAssert.Contains(exception.Message, expectedError);
        }

        /// <summary>
        /// Rejects damaged metadata stored alongside the recorded sensor database.
        /// </summary>
        /// <param name="input">The malformed or incomplete metadata document.</param>
        /// <param name="expectedError">The error identifying how the metadata is invalid.</param>
        [TestMethod]
        [DataRow(""                             , "empty")]
        [DataRow("{"                            , "invalid JSON")]
        [DataRow("{\"sourceDisplayName\":null}"  , "incomplete hardware metadata")]
        public void SensorHistoryDatabaseRejectsInvalidMetadata(string input, string expectedError)
        {
            // Arrange
            var json = Encoding.UTF8.GetBytes(input);

            // Act and assert
            var exception = Assert.ThrowsExactly<InvalidDataException>(() =>
                SensorHistoryDatabaseMetadataSerializer.Deserialize(json));

            // Assert
            StringAssert.Contains(exception.Message, expectedError);
        }

        /// <summary>
        /// Verifies that a hardware tree accepts the documented depth but rejects a deeper capture.
        /// </summary>
        [TestMethod]
        public void HardwareDepthLimitRejectsOneMoreLevel()
        {
            // Arrange
            var node = new HardwareModel { HardwareID = "leaf" };

            // Build a chain with the deepest supported hardware node.
            for (int depth = 1; depth < HardwareMonitorDataFileSerializer.MaximumTreeDepth; ++depth)
            {
                node = new HardwareModel
                {
                    HardwareID  = "node-" + depth,
                    SubHardware = new[] { node },
                };
            }

            var overLimit = new HardwareModel
            {
                HardwareID  = "additional-root",
                SubHardware = new[] { node },
            };

            // Act and assert
            HardwareMonitorDataFileSerializer.ValidateHardware(new[] { node });
            var exception = Assert.ThrowsExactly<InvalidDataException>(() =>
                HardwareMonitorDataFileSerializer.ValidateHardware(new[] { overLimit }));

            // Assert
            StringAssert.Contains(exception.Message, "hierarchy limit");
        }

        /// <summary>
        /// Verifies that incomplete information and state models are rejected at a nested level.
        /// </summary>
        [TestMethod]
        public void HardwareValidationRejectsIncompleteNestedMetadata()
        {
            // Arrange
            var incompleteInformation = new HardwareModel
            {
                Information =
                [
                    new InformationModel
                    {
                        Children = [new InformationModel { Children = null }],
                    },
                ],
            };
            var incompleteState = new HardwareModel
            {
                State =
                [
                    new HardwareStateModel
                    {
                        Children = [new HardwareStateModel { Children = null }],
                    },
                ],
            };

            // Act and assert
            var informationError = Assert.ThrowsExactly<InvalidDataException>(() =>
                HardwareMonitorDataFileSerializer.ValidateHardware(new[] { incompleteInformation }));
            var stateError = Assert.ThrowsExactly<InvalidDataException>(() =>
                HardwareMonitorDataFileSerializer.ValidateHardware(new[] { incompleteState }));

            // Assert
            StringAssert.Contains(informationError.Message, "incomplete information node");
            StringAssert.Contains(stateError.Message, "incomplete state node");
        }

        /// <summary>
        /// Rejects snapshots that exceed the shared item limit across hardware and sensor nodes.
        /// </summary>
        [TestMethod]
        public void HardwareValidationEnforcesTheCombinedItemLimit()
        {
            // Arrange
            var sensor = new SensorModel { SensorID = "sensor" };
            var exact  = new HardwareModel
            {
                Sensors = Enumerable.Repeat(sensor, HardwareMonitorDataFileSerializer.MaximumNodeCount - 1).ToArray(),
            };

            // Act and assert
            HardwareMonitorDataFileSerializer.ValidateHardware(new[] { exact });

            var error = Assert.ThrowsExactly<InvalidDataException>(() =>
                HardwareMonitorDataFileSerializer.ValidateHardware(new[] { exact, new HardwareModel() }));

            // Assert
            StringAssert.Contains(error.Message, "item limit");
        }

        /// <summary>
        /// Verifies that capture import and export reject streams that do not support the size checks.
        /// </summary>
        [TestMethod]
        public async Task CapturesRequireSeekableStreams()
        {
            // Arrange
            var dataFile = CreateDataFile();
            using var unseekable = new UnseekableCaptureStream();

            // Act and assert
            var readError  = Assert.ThrowsExactly<ArgumentException>(() => HardwareMonitorDataFileSerializer.Deserialize(unseekable));
            var writeError = await Assert.ThrowsExactlyAsync<ArgumentException>(() =>
                HardwareMonitorDataFileSerializer.SerializeAsync(unseekable, dataFile, CancellationToken.None));

            // Assert
            Assert.AreEqual("input", readError.ParamName);
            Assert.AreEqual("output", writeError.ParamName);
            Assert.AreEqual(0L, unseekable.Length);
        }

        /// <summary>
        /// Verifies that the import rejects an oversized capture. The stream position stays at zero.
        /// </summary>
        [TestMethod]
        public void ImportRejectsOversizedCaptureBeforeReading()
        {
            // Arrange
            using var source = new OversizedCaptureStream();

            // Act and assert
            var error = Assert.ThrowsExactly<InvalidDataException>(() => HardwareMonitorDataFileSerializer.Deserialize(source));

            // Assert
            StringAssert.Contains(error.Message, "size limit");
            Assert.AreEqual(0L, source.Position);
        }

        /// <summary>
        /// Verifies that missing hardware nodes and required sensor collections are reported as damaged data.
        /// </summary>
        [TestMethod]
        public void HardwareValidationRejectsMissingNodesAndRequiredCollections()
        {
            // Arrange
            var incomplete = new HardwareModel { Sensors = null };

            // Act and assert
            var missingNode = Assert.ThrowsExactly<InvalidDataException>(() =>
                HardwareMonitorDataFileSerializer.ValidateHardware(new HardwareModel[] { null }));
            var missingCollection = Assert.ThrowsExactly<InvalidDataException>(() =>
                HardwareMonitorDataFileSerializer.ValidateHardware(new[] { incomplete }));

            // Assert
            StringAssert.Contains(missingNode.Message, "null node");
            StringAssert.Contains(missingCollection.Message, "incomplete hardware node");
        }

        /// <summary>
        /// Verifies that malformed hardware collection entries are rejected.
        /// </summary>
        [TestMethod]
        public void SerializeRejectsNullSensorEntries()
        {
            // Arrange
            var source   = CreateDataFile();
            var hardware = source.Snapshot.Hardware[0];
            var malformed = new HardwareMonitorDataFile
            {
                CaptureID             = source.CaptureID,
                CapturedUtc           = source.CapturedUtc,
                ApplicationVersion    = source.ApplicationVersion,
                SourceCulture         = source.SourceCulture,
                SourceDisplayName     = source.SourceDisplayName,
                SourceOperatingSystem = source.SourceOperatingSystem,
                ReportKind            = source.ReportKind,
                ReportHash            = source.ReportHash,
                Snapshot              = new HardwareMonitorSnapshot
                {
                    SnapshotRevision = source.Snapshot.SnapshotRevision,
                    TimestampUtc     = source.Snapshot.TimestampUtc,
                    Hardware        =
                    [
                        new HardwareModel
                        {
                            HardwareID   = hardware.HardwareID,
                            Name         = hardware.Name,
                            HardwareKind = hardware.HardwareKind,
                            Sensors      = [null!],
                        },
                    ],
                },
            };

            // Act and assert
            Assert.ThrowsExactly<InvalidDataException>(() =>
                HardwareMonitorDataFileSerializer.SerializeToUtf8Bytes(malformed));
        }

        #endregion

        #region Private

        /// <summary>
        /// Creates a representative valid hardware data document.
        /// </summary>
        /// <returns>The test document.</returns>
        private static HardwareMonitorDataFile CreateDataFile()
        {
            var capturedUtc = new DateTime(2026, 9, 6, 12, 30, 0, DateTimeKind.Utc);

            return new HardwareMonitorDataFile
            {
                CaptureID             = Guid.NewGuid().ToString("D"),
                CapturedUtc           = capturedUtc,
                ApplicationVersion    = "1.0.0",
                SourceCulture         = "en-US",
                SourceDisplayName     = "Test system",
                SourceOperatingSystem = "Test OS",
                ReportKind            = HardwareMonitorReportKind.Extended,
                ReportHash            = new string('A', HardwareMonitorDataFileSerializer.ReportHashHexLength),
                Snapshot              = new HardwareMonitorSnapshot
                {
                    SnapshotRevision = 42,
                    TimestampUtc     = capturedUtc,
                    SMBusCandidates  = new[]
                    {
                        new SMBusCandidateModel { VendorID = 0x8086, DeviceID = 0x1234, PCIAddress = 0x010200 },
                    },
                    Hardware         =
                    [
                        new HardwareModel
                        {
                            HardwareID   = "cpu/0",
                            Name         = "CPU",
                            HardwareKind = HardwareKind.CPU,
                            Information  =
                            [
                                new InformationModel
                                {
                                    Name     = "Processor",
                                    Children = [new InformationModel { Name = "Family", Value = "Sample" }],
                                },
                            ],
                            State        =
                            [
                                new HardwareStateModel
                                {
                                    Name     = "Capabilities",
                                    Children = [new HardwareStateModel { Name = "Example capability", RawValue = "enabled" }],
                                },
                            ],
                            Sensors      =
                            [
                                new SensorModel
                                {
                                    SensorID     = "cpu/0/temperature/package",
                                    Name         = "CPU Package",
                                    SensorKind   = SensorKind.Temperature,
                                    Value        = 52.5,
                                    Unit         = HardwareMonitorUnits.Celsius,
                                    TimestampUtc = capturedUtc,
                                },
                            ],
                        },
                    ],
                },
            };
        }

        #endregion

        #region Nested Types

        /// <summary>
        /// Represents a stream whose payload length cannot be determined by seeking.
        /// </summary>
        private sealed class UnseekableCaptureStream : MemoryStream
        {
            #region Properties

            /// <inheritdoc/>
            public override bool CanSeek => false;

            #endregion
        }

        /// <summary>
        /// Reports a capture length beyond the supported size limit.
        /// </summary>
        private sealed class OversizedCaptureStream : MemoryStream
        {
            #region Properties

            /// <inheritdoc/>
            public override long Length => HardwareMonitorDataFileSerializer.MaximumFileSizeBytes + 1L;

            #endregion
        }

        #endregion
    }
}

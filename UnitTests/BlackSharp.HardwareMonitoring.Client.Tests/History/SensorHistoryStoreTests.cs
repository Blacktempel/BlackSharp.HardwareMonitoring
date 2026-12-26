// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Client.History;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;

namespace BlackSharp.HardwareMonitoring.Client.Tests.History
{
    /// <summary>
    /// Verifies live history retention and sample values using synthetic snapshots.
    /// </summary>
    [TestClass]
    public sealed class SensorHistoryStoreTests
    {
        #region Public

        /// <summary>
        /// Verifies that subsecond observations and unchanged values remain distinct points.
        /// </summary>
        [TestMethod]
        public void SubsecondUpdatesRetainEveryValue()
        {
            // Arrange
            var store = new SensorHistoryStore(TimeSpan.FromMinutes(15));
            var start = DateTime.UtcNow;

            // Act
            for (int index = 0; index < 5; ++index)
            {
                store.AddSnapshot(CreateSnapshot(index + 1, 42), start.AddMilliseconds(index * 100));
            }

            store.AddSnapshot(CreateSnapshot(5, 42), start.AddSeconds(1));

            var samples = store.GetSamples("device", "sensor");

            // Assert
            Assert.HasCount(5, samples);

            Assert.AreEqual(start.AddMilliseconds(400), samples[4].TimestampUtc);

            Assert.IsTrue(samples.All(sample => sample.Value == 42));
        }

        /// <summary>
        /// Verifies full precision for large sensor values in history storage.
        /// </summary>
        [TestMethod]
        public void LargeSensorValueRetainsDoublePrecision()
        {
            // Arrange
            const double largeValue = 8_000_000_000_000_001d;

            var store = new SensorHistoryStore(TimeSpan.FromMinutes(15));

            // Act
            store.AddSnapshot(CreateSnapshot(1, largeValue), DateTime.UtcNow);

            // Assert
            var samples = store.GetSamples("device", "sensor");

            Assert.HasCount(1, samples);

            Assert.AreEqual(largeValue, samples[0].Value);
        }

        /// <summary>
        /// Verifies expiration and chronological copies across multiple buffer segments.
        /// </summary>
        [TestMethod]
        public void ExpirationPreservesSubsecondPointsAcrossSegments()
        {
            // Arrange
            var store = new SensorHistoryStore(TimeSpan.FromSeconds(10));
            var start = DateTime.UtcNow.AddSeconds(5);

            // Act
            for (int index = 0; index < 1200; ++index)
            {
                store.AddSnapshot(CreateSnapshot(index + 1, index), start.AddMilliseconds(index * 10));
            }

            var samples = store.GetSamples("device", "sensor");

            // Assert
            Assert.HasCount(1001, samples);

            Assert.AreEqual( 199.0, samples[0].Value);
            Assert.AreEqual(1199.0, samples[samples.Count - 1].Value);
            Assert.AreEqual(start.AddMilliseconds(1990), samples[0].TimestampUtc);
        }

        /// <summary>
        /// Verifies that missing values and connection loss break a sensor line.
        /// </summary>
        [TestMethod]
        public void MissingValueAndDisconnectionCreateGaps()
        {
            // Arrange
            var store = new SensorHistoryStore(TimeSpan.FromMinutes(15));
            var start = DateTime.UtcNow;

            // Act
            store.AddSnapshot(CreateSnapshot(1, 12, true), start);
            store.AddSnapshot(CreateSnapshot(2, null, true), start.AddSeconds(1));

            store.MarkDisconnected();

            var samples = store.GetSamples("device", "sensor");

            // Assert
            Assert.HasCount(3, samples);

            Assert.AreEqual(12.0, samples[0].Value);

            Assert.IsTrue(double.IsNaN(samples[1].Value));
            Assert.IsTrue(double.IsNaN(samples[2].Value));
        }

        /// <summary>
        /// Verifies that shortening retention removes old points immediately.
        /// </summary>
        [TestMethod]
        public void DurationChangeTrimsExistingHistory()
        {
            // Arrange
            var store = new SensorHistoryStore(TimeSpan.FromMinutes(60));
            var start = DateTime.UtcNow.AddMinutes(-20);

            store.AddSnapshot(CreateSnapshot(1, 1), start);
            store.AddSnapshot(CreateSnapshot(2, 2), start.AddMinutes(15));

            // Act
            store.SetDuration(TimeSpan.FromMinutes(10));

            var samples = store.GetSamples("device", "sensor");

            // Assert
            Assert.HasCount(1, samples);

            Assert.AreEqual(2.0, samples[0].Value);

            store.Clear();
            Assert.IsEmpty(store.GetSamples("device", "sensor"));
        }

        /// <summary>
        /// Verifies that retention removes a hardware group whose final reading expires.
        /// </summary>
        [TestMethod]
        public void HistoryExpirationRemovesHardwareWithNoRemainingSeries()
        {
            // Arrange
            var store = new SensorHistoryStore(TimeSpan.FromSeconds(30));
            var start = DateTime.UtcNow.AddSeconds(-10);

            store.MarkDisconnected();
            store.AddSnapshot(CreateSnapshot(1, 42), start);

            var next = new HardwareMonitorSnapshot
            {
                SnapshotRevision = 2,
                TimestampUtc     = start.AddMinutes(1),
                Hardware         =
                [
                    null,
                    new HardwareModel
                    {
                        HardwareID = "new-device",
                        Sensors    = [null, new SensorModel { SensorID = "sensor", Value = 71 }],
                    },
                ],
            };

            // Act
            store.AddSnapshot(next, next.TimestampUtc);
            var retained = store.Capture();

            // Assert
            Assert.IsEmpty(store.GetSamples("device", "sensor"));
            Assert.HasCount(1, retained);
            Assert.AreEqual("new-device", retained[0].HardwareID);
            Assert.AreEqual(71D, retained[0].Samples.Single().Value.GetValueOrDefault());
        }

        /// <summary>
        /// Verifies that captured histories preserve gaps between observed values.
        /// </summary>
        [TestMethod]
        public void CapturedHistoryPreservesMissingValues()
        {
            // Arrange
            var store = new SensorHistoryStore(TimeSpan.FromMinutes(15));
            var start = DateTime.UtcNow.AddSeconds(-2);

            store.AddSnapshot(CreateSnapshot(1, 12), start);
            store.AddSnapshot(CreateSnapshot(2, null), start.AddSeconds(1));

            // Act
            var captured = store.Capture();

            // Assert
            Assert.HasCount(1, captured);
            Assert.HasCount(2, captured[0].Samples);

            Assert.IsNull(captured[0].Samples[1].Value);

            Assert.AreEqual(12.0, captured[0].Samples[0].Value);
        }

        /// <summary>
        /// Verifies that export copies every sensor, including sensors below nested hardware.
        /// </summary>
        [TestMethod]
        public void CaptureIncludesAllHardwareAndSensorSeries()
        {
            // Arrange
            var store = new SensorHistoryStore(TimeSpan.FromMinutes(15));

            var snapshot = new HardwareMonitorSnapshot
            {
                SnapshotRevision = 1,
                TimestampUtc     = DateTime.UtcNow,
                Hardware         =
                [
                    new HardwareModel
                    {
                        HardwareID = "first",
                        Sensors    =
                        [
                            new SensorModel { SensorID = "temperature", Value = 40 },
                            new SensorModel { SensorID = "voltage", Value = 12 },
                        ],
                        SubHardware =
                        [
                            new HardwareModel
                            {
                                HardwareID = "nested",
                                Sensors    = [new SensorModel { SensorID = "load", Value = 75 }],
                            },
                        ],
                    },
                ],
            };

            // Act
            store.AddSnapshot(snapshot);
            var captured = store.Capture();
            var selected = store.Capture(new HashSet<string> { "nested" });

            // Assert
            Assert.HasCount(3, captured);
            Assert.AreEqual("load", selected.Single().SensorID);

            Assert.IsTrue(captured.Any(series => series.HardwareID == "first" && series.SensorID == "temperature"));
            Assert.IsTrue(captured.Any(series => series.HardwareID == "first" && series.SensorID == "voltage"));
            Assert.IsTrue(captured.Any(series => series.HardwareID == "nested" && series.SensorID == "load"));
        }

        /// <summary>
        /// Verifies timestamp alignment, partial expiration and reuse when a sensor disappears between updates.
        /// </summary>
        [TestMethod]
        public void IntermittentSensorPreservesOnlyItsOwnObservationsAcrossSegments()
        {
            // Arrange
            var store = new SensorHistoryStore(TimeSpan.FromSeconds(6));
            var start = DateTime.UtcNow.AddSeconds(5);

            // Act: Record every update for the continuous sensor but leave a gap in observation for the intermittent sensor.
            for (int index = 0; index < 750; ++index)
            {
                var sensors = index < 300 || index >= 600
                    ? new[]
                    {
                        new SensorModel { SensorID = "continuous", Value = index },
                        new SensorModel { SensorID = "intermittent", Value = index == 650 ? null : (double?)index },
                    }
                    : new[] { new SensorModel { SensorID = "continuous", Value = index } };

                store.AddSnapshot(new HardwareMonitorSnapshot
                {
                    SnapshotRevision = index,
                    TimestampUtc     = start.AddMilliseconds(index * 10),
                    Hardware         = new[] { new HardwareModel { HardwareID = "device", Sensors = sensors } },
                }, start.AddMilliseconds(index * 10));
            }

            var samples = store.GetSamples("DEVICE", "INTERMITTENT");
            var captured = store.Capture().Single(series => series.SensorID == "intermittent").Samples;
            var retained = Enumerable.Range(149, 151).Concat(Enumerable.Range(600, 150)).ToArray();

            // Assert: absence creates no point; an explicitly missing reading is still a gap.
            Assert.HasCount(601, store.GetSamples("device", "continuous"));

            CollectionAssert.AreEqual(retained.Select(index => start.AddMilliseconds(index * 10)).ToArray(),
                samples.Select(sample => sample.TimestampUtc).ToArray());
            CollectionAssert.AreEqual(samples.Select(sample => sample.TimestampUtc).ToArray(),
                captured.Select(sample => sample.TimestampUtc).ToArray());
            CollectionAssert.AreEqual(retained.Select(index => index == 650 ? null : (double?)index).ToArray(),
                captured.Select(sample => sample.Value).ToArray());

            Assert.IsTrue(double.IsNaN(samples[201].Value));

            // Act
            store.AddSnapshot(CreateSnapshot(750, 42), start.AddMilliseconds(13_500));

            // Assert
            Assert.IsEmpty(store.GetSamples("device", "intermittent"));

            Assert.HasCount(1, store.Capture());
            Assert.HasCount(301, samples);
        }

        /// <summary>
        /// Verifies that readings with the same sensor ID in one update retain their order and shared timestamp.
        /// </summary>
        [TestMethod]
        public void RepeatedSensorIDPreservesBothPointsAtOneObservation()
        {
            // Arrange
            var store = new SensorHistoryStore(TimeSpan.FromMinutes(15));
            var time  = DateTime.UtcNow;

            var snapshot = new HardwareMonitorSnapshot
            {
                SnapshotRevision = 1,
                TimestampUtc     = time,
                Hardware         = new[]
                {
                    new HardwareModel
                    {
                        HardwareID = "device",
                        Sensors    = new[]
                        {
                            new SensorModel { SensorID = "sensor", Value = 12 },
                            new SensorModel { SensorID = "SENSOR", Value = 18 },
                        },
                    },
                },
            };

            // Act
            store.AddSnapshot(snapshot, time);
            store.AddSnapshot(snapshot, time.AddSeconds(1));
            store.AddSnapshot(CreateSnapshot(2, 21), time);

            var samples = store.GetSamples("device", "sensor");

            // Assert
            CollectionAssert.AreEqual(new[] { 12d, 18d, 21d }, samples.Select(sample => sample.Value).ToArray());
            CollectionAssert.AreEqual(new[] { time, time, time.AddTicks(1) }, samples.Select(sample => sample.TimestampUtc).ToArray());
        }

        /// <summary>
        /// Verifies that reconnecting to an unchanged snapshot resumes the sensor series after a gap.
        /// </summary>
        [TestMethod]
        public void ReconnectAcceptsTheSameSnapshotAfterAGap()
        {
            // Arrange
            var store    = new SensorHistoryStore(TimeSpan.FromMinutes(15));
            var start    = DateTime.UtcNow.AddMinutes(1);
            var snapshot = CreateSnapshot(1, 42);

            store.AddSnapshot(snapshot, start);

            // Act
            store.MarkDisconnected();
            store.AddSnapshot(snapshot, start.AddTicks(2));

            var captured = store.Capture().Single().Samples;

            // Assert
            CollectionAssert.AreEqual(new double?[] { 42, null, 42 }, captured.Select(sample => sample.Value).ToArray());
            CollectionAssert.AreEqual(new[] { start, start.AddTicks(1), start.AddTicks(2) },
                captured.Select(sample => sample.TimestampUtc).ToArray());
        }

        /// <summary>
        /// Verifies that clearing history resets the observation clock and preserves previous captures.
        /// </summary>
        [TestMethod]
        public void ClearStartsANewHistoryForTheSameSnapshot()
        {
            // Arrange
            var store    = new SensorHistoryStore(TimeSpan.FromMinutes(15));
            var start    = DateTime.UtcNow;
            var snapshot = CreateSnapshot(1, 42);

            store.AddSnapshot(snapshot, start.AddSeconds(1));

            var previous = store.Capture().Single().Samples;

            // Act
            store.Clear();

            var cleared = store.Capture();

            store.AddSnapshot(snapshot, start);

            var current = store.GetSamples("device", "sensor").Single();

            // Assert
            Assert.IsEmpty(cleared);
            Assert.AreEqual(start, current.TimestampUtc);
            Assert.AreEqual(42d, current.Value);
            Assert.AreEqual(start.AddSeconds(1), previous.Single().TimestampUtc);
        }

        /// <summary>
        /// Verifies that a new source timestamp is accepted even when the revision is unchanged.
        /// </summary>
        [TestMethod]
        public void ChangedSourceTimestampPreservesTheNextReading()
        {
            // Arrange
            var store = new SensorHistoryStore(TimeSpan.FromMinutes(15));
            var start = DateTime.UtcNow;
            var first = CreateSnapshot(1, 12);
            var next  = new HardwareMonitorSnapshot
            {
                SnapshotRevision = first.SnapshotRevision,
                TimestampUtc     = first.TimestampUtc.AddSeconds(1),
                Hardware         = CreateSnapshot(1, 18).Hardware,
            };

            // Act
            store.AddSnapshot(first, start);
            store.AddSnapshot(next, start.AddSeconds(1));

            var samples = store.GetSamples("device", "sensor");

            // Assert
            CollectionAssert.AreEqual(new[] { 12d, 18d }, samples.Select(sample => sample.Value).ToArray());
        }

        /// <summary>
        /// Verifies that nonfinite values appear as gaps between valid readings.
        /// </summary>
        /// <param name="reading">The nonfinite sensor reading.</param>
        [TestMethod]
        [DataRow(double.NaN)]
        [DataRow(double.PositiveInfinity)]
        [DataRow(double.NegativeInfinity)]
        public void NonfiniteReadingsBecomeGaps(double reading)
        {
            // Arrange
            var store = new SensorHistoryStore(TimeSpan.FromMinutes(15));
            var start = DateTime.UtcNow;

            // Act
            store.AddSnapshot(CreateSnapshot(1, 12), start);
            store.AddSnapshot(CreateSnapshot(2, reading), start.AddSeconds(1));
            store.AddSnapshot(CreateSnapshot(3, 18), start.AddSeconds(2));

            var samples  = store.GetSamples("device", "sensor");
            var captured = store.Capture().Single().Samples;

            // Assert
            Assert.HasCount(3, samples);
            Assert.IsTrue(double.IsNaN(samples[1].Value));
            CollectionAssert.AreEqual(new double?[] { 12, null, 18 }, captured.Select(sample => sample.Value).ToArray());
        }

        /// <summary>
        /// Verifies that missing telemetry entries are ignored. An unnamed sensor remains accessible.
        /// </summary>
        [TestMethod]
        public void MissingTelemetryEntriesDoNotHideAnUnnamedSensor()
        {
            // Arrange
            var store = new SensorHistoryStore(TimeSpan.FromMinutes(15));
            var start = DateTime.UtcNow;

            var empty = new HardwareMonitorSnapshot { SnapshotRevision = 1, Hardware = null };
            var next  = new HardwareMonitorSnapshot
            {
                SnapshotRevision = 2,
                Hardware         = new[]
                {
                    null,
                    new HardwareModel { HardwareID = "empty", Sensors = null, SubHardware = null },
                    new HardwareModel
                    {
                        HardwareID = null,
                        Sensors    = new[] { null, new SensorModel { SensorID = null, Value = 42 } },
                    },
                },
            };

            // Act
            store.AddSnapshot(empty, start);
            store.AddSnapshot(next, start.AddSeconds(1));

            var captured = store.Capture().Single();

            // Assert
            Assert.AreEqual(string.Empty, captured.HardwareID);
            Assert.AreEqual(string.Empty, captured.SensorID);
            Assert.AreEqual(42d, store.GetSamples(null, null).Single().Value);
            Assert.IsEmpty(store.GetSamples(string.Empty, "not-present"));
        }

        /// <summary>
        /// Verifies that an invalid duration is rejected during construction and updates.
        /// </summary>
        /// <param name="seconds">The invalid duration in seconds.</param>
        [TestMethod]
        [DataRow(0)]
        [DataRow(-1)]
        public void InvalidDurationLeavesTheCurrentRetentionUnchanged(int seconds)
        {
            // Arrange
            var duration = TimeSpan.FromMinutes(15);
            var invalid  = TimeSpan.FromSeconds(seconds);
            var store    = new SensorHistoryStore(duration);

            // Act
            var constructionError = Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new SensorHistoryStore(invalid));
            var updateError       = Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => store.SetDuration(invalid));

            // Assert
            Assert.AreEqual("duration", constructionError.ParamName);
            Assert.AreEqual("duration", updateError.ParamName);
            Assert.AreEqual(duration, store.Duration);
        }

        /// <summary>
        /// Verifies that the store rejects a missing snapshot before changing the history.
        /// </summary>
        [TestMethod]
        public void NullSnapshotLeavesTheHistoryUnchanged()
        {
            // Arrange
            var store = new SensorHistoryStore(TimeSpan.FromMinutes(15));

            store.AddSnapshot(CreateSnapshot(1, 42));

            // Act
            var error = Assert.ThrowsExactly<ArgumentNullException>(() => store.AddSnapshot(null));

            // Assert
            Assert.AreEqual("snapshot", error.ParamName);
            Assert.AreEqual(42d, store.GetSamples("device", "sensor").Single().Value);
        }

        #endregion

        #region Private

        /// <summary>
        /// Creates a single-sensor snapshot for the history tests.
        /// </summary>
        /// <param name="revision">The protocol revision.</param>
        /// <param name="value">The sensor value, or a missing value.</param>
        /// <param name="nested">Whether the device is nested below another hardware node.</param>
        /// <returns>A complete test snapshot.</returns>
        private static HardwareMonitorSnapshot CreateSnapshot(long revision, double? value, bool nested = false)
        {
            var device = new HardwareModel
            {
                HardwareID = "device",
                Sensors    = new[]
                {
                    new SensorModel
                    {
                        SensorID = "sensor",
                        Value    = value,
                    },
                },
            };

            return new HardwareMonitorSnapshot
            {
                SnapshotRevision = revision,
                TimestampUtc     = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(revision),
                Hardware         = nested
                    ? new[] { new HardwareModel { HardwareID = "parent", SubHardware = new[] { device } } }
                    : new[] { device },
            };
        }

        #endregion
    }
}

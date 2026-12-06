// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Protocol.Messages;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;
using System.Text.Json;

namespace BlackSharp.HardwareMonitoring.Contracts.Tests.Protocol
{
    /// <summary>
    /// Verifies the behavior of hardware monitor delta.
    /// </summary>
    [TestClass]
    public sealed class HardwareMonitorDeltaTests
    {
        #region Public

        /// <summary>
        /// Verifies that a sensor rename is sent.
        /// </summary>
        [TestMethod]
        public void DeltaPropagatesSensorNameWithoutChangingTheReading()
        {
            // Arrange
            var timestamp = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

            var previous  = CreateSnapshot(1, new HardwareModel
            {
                HardwareID = "device",
                Sensors    = new[]
                {
                    new SensorModel
                    {
                        SensorID     = "sensor",
                        Name         = "Temperature",
                        Value        = 41D,
                        TimestampUtc = timestamp
                    },
                },
            });

            var current = CreateSnapshot(2, new HardwareModel
            {
                HardwareID = "device",
                Sensors    = new[]
                {
                    new SensorModel
                    {
                        SensorID     = "sensor",
                        Name         = "Temperatur",
                        Value        = 41D,
                        TimestampUtc = timestamp
                    },
                },
            });

            // Act
            var succeeded = HardwareMonitorDeltaBuilder.TryBuildDelta(previous, current, out var delta);
            var updated   = HardwareMonitorDeltaApplier.ApplyDelta(previous, delta).Hardware[0].Sensors[0];

            // Assert
            Assert.IsTrue(succeeded);

            Assert.AreEqual("sensor", updated.SensorID);
            Assert.AreEqual("Temperatur", updated.Name);
            Assert.AreEqual(41D, updated.Value);
            Assert.AreEqual(timestamp, updated.TimestampUtc);
        }

        /// <summary>
        /// Verifies delta propagation and JSON serialization of a changed manual target with unknown measured duty.
        /// </summary>
        /// <param name="targetPercent">The replacement manual target, or null when no target is available.</param>
        [TestMethod]
        [DataRow(0D)]
        [DataRow(64D)]
        [DataRow(null)]
        public void DeltaPropagatesManualTargetChanges(double? targetPercent)
        {
            // Arrange
            var previous = CreateSnapshot(1, new HardwareModel
            {
                HardwareID = "device",
                Controls   = new[]
                {
                    new ControlModel
                    {
                        ControlID         = "fan",
                        IsFanControl      = true,
                        CurrentMode       = FanControlMode.ManualDuty,
                        ManualDutyPercent = 33,
                    },
                },
            });
            var current = CreateSnapshot(2, new HardwareModel
            {
                HardwareID = "device",
                Controls   = new[]
                {
                    new ControlModel
                    {
                        ControlID         = "fan",
                        IsFanControl      = true,
                        CurrentMode       = FanControlMode.ManualDuty,
                        ManualDutyPercent = targetPercent,
                    },
                },
            });

            // Act
            var succeeded = HardwareMonitorDeltaBuilder.TryBuildDelta(previous, current, out var delta);
            var applied   = HardwareMonitorDeltaApplier.ApplyDelta(previous, delta);
            var control   = applied.Hardware[0].Controls[0];
            var roundTrip = JsonSerializer.Deserialize<ControlModel>(JsonSerializer.Serialize(control));

            // Assert
            Assert.IsTrue(succeeded);

            Assert.AreEqual(targetPercent, control.ManualDutyPercent);

            Assert.IsNull(control.CurrentDutyPercent);

            Assert.AreEqual(targetPercent, roundTrip.ManualDutyPercent);

            Assert.IsNull(roundTrip.CurrentDutyPercent);
        }

        /// <summary>
        /// Verifies that provider results are sent only when their displayed state changes.
        /// </summary>
        [TestMethod]
        public void DeltaUpdatesProviderDiagnosticsAndRetainsUnchangedResults()
        {
            // Arrange
            var initialResult = new ProviderDiscoveryStatusModel
            {
                Name                    = "Example",
                InitializationSucceeded = true,
                DiscoverySucceeded      = true,
                HardwareCount           = 1,
            };

            var previous = new HardwareMonitorSnapshot
            {
                SnapshotRevision    = 1,
                ProviderDiagnostics = new[] { initialResult },
            };

            var unchanged = new HardwareMonitorSnapshot
            {
                SnapshotRevision    = 2,
                ProviderDiagnostics = new[]
                {
                    new ProviderDiscoveryStatusModel
                    {
                        Name                    = "Example",
                        InitializationSucceeded = true,
                        DiscoverySucceeded      = true,
                        HardwareCount           = 1,
                    },
                },
            };

            var failed = new HardwareMonitorSnapshot
            {
                SnapshotRevision    = 3,
                ProviderDiagnostics = new[]
                {
                    new ProviderDiscoveryStatusModel
                    {
                        Name                    = "Example",
                        InitializationSucceeded = true,
                        DiscoverySucceeded      = false,
                        Error                   = "Discovery failed.",
                    },
                },
            };

            // Act
            Assert.IsTrue(HardwareMonitorDeltaBuilder.TryBuildDelta(previous, unchanged, out var unchangedDelta));
            var retained = HardwareMonitorDeltaApplier.ApplyDelta(previous, unchangedDelta);

            Assert.IsTrue(HardwareMonitorDeltaBuilder.TryBuildDelta(unchanged, failed, out var failedDelta));

            var transmitted = JsonSerializer.Deserialize<HardwareMonitorDelta>(
                JsonSerializer.Serialize(failedDelta));
            var updated = HardwareMonitorDeltaApplier.ApplyDelta(unchanged, transmitted);

            // Assert
            Assert.IsNull(unchangedDelta.ProviderDiagnostics);

            Assert.AreSame(previous.ProviderDiagnostics, retained.ProviderDiagnostics);

            Assert.IsFalse(updated.ProviderDiagnostics[0].DiscoverySucceeded);

            Assert.AreEqual("Discovery failed.", updated.ProviderDiagnostics[0].Error);
        }

        /// <summary>
        /// Verifies value equality and hash codes for provider detection results.
        /// </summary>
        [TestMethod]
        public void ProviderDiagnosticsCompareAllValues()
        {
            // Arrange
            var baseline   = CreateProviderResult();
            var equivalent = CreateProviderResult();

            var changed = new[]
            {
                CreateProviderResult("Other"),
                CreateProviderResult(wasSkipped: true),
                CreateProviderResult(isDisabled: true),
                CreateProviderResult(initializationSucceeded: false),
                CreateProviderResult(discoverySucceeded: false),
                CreateProviderResult(hardwareCount: 2),
                CreateProviderResult(error: "Changed"),
                CreateProviderResult(lastAttemptUtc: new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc)),
            };

            ProviderDiscoveryStatusModel missing = null;

            // Act
            var differences = changed.Select(result => baseline != result).ToArray();

            // Assert
            Assert.IsTrue(baseline == equivalent);
            Assert.IsFalse(baseline != equivalent);
            Assert.IsTrue(baseline.Equals(equivalent));
            Assert.IsTrue(baseline.Equals((object)equivalent));

            Assert.AreEqual(baseline.GetHashCode(), equivalent.GetHashCode());

            Assert.IsTrue(differences.All(isDifferent => isDifferent));
            Assert.IsTrue(missing == null);
            Assert.IsFalse(baseline == missing);
            Assert.IsTrue(baseline != missing);
            Assert.IsFalse(baseline.Equals((object)"Other"));
        }

        /// <summary>
        /// Ensures passive PCI candidate metadata survives a delta update.
        /// </summary>
        [TestMethod]
        public void DeltaPreservesSMBusCandidateInventory()
        {
            var previous = CreateSnapshot(1);

            var current = new HardwareMonitorSnapshot
            {
                SnapshotRevision      = 2,
                Hardware              = previous.Hardware,
                DriverAssemblyVersion = "1.0.0+drivercommit",
                DriverHash            = "HAWKSHA3512",
                SMBusCandidates       = new[]
                {
                    new SMBusCandidateModel { VendorID = 0x8086, DeviceID = 0x1234, PCIAddress = 0x010200 },
                },
            };

            Assert.IsTrue(HardwareMonitorDeltaBuilder.TryBuildDelta(previous, current, out var delta));

            var applied = HardwareMonitorDeltaApplier.ApplyDelta(previous, delta);

            Assert.AreEqual(1, applied.SMBusCandidates.Count);
            Assert.AreEqual((ushort)0x1234, applied.SMBusCandidates[0].DeviceID);
            Assert.AreEqual("1.0.0+drivercommit", applied.DriverAssemblyVersion);
            Assert.AreEqual("HAWKSHA3512", applied.DriverHash);

            Assert.IsFalse(applied.SMBusCandidates[0].IsVerified);
        }

        /// <summary>
        /// Verifies that applies many sensor updates removals and additions.
        /// </summary>
        [TestMethod]
        public void AppliesManySensorUpdatesRemovalsAndAdditions()
        {
            // Arrange
            var previousSensors = Enumerable.Range(0, 1000)
                .Select(index => CreateSensor(index, index))
                .ToArray();
            var currentSensors  = Enumerable.Range(1, 1000)
                .Select(index => CreateSensor(index, index * 2.0))
                .ToArray();
            var previous = CreateSnapshot(1, previousSensors);

            // Act
            var current = CreateSnapshot(2, currentSensors, 42);

            // Assert
            Assert.IsTrue(HardwareMonitorDeltaBuilder.TryBuildDelta(previous, current, out var delta));

            var applied = HardwareMonitorDeltaApplier.ApplyDelta(previous, delta);
            var sensors = applied.Hardware.Single().Sensors;

            Assert.AreEqual(2   , applied.SnapshotRevision                );
            Assert.AreEqual(42  , applied.SensorUpdateDurationMilliseconds);
            Assert.AreEqual(1000, sensors.Count                           );

            Assert.IsFalse(sensors.Any(sensor => sensor.SensorID == "Sensor/0"));

            Assert.AreEqual(2.0   , sensors.Single(sensor => sensor.SensorID == "Sensor/1").Value   );
            Assert.AreEqual(2000.0, sensors.Single(sensor => sensor.SensorID == "Sensor/1000").Value);
        }

        /// <summary>
        /// Verifies that a stale-state change is delivered even when the value stays absent.
        /// </summary>
        [TestMethod]
        public void DeltaPreservesSensorStaleTransitions()
        {
            // Arrange
            var previous = CreateSnapshot(1, [new SensorModel { SensorID = "Sensor/0", Value = null, LastValidValue = 42.0, StaleAfterMissingValues = 25 }]);
            var current  = CreateSnapshot(2, [new SensorModel { SensorID = "Sensor/0", Value = null, LastValidValue = 42.0, StaleAfterMissingValues = 25, IsStale = true }]);

            // Act
            Assert.IsTrue(HardwareMonitorDeltaBuilder.TryBuildDelta(previous, current, out var delta));

            var applied = HardwareMonitorDeltaApplier.ApplyDelta(previous, delta);

            // Assert
            Assert.IsTrue(applied.Hardware.Single().Sensors.Single().IsStale);
            Assert.AreEqual(42.0, applied.Hardware.Single().Sensors.Single().LastValidValue);
            Assert.IsTrue(JsonSerializer.Serialize(applied).Contains(nameof(SensorModel.MissingValueStreak), StringComparison.Ordinal));
        }

        /// <summary>
        /// Verifies that preserves unchanged hardware branches.
        /// </summary>
        [TestMethod]
        public void PreservesUnchangedHardwareBranches()
        {
            // Arrange
            var unchanged = new HardwareModel
            {
                HardwareID = "Hardware/unchanged",
                Name       = "Unchanged",
                Sensors    = new[] { CreateSensor(1, 1) },
            };

            var changedPrevious = new HardwareModel
            {
                HardwareID = "Hardware/changed",
                Name       = "Changed",
                Sensors    = new[] { CreateSensor(2, 2) },
            };

            var changedCurrent = new HardwareModel
            {
                HardwareID = "Hardware/changed",
                Name       = "Changed",
                Sensors    = new[] { CreateSensor(2, 3) },
            };

            var previous = CreateSnapshot(1, unchanged, changedPrevious);

            // Act
            var current = CreateSnapshot(2, unchanged, changedCurrent);

            // Assert
            Assert.IsTrue(HardwareMonitorDeltaBuilder.TryBuildDelta(previous, current, out var delta));

            var applied = HardwareMonitorDeltaApplier.ApplyDelta(previous, delta);

            Assert.AreSame(unchanged, applied.Hardware[0]);

            Assert.AreNotSame(changedPrevious, applied.Hardware[1]);

            Assert.AreEqual(3.0, applied.Hardware[1].Sensors.Single().Value);
        }

        /// <summary>
        /// Verifies that removes sensor only from owning hardware.
        /// </summary>
        [TestMethod]
        public void RemovesSensorOnlyFromOwningHardware()
        {
            // Arrange
            var sharedID = "Sensor/shared";
            var firstPrevious = new HardwareModel
            {
                HardwareID = "Hardware/first",
                Name       = "First",
                Sensors    = new[] { CreateSensor(sharedID, 1) },
            };

            var second = new HardwareModel
            {
                HardwareID = "Hardware/second",
                Name       = "Second",
                Sensors    = new[] { CreateSensor(sharedID, 2) },
            };

            var firstCurrent = new HardwareModel
            {
                HardwareID = "Hardware/first",
                Name       = "First",
                Sensors    = Array.Empty<SensorModel>(),
            };

            var previous = CreateSnapshot(1, firstPrevious, second);

            // Act
            var current = CreateSnapshot(2, firstCurrent, second);

            // Assert
            Assert.IsTrue(HardwareMonitorDeltaBuilder.TryBuildDelta(previous, current, out var delta));

            var applied = HardwareMonitorDeltaApplier.ApplyDelta(previous, delta);

            Assert.AreEqual(0       , applied.Hardware[0].Sensors.Count      );
            Assert.AreEqual(1       , applied.Hardware[1].Sensors.Count      );
            Assert.AreEqual(sharedID, applied.Hardware[1].Sensors[0].SensorID);
        }

        /// <summary>
        /// Verifies that protocol stream round trips delta with hardware scoped removal.
        /// </summary>
        /// <returns>A task that completes when the delta round trip finishes.</returns>
        [TestMethod]
        public async Task ProtocolStreamRoundTripsDeltaWithHardwareScopedRemoval()
        {
            // Arrange
            var message = new HardwareUpdateProtocolMessage
            {
                Delta = new HardwareMonitorDelta
                {
                    BaseSnapshotRevision  = 1,
                    SnapshotRevision      = 2,
                    DriverAssemblyVersion = "1.0.0+drivercommit",
                    DriverHash            = "HAWKSHA3512",
                    RemovedSensors        = new[]
                    {
                        new HardwareItemRemovalModel
                        {
                            HardwareID = "Hardware/0",
                            ItemID     = "Sensor/0",
                        },
                    },
                },
            };

            using var stream = new MemoryStream();

            await HardwareMonitorProtocolStream.WriteMessageAsync(stream, message, CancellationToken.None);
            stream.Position = 0;

            // Act
            var result = (await HardwareMonitorProtocolStream.ReadMessageAsync(stream, CancellationToken.None))
                .ToMessage<HardwareUpdateProtocolMessage>();

            // Assert
            Assert.AreEqual(HardwareMonitorProtocolMessageKind.HardwareUpdate, result.Kind                                    );
            Assert.AreEqual("Hardware/0"                                     , result.Delta.RemovedSensors.Single().HardwareID);
            Assert.AreEqual("Sensor/0"                                       , result.Delta.RemovedSensors.Single().ItemID    );
            Assert.AreEqual("1.0.0+drivercommit"                             , result.Delta.DriverAssemblyVersion);
            Assert.AreEqual("HAWKSHA3512"                                    , result.Delta.DriverHash);
        }

        /// <summary>
        /// Ensures remote driver metadata survives a full snapshot protocol message.
        /// </summary>
        /// <returns>A task representing the protocol round trip.</returns>
        [TestMethod]
        public async Task ProtocolStreamRoundTripsSnapshotWithDriverMetadata()
        {
            var message = new HardwareUpdateProtocolMessage
            {
                Snapshot = new HardwareMonitorSnapshot
                {
                    DriverAssemblyVersion = "1.0.0+drivercommit",
                    DriverHash            = "HAWKSHA3512",
                },
            };

            using var stream = new MemoryStream();

            await HardwareMonitorProtocolStream.WriteMessageAsync(stream, message, CancellationToken.None);
            stream.Position = 0;

            var result = (await HardwareMonitorProtocolStream.ReadMessageAsync(stream, CancellationToken.None))
                .ToMessage<HardwareUpdateProtocolMessage>();

            Assert.AreEqual("1.0.0+drivercommit", result.Snapshot.DriverAssemblyVersion);
            Assert.AreEqual("HAWKSHA3512"       , result.Snapshot.DriverHash);
        }

        /// <summary>
        /// Verifies recursive sensor, control, state, and sub-hardware changes in one delta.
        /// </summary>
        [TestMethod]
        public void AppliesCompleteRecursiveHardwareChanges()
        {
            // Arrange
            var previous = new HardwareMonitorSnapshot
            {
                SnapshotRevision = 7,
                Hardware = new[]
                {
                    new HardwareModel
                    {
                        HardwareID   = "hardware/main",
                        Name         = "Main",
                        HardwareKind = HardwareKind.CPU,
                        Manufacturer = "Vendor",
                        Model        = "Model",
                        SerialNumber = "Serial",
                        Information  = new[]
                        {
                            CreateInformation("information/a", "A", "one"),
                            CreateInformation("information/b", "B", "two"),
                        },
                        State = new[]
                        {
                            CreateState("state/a", "old"),
                        },
                        Sensors = new[]
                        {
                            CreateSensor("sensor/a", 1),
                            CreateSensor("sensor/b", 2),
                        },
                        Controls = new[]
                        {
                            CreateControl("control/a", 20),
                            CreateControl("control/b", 30),
                        },
                        SubHardware = new[]
                        {
                            new HardwareModel
                            {
                                HardwareID = "hardware/child",
                                Name       = "Child",
                                Sensors    = new[] { CreateSensor("sensor/child", 3) },
                            },
                        },
                    },
                },
            };
            var current = new HardwareMonitorSnapshot
            {
                SnapshotRevision                 = 8,
                SensorUpdateDurationMilliseconds = 12,
                DriverError                      = "driver warning",
                TimestampUtc                     = DateTime.UtcNow,
                Hardware = new[]
                {
                    new HardwareModel
                    {
                        HardwareID   = "hardware/main",
                        Name         = "Main",
                        HardwareKind = HardwareKind.CPU,
                        Manufacturer = "Vendor",
                        Model        = "Model",
                        SerialNumber = "Serial",
                        Information  = new[]
                        {
                            CreateInformation("information/b", "B", "two"),
                            CreateInformation("information/a", "A", "one"),
                        },
                        State = new[]
                        {
                            CreateState("state/a", "new"),
                        },
                        Sensors = new[]
                        {
                            CreateSensor("sensor/a", 10),
                            CreateSensor("sensor/c", 30),
                        },
                        Controls = new[]
                        {
                            CreateControl("control/a", 40),
                            CreateControl("control/c", 50),
                        },
                        SubHardware = new[]
                        {
                            new HardwareModel
                            {
                                HardwareID = "hardware/child",
                                Name       = "Child",
                                Sensors    = new[] { CreateSensor("sensor/child", 4) },
                            },
                        },
                    },
                },
            };

            // Act and assert
            Assert.IsTrue(HardwareMonitorDeltaBuilder.TryBuildDelta(previous, current, out var delta));

            var applied = HardwareMonitorDeltaApplier.ApplyDelta(previous, delta);

            // Assert
            Assert.AreEqual(8               , applied.SnapshotRevision                                                         );
            Assert.AreEqual("driver warning", applied.DriverError                                                              );
            Assert.AreEqual(10              , applied.Hardware[0].Sensors.Single(sensor => sensor.SensorID == "sensor/a").Value);
            Assert.AreEqual(30              , applied.Hardware[0].Sensors.Single(sensor => sensor.SensorID == "sensor/c").Value);

            Assert.IsFalse(applied.Hardware[0].Sensors.Any(sensor => sensor.SensorID == "sensor/b"));

            Assert.AreEqual(40, applied.Hardware[0].Controls.Single(control => control.ControlID == "control/a").CurrentDutyPercent);
            Assert.AreEqual(50, applied.Hardware[0].Controls.Single(control => control.ControlID == "control/c").CurrentDutyPercent);

            Assert.IsFalse(applied.Hardware[0].Controls.Any(control => control.ControlID == "control/b"));

            Assert.AreEqual("new", applied.Hardware[0].State.Single().Value                       );
            Assert.AreEqual(4    , applied.Hardware[0].SubHardware.Single().Sensors.Single().Value);
        }

        /// <summary>
        /// Verifies that nested metadata cannot be silently changed by a value delta.
        /// </summary>
        [TestMethod]
        public void NestedInformationChangeRequiresAFullSnapshot()
        {
            // Arrange
            var previous = CreateSnapshot(1, new HardwareModel
            {
                HardwareID  = "hardware",
                Information = [new InformationModel
                {
                    InformationID = "clock",
                    Name          = "Clock",
                    Children      = [CreateInformation("base", "Base clock", "old")],
                }],
            });
            var current = CreateSnapshot(2, new HardwareModel
            {
                HardwareID  = "hardware",
                Information = [new InformationModel
                {
                    InformationID = "clock",
                    Name          = "Clock",
                    Children      = [CreateInformation("base", "Base clock", "new")],
                }],
            });

            // Act
            var canSendDelta = HardwareMonitorDeltaBuilder.TryBuildDelta(previous, current, out var delta);

            // Assert
            Assert.IsFalse(canSendDelta);
            Assert.IsNull(delta);
        }

        /// <summary>
        /// Verifies that duplicate state identifiers in an older snapshot trigger a complete state update.
        /// </summary>
        [TestMethod]
        public void DuplicateStateIdentifiersTriggerACompleteStateUpdate()
        {
            // Arrange
            var previous = CreateSnapshot(1, new HardwareModel
            {
                HardwareID = "hardware",
                State      = [CreateState("state/0", "first"), CreateState("STATE/0", "second")],
            });
            var current = CreateSnapshot(2, new HardwareModel
            {
                HardwareID = "hardware",
                State      = [CreateState("state/0", "first"), CreateState("state/1", "second")],
            });

            // Act
            var canSendDelta = HardwareMonitorDeltaBuilder.TryBuildDelta(previous, current, out var delta);

            // Assert
            Assert.IsTrue(canSendDelta);
            Assert.IsNotNull(delta);

            var update = delta.ChangedStates.Single();

            Assert.AreEqual("hardware", update.HardwareID);
            CollectionAssert.AreEqual(new[] { "state/0", "state/1" }, update.State.Select(state => state.StateID).ToArray());
        }

        /// <summary>
        /// Verifies full-snapshot fallbacks and invalid delta arguments.
        /// </summary>
        [TestMethod]
        public void RejectsTopologyAndMetadataChanges()
        {
            // Arrange
            var originalHardware = new HardwareModel
            {
                HardwareID  = "hardware/0",
                Name        = "Original",
                Information = new[] { CreateInformation("information/0", "Info", "value") },
            };
            var previous = CreateSnapshot(1, originalHardware);

            // Act and assert
            Assert.ThrowsExactly<ArgumentNullException>(() => HardwareMonitorDeltaBuilder.TryBuildDelta(null, previous, out _));
            Assert.ThrowsExactly<ArgumentNullException>(() => HardwareMonitorDeltaBuilder.TryBuildDelta(previous, null, out _));
            Assert.ThrowsExactly<ArgumentNullException>(() => HardwareMonitorDeltaApplier.ApplyDelta(null, new HardwareMonitorDelta()));
            Assert.ThrowsExactly<ArgumentNullException>(() => HardwareMonitorDeltaApplier.ApplyDelta(previous, null));

            Assert.IsFalse(HardwareMonitorDeltaBuilder.TryBuildDelta(previous, CreateSnapshot(2), out _));
            Assert.IsFalse(HardwareMonitorDeltaBuilder.TryBuildDelta(
                previous,
                CreateSnapshot(2, new HardwareModel { HardwareID = "hardware/other", Name = "Original" }),
                out _));
            Assert.IsFalse(HardwareMonitorDeltaBuilder.TryBuildDelta(
                previous,
                CreateSnapshot(2, new HardwareModel { HardwareID = "hardware/0", Name = "Changed" }),
                out _));
            Assert.IsFalse(HardwareMonitorDeltaBuilder.TryBuildDelta(
                previous,
                CreateSnapshot(
                    2,
                    new HardwareModel
                    {
                        HardwareID = "hardware/0",
                        Name       = "Original",
                        Information = new[]
                        {
                            CreateInformation("duplicate", "First", "value"),
                            CreateInformation("duplicate", "Second", "value"),
                        },
                    }),
                out _));

            var noOp = HardwareMonitorDeltaApplier.ApplyDelta(
                previous,
                new HardwareMonitorDelta
                {
                    BaseSnapshotRevision = 1,
                    SnapshotRevision     = 2,
                });

            Assert.AreSame(previous.Hardware, noOp.Hardware);
        }

        #endregion

        #region Private

        /// <summary>
        /// Creates a provider detection result with individually configurable values.
        /// </summary>
        /// <param name="name">The provider name.</param>
        /// <param name="wasSkipped">Whether initialization was skipped.</param>
        /// <param name="isDisabled">Whether the hardware category was disabled.</param>
        /// <param name="initializationSucceeded">The initialization result.</param>
        /// <param name="discoverySucceeded">The discovery result.</param>
        /// <param name="hardwareCount">The discovered hardware count.</param>
        /// <param name="error">The latest error text.</param>
        /// <param name="lastAttemptUtc">The latest attempt time.</param>
        /// <returns>A provider detection result.</returns>
        private static ProviderDiscoveryStatusModel CreateProviderResult(
            string name = "Example",
            bool wasSkipped = false,
            bool isDisabled = false,
            bool? initializationSucceeded = true,
            bool? discoverySucceeded = true,
            int hardwareCount = 1,
            string error = "None",
            DateTime? lastAttemptUtc = null)
        {
            return new ProviderDiscoveryStatusModel
            {
                Name                    = name,
                WasSkipped              = wasSkipped,
                IsDisabled              = isDisabled,
                InitializationSucceeded = initializationSucceeded,
                DiscoverySucceeded      = discoverySucceeded,
                HardwareCount           = hardwareCount,
                Error                   = error,
                LastAttemptUtc          = lastAttemptUtc,
            };
        }

        /// <summary>
        /// Verifies that create sensor.
        /// </summary>
        /// <param name="index">The zero-based index of the target entry.</param>
        /// <param name="value">The value to use for create sensor.</param>
        /// <returns>A new sensor instance.</returns>
        private static SensorModel CreateSensor(int index, double value)
        {
            return CreateSensor("Sensor/" + index, value);
        }

        /// <summary>
        /// Verifies that create sensor.
        /// </summary>
        /// <param name="sensorID">The sensor identifier.</param>
        /// <param name="value">The value to use for create sensor.</param>
        /// <returns>A new sensor instance.</returns>
        private static SensorModel CreateSensor(string sensorID, double value)
        {
            return new SensorModel
            {
                SensorID   = sensorID,
                Name       = sensorID,
                SensorKind = SensorKind.Other,
                Value      = value,
            };
        }

        private static ControlModel CreateControl(string controlID, int dutyPercent)
        {
            return new ControlModel
            {
                ControlID           = controlID,
                Name                = controlID,
                ControlKind         = ControlKind.Fan,
                CanWrite            = true,
                IsWriteRestricted   = true,
                WriteSafetyNote     = "Experimental",
                IsFanControl        = true,
                SensorID            = "sensor/a",
                CurrentDutyPercent  = dutyPercent,
                CurrentMode         = FanControlMode.ManualDuty,
                CanSetManualDuty    = true,
                CanSetAutomaticMode = true,
                CanSetCurvePoints   = true,
                CanSetConfiguration = true,
                SupportedModes      = new[] { FanControlMode.Automatic, FanControlMode.ManualDuty },
            };
        }

        private static InformationModel CreateInformation(string informationID, string name, string value)
        {
            return new InformationModel
            {
                InformationID   = informationID,
                Name            = name,
                Category        = "Category",
                InformationKind = HardwareInformationKind.Other,
                Value           = value,
                RawValue        = value,
                Children = new[]
                {
                    new InformationModel
                    {
                        InformationID = informationID + "/child",
                        Name          = "Child",
                        Value         = value,
                    },
                },
            };
        }

        private static HardwareStateModel CreateState(string stateID, string value)
        {
            return new HardwareStateModel
            {
                StateID   = stateID,
                Name      = stateID,
                StateKind = HardwareStateKind.Other,
                Value     = value,
                RawValue  = value,
                Children = new[]
                {
                    new HardwareStateModel
                    {
                        StateID = stateID + "/child",
                        Name    = "Child",
                        Value   = value,
                    },
                },
            };
        }

        /// <summary>
        /// Verifies that create snapshot.
        /// </summary>
        /// <param name="revision">The revision used by the operation.</param>
        /// <param name="hardware">The hardware used by the operation.</param>
        /// <returns>A new snapshot instance.</returns>
        private static HardwareMonitorSnapshot CreateSnapshot(long revision, params HardwareModel[] hardware)
        {
            return new HardwareMonitorSnapshot
            {
                SnapshotRevision = revision,
                Hardware         = hardware,
            };
        }

        /// <summary>
        /// Verifies that create snapshot.
        /// </summary>
        /// <param name="revision">The revision used by the operation.</param>
        /// <param name="sensors">The sensors used by the operation.</param>
        /// <param name="sensorUpdateDurationMilliseconds">
        /// The sensor update duration milliseconds used by the operation.
        /// </param>
        /// <returns>A new snapshot instance.</returns>
        private static HardwareMonitorSnapshot CreateSnapshot(
            long revision,
            IReadOnlyList<SensorModel> sensors,
            long? sensorUpdateDurationMilliseconds = null)
        {
            return new HardwareMonitorSnapshot
            {
                SnapshotRevision                 = revision,
                SensorUpdateDurationMilliseconds = sensorUpdateDurationMilliseconds,
                Hardware                         = new[]
                {
                    new HardwareModel
                    {
                        HardwareID = "Hardware/0",
                        Name       = "Hardware",
                        Sensors    = sensors,
                    },
                },
            };
        }

        #endregion
    }
}

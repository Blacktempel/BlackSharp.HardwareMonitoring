// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Configuration;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;
using BlackSharp.HardwareMonitoring.Service.Runtime;

namespace BlackSharp.HardwareMonitoring.Service.Tests.Runtime
{
    /// <summary>
    /// Verifies service-owned warning state across sensor updates.
    /// </summary>
    [TestClass]
    public sealed class SensorWarningEvaluatorTests
    {
        #region Public

        /// <summary>
        /// Verifies that missing and stale readings retain an active warning until a fresh reading clears it.
        /// </summary>
        [TestMethod]
        public void MissingAndStaleReadingsRetainActiveWarning()
        {
            // Arrange
            var evaluator = new SensorWarningEvaluator();

            evaluator.SetRules(new[]
            {
                new SensorWarningRule
                {
                    ID         = "rule",
                    HardwareID = "hardware",
                    SensorID   = "sensor",
                    Comparison = SensorWarningComparison.Above,
                    Threshold  = 80,
                },
            });

            // Act
            evaluator.Evaluate(CreateSnapshot(81));

            var breached = evaluator.GetActiveRuleIDs().ToArray();
            evaluator.Evaluate(CreateSnapshot(null));

            var missing = evaluator.GetActiveRuleIDs().ToArray();
            evaluator.Evaluate(CreateSnapshot(50, true));

            var stale = evaluator.GetActiveRuleIDs().ToArray();
            evaluator.Evaluate(CreateSnapshot(79));

            // Assert
            CollectionAssert.AreEqual(new[] { "rule" }, breached);
            CollectionAssert.AreEqual(new[] { "rule" }, missing );
            CollectionAssert.AreEqual(new[] { "rule" }, stale   );

            Assert.IsEmpty(evaluator.GetActiveRuleIDs());
        }

        /// <summary>
        /// Verifies case-insensitive lookup of nested readings and retains warning state for non-finite observations.
        /// </summary>
        [TestMethod]
        public void NestedSensorWarningSurvivesNonFiniteReadings()
        {
            // Arrange
            var evaluator = new SensorWarningEvaluator();
            var child     = CreateSnapshot(81).Hardware.Single();
            var snapshot  = new HardwareMonitorSnapshot
            {
                Hardware = [null, new HardwareModel { HardwareID = "parent", SubHardware = [child] }],
            };

            evaluator.SetRules(new[]
            {
                new SensorWarningRule
                {
                    ID         = "nested",
                    HardwareID = "HARDWARE",
                    SensorID   = "SENSOR",
                    Threshold  = 80,
                },
                new SensorWarningRule
                {
                    ID         = "disabled",
                    HardwareID = "hardware",
                    SensorID   = "sensor",
                    Threshold  = 20,
                    IsEnabled  = false,
                },
            });

            // Act
            evaluator.Evaluate(snapshot);
            var active = evaluator.GetActiveRuleIDs().ToArray();

            evaluator.Evaluate(null);
            evaluator.Evaluate(CreateSnapshot(double.NaN));
            evaluator.Evaluate(CreateSnapshot(double.PositiveInfinity));

            // Assert
            CollectionAssert.AreEqual(new[] { "nested" }, active);
            CollectionAssert.AreEqual(active, evaluator.GetActiveRuleIDs().ToArray());
        }

        /// <summary>
        /// Verifies that removing a sensor from the hardware tree clears its active warning.
        /// </summary>
        [TestMethod]
        public void RemovedSensorClearsActiveWarning()
        {
            // Arrange
            var evaluator = new SensorWarningEvaluator();

            evaluator.SetRules(new[]
            {
                new SensorWarningRule
                {
                    ID         = "rule",
                    HardwareID = "hardware",
                    SensorID   = "sensor",
                    Threshold  = 80,
                },
            });

            // Act
            evaluator.Evaluate(CreateSnapshot(81));
            evaluator.Evaluate(new HardwareMonitorSnapshot());

            // Assert
            Assert.IsEmpty(evaluator.GetActiveRuleIDs());
        }

        /// <summary>
        /// Verifies that below-threshold and disabled rules follow service configuration.
        /// </summary>
        [TestMethod]
        public void BelowAndDisabledRulesFollowConfiguration()
        {
            // Arrange
            var evaluator = new SensorWarningEvaluator();

            var rule = new SensorWarningRule
            {
                ID         = "rule",
                HardwareID = "hardware",
                SensorID   = "sensor",
                Comparison = SensorWarningComparison.Below,
                Threshold  = 20,
            };

            evaluator.SetRules(new[] { rule });

            // Act
            evaluator.Evaluate(CreateSnapshot(19));

            var active = evaluator.GetActiveRuleIDs().ToArray();

            rule.IsEnabled = false;
            evaluator.SetRules(new[] { rule });

            // Assert
            CollectionAssert.AreEqual(new[] { "rule" }, active);

            Assert.IsEmpty(evaluator.GetActiveRuleIDs());
        }

        /// <summary>
        /// Verifies that changing a threshold waits for the next polled reading.
        /// </summary>
        [TestMethod]
        public void EditedRuleWaitsForNextReading()
        {
            // Arrange
            var evaluator = new SensorWarningEvaluator();

            var rule = new SensorWarningRule
            {
                ID         = "rule",
                HardwareID = "hardware",
                SensorID   = "sensor",
                Threshold  = 80,
            };

            evaluator.SetRules(new[] { rule });
            evaluator.Evaluate(CreateSnapshot(81));

            // Act
            rule.Threshold = 90;
            evaluator.SetRules(new[] { rule });

            var beforePoll = evaluator.GetActiveRuleIDs().ToArray();
            evaluator.Evaluate(CreateSnapshot(91));

            // Assert
            Assert.IsEmpty(beforePoll);

            CollectionAssert.AreEqual(new[] { "rule" }, evaluator.GetActiveRuleIDs().ToArray());
        }

        #endregion

        #region Private

        /// <summary>
        /// Creates one identified sensor reading.
        /// </summary>
        /// <param name="value">The current reading.</param>
        /// <param name="isStale">Whether the reading is stale.</param>
        /// <returns>A hardware snapshot containing the reading.</returns>
        private static HardwareMonitorSnapshot CreateSnapshot(double? value, bool isStale = false)
        {
            return new HardwareMonitorSnapshot
            {
                Hardware = new[]
                {
                    new HardwareModel
                    {
                        HardwareID = "hardware",
                        Sensors    = new[]
                        {
                            new SensorModel
                            {
                                SensorID = "sensor",
                                Value    = value,
                                IsStale  = isStale,
                            },
                        },
                    },
                },
            };
        }

        #endregion
    }
}

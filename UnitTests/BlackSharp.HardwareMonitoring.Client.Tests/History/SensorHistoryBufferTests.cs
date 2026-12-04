// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Client.History;

namespace BlackSharp.HardwareMonitoring.Client.Tests.History
{
    /// <summary>
    /// Verifies how a sensor history buffer retains readings on a shared observation timeline.
    /// </summary>
    [TestClass]
    public sealed class SensorHistoryBufferTests
    {
        #region Fields

        /// <summary>
        /// The UTC timestamp assigned to the first observation in each test.
        /// </summary>
        private static readonly DateTime s_originUtc = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        #endregion

        #region Public

        /// <summary>
        /// Verifies that skipped observations contribute no points. An explicit gap remains in the sample array.
        /// Readings that share an observation keep their append order.
        /// </summary>
        [TestMethod]
        public void CopyPreservesDiscontinuitiesAndRepeatedObservations()
        {
            // Arrange
            var timeline = CreateTimeline(9);
            var buffer   = new SensorHistoryBuffer();

            buffer.Add(1, 11);
            buffer.Add(2, 12);
            buffer.Add(5, double.NaN);
            buffer.Add(5, 55);
            buffer.Add(6, 66);
            buffer.Add(8, 88);

            // Act
            var samples = CopySamples(buffer, timeline);

            // Assert
            Assert.AreEqual(6, buffer.Count);
            CollectionAssert.AreEqual(
                new[] { 1, 2, 5, 5, 6, 8 }.Select(index => s_originUtc.AddSeconds(index)).ToArray(),
                samples.Select(sample => sample.TimestampUtc).ToArray());
            CollectionAssert.AreEqual(
                new[] { 11D, 12D, 55D, 66D, 88D },
                samples.Where(sample => !double.IsNaN(sample.Value)).Select(sample => sample.Value).ToArray());
            Assert.IsTrue(double.IsNaN(samples[2].Value));
            Assert.AreEqual(DateTimeKind.Utc, samples[2].TimestampUtc.Kind);
        }

        /// <summary>
        /// Verifies that trimming preserves the reading exactly at the cutoff. Applying the same cutoff again retains the same readings.
        /// </summary>
        [TestMethod]
        public void TrimmingEarlierRangesAndGapsKeepsTheCorrectValues()
        {
            // Arrange
            var timeline = CreateTimeline(11);
            var buffer   = new SensorHistoryBuffer();

            buffer.Add(0, 0);
            buffer.Add(1, 1);
            buffer.Add(2, 2);
            buffer.Add(5, 5);
            buffer.Add(6, 6);
            buffer.Add(9, 9);
            buffer.Add(10, 10);

            // Act
            buffer.TrimBefore(1);
            timeline.TrimBefore(1);
            var partial = CopySamples(buffer, timeline);

            buffer.TrimBefore(1);
            var sameCutoff = CopySamples(buffer, timeline);

            buffer.TrimBefore(4);
            timeline.TrimBefore(4);
            var afterGap = CopySamples(buffer, timeline);

            buffer.TrimBefore(10);
            timeline.TrimBefore(10);
            var current = CopySamples(buffer, timeline);

            // Assert
            AssertSamples(new[] { 1, 2, 5, 6, 9, 10 }, partial);
            AssertSamples(new[] { 1, 2, 5, 6, 9, 10 }, sameCutoff);
            AssertSamples(new[] { 5, 6, 9, 10 }, afterGap);
            AssertSamples(new[] { 10 }, current);
            Assert.AreEqual(1, buffer.Count);
        }

        /// <summary>
        /// Verifies that a cutoff beyond the final reading empties the buffer. A later reading starts a new observation range.
        /// </summary>
        [TestMethod]
        public void BufferAcceptsNewReadingsAfterTheLastRangeExpires()
        {
            // Arrange
            var timeline = CreateTimeline(6);
            var buffer   = new SensorHistoryBuffer();

            buffer.Add(1, 1);
            buffer.Add(4, 4);

            // Act
            buffer.TrimBefore(6);
            timeline.TrimBefore(6);
            var expired = CopySamples(buffer, timeline);

            timeline.Add(s_originUtc.AddSeconds(6));
            buffer.Add(6, 6);
            var restarted = CopySamples(buffer, timeline);

            // Assert
            Assert.IsEmpty(expired);
            AssertSamples(new[] { 6 }, restarted);
            Assert.AreEqual(1, buffer.Count);
        }

        /// <summary>
        /// Verifies timestamp alignment across segment boundaries when a sensor was absent for part of the timeline.
        /// </summary>
        [TestMethod]
        public void CopyMatchesRetainedValuesAcrossDifferentSegmentBoundaries()
        {
            // Arrange
            var timeline = CreateTimeline(900);
            var buffer   = new SensorHistoryBuffer();

            // Populate two sensor ranges that begin at different offsets from the timeline segments.
            for (int index = 170; index <= 820; ++index)
            {
                if (index < 480 || index >= 530)
                {
                    buffer.Add(index, index);
                }
            }

            // Act
            buffer.TrimBefore(370);
            timeline.TrimBefore(370);
            var samples = CopySamples(buffer, timeline);

            // Assert
            Assert.AreEqual(401, buffer.Count);
            AssertSamples(Enumerable.Range(370, 110).Concat(Enumerable.Range(530, 291)).ToArray(), samples);
        }

        #endregion

        #region Private

        /// <summary>
        /// Creates a shared timeline with one UTC timestamp per second.
        /// </summary>
        /// <param name="count">The number of observation timestamps to append.</param>
        /// <returns>The timeline starting at the test origin.</returns>
        private static SensorHistorySegments<DateTime> CreateTimeline(int count)
        {
            var timeline = new SensorHistorySegments<DateTime>();

            // Assign a distinct timestamp to each observation index.
            for (int index = 0; index < count; ++index)
            {
                timeline.Add(s_originUtc.AddSeconds(index));
            }

            return timeline;
        }

        /// <summary>
        /// Copies the buffer into public sensor samples.
        /// </summary>
        /// <param name="buffer">The sensor readings to copy.</param>
        /// <param name="timeline">The shared observation timestamps.</param>
        /// <returns>The timestamped readings from the buffer.</returns>
        private static SensorHistorySample[] CopySamples(SensorHistoryBuffer buffer, SensorHistorySegments<DateTime> timeline)
        {
            return buffer.Copy(timeline, static (timestampUtc, value) => new SensorHistorySample(timestampUtc, value));
        }

        /// <summary>
        /// Asserts that each sample retains the timestamp and index value of its expected observation.
        /// </summary>
        /// <param name="indices">The expected indices in sample order.</param>
        /// <param name="samples">The samples copied from the buffer.</param>
        private static void AssertSamples(int[] indices, SensorHistorySample[] samples)
        {
            CollectionAssert.AreEqual(
                indices.Select(index => s_originUtc.AddSeconds(index)).ToArray(),
                samples.Select(sample => sample.TimestampUtc).ToArray());
            CollectionAssert.AreEqual(
                indices.Select(index => (double)index).ToArray(),
                samples.Select(sample => sample.Value).ToArray());
        }

        #endregion
    }
}

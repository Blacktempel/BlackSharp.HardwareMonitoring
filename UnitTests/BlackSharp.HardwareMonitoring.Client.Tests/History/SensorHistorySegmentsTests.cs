// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Client.History;

namespace BlackSharp.HardwareMonitoring.Client.Tests.History
{
    /// <summary>
    /// Verifies sequence addressing as history segments grow or expire.
    /// </summary>
    [TestClass]
    public sealed class SensorHistorySegmentsTests
    {
        #region Public

        /// <summary>
        /// Verifies that adjacent entries remain addressable on either side of a segment boundary.
        /// </summary>
        [TestMethod]
        public void AppendAcrossBoundaryKeepsSequenceIndices()
        {
            // Arrange
            var segments      = new SensorHistorySegments<int>();
            var firstIndex    = segments.Add(-1);
            var firstSegment  = segments.GetSegment(firstIndex, out int firstOffset);

            // Fill the remaining slots of the first segment with ordinal readings.
            for (int index = 1; index < firstSegment.Length; ++index)
            {
                segments.Add(index);
            }

            // Act
            var nextIndex       = segments.Add(700);
            var previousSegment = segments.GetSegment(nextIndex - 1, out int previousOffset);
            var nextSegment     = segments.GetSegment(nextIndex, out int nextOffset);

            // Assert
            Assert.AreEqual(0L, firstIndex);
            Assert.AreEqual(0, firstOffset);
            Assert.AreEqual(-1, firstSegment[firstOffset]);

            Assert.AreEqual((long)firstSegment.Length, nextIndex);
            Assert.AreEqual(nextIndex + 1, segments.EndIndex);
            Assert.AreEqual(firstSegment.Length + 1, segments.Count);

            Assert.AreSame(firstSegment, previousSegment);
            Assert.AreEqual(firstSegment.Length - 1, previousOffset);
            Assert.AreEqual(firstSegment.Length - 1, previousSegment[previousOffset]);

            Assert.AreNotSame(previousSegment, nextSegment);
            Assert.AreEqual(0, nextOffset);
            Assert.AreEqual(700, nextSegment[nextOffset]);
        }

        /// <summary>
        /// Verifies that advancing the retained range preserves the first surviving reading at its original sequence index.
        /// </summary>
        /// <param name="expiredSegments">The number of complete segments preceding the surviving reading.</param>
        [TestMethod]
        [DataRow(0)]
        [DataRow(2)]
        public void PartialTrimPreservesFirstRetainedReading(int expiredSegments)
        {
            // Arrange
            var segments = new SensorHistorySegments<int>();
            segments.Add(0);

            int segmentSize = segments.GetSegment(0, out _).Length;
            int firstToKeep = expiredSegments * segmentSize + 2;
            int totalCount  = firstToKeep + 5;

            // Assign each reading its sequence index so that a shifted segment lookup is detectable.
            for (int index = 1; index < totalCount; ++index)
            {
                segments.Add(index);
            }

            var originalSegment = segments.GetSegment(firstToKeep, out int originalOffset);

            // Act
            segments.TrimBefore(firstToKeep);
            var retainedSegment = segments.GetSegment(segments.FirstIndex, out int retainedOffset);

            // Assert
            Assert.AreEqual((long)firstToKeep, segments.FirstIndex);
            Assert.AreEqual((long)totalCount, segments.EndIndex);
            Assert.AreEqual(5, segments.Count);

            Assert.AreSame(originalSegment, retainedSegment);
            Assert.AreEqual(originalOffset, retainedOffset);
            Assert.AreEqual(firstToKeep, retainedSegment[retainedOffset]);
        }

        /// <summary>
        /// Verifies that trimming at the current start leaves the retained range and its reading intact.
        /// </summary>
        [TestMethod]
        public void TrimmingAtTheCurrentStartPreservesEntries()
        {
            // Arrange
            var segments = new SensorHistorySegments<int>();
            segments.Add(20);
            segments.Add(42);
            segments.TrimBefore(1);

            // Act
            segments.TrimBefore(segments.FirstIndex);
            var segment = segments.GetSegment(segments.FirstIndex, out int offset);

            // Assert
            Assert.AreEqual(1L, segments.FirstIndex);
            Assert.AreEqual(2L, segments.EndIndex);
            Assert.AreEqual(1, segments.Count);
            Assert.AreEqual(42, segment[offset]);
        }

        /// <summary>
        /// Verifies that a history cleared mid-segment can append at the next sequence index using a new segment.
        /// </summary>
        [TestMethod]
        public void FullTrimAllowsAppendingAtThePreviousEnd()
        {
            // Arrange
            var segments = new SensorHistorySegments<int>();
            segments.Add(13);
            segments.Add(21);

            var previousEnd     = segments.EndIndex;
            var previousSegment = segments.GetSegment(previousEnd - 1, out _);

            // Act
            segments.TrimBefore(previousEnd);
            var countAfterTrim = segments.Count;
            var nextIndex      = segments.Add(34);
            var nextSegment    = segments.GetSegment(nextIndex, out int nextOffset);

            // Assert
            Assert.AreEqual(0, countAfterTrim);
            Assert.AreEqual(previousEnd, segments.FirstIndex);
            Assert.AreEqual(previousEnd, nextIndex);
            Assert.AreEqual(nextIndex + 1, segments.EndIndex);
            Assert.AreEqual(1, segments.Count);

            Assert.AreNotSame(previousSegment, nextSegment);
            Assert.AreEqual(34, nextSegment[nextOffset]);
        }

        #endregion
    }
}

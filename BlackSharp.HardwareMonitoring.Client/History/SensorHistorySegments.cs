// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Client.History
{
    /// <summary>
    /// Stores a contiguous range of history entries in segments addressed by their sequence indices.
    /// </summary>
    /// <typeparam name="T">The timestamp or reading stored in each entry.</typeparam>
    internal sealed class SensorHistorySegments<T>
        where T : struct
    {
        #region Fields

        /// <summary>
        /// Sets the number of entries in each segment.
        /// </summary>
        private const int SegmentSize = 256;

        /// <summary>
        /// Holds the retained segments by segment number.
        /// </summary>
        private readonly Dictionary<long, T[]> _segments = new();

        /// <summary>
        /// Holds the segment currently receiving entries.
        /// </summary>
        private T[] _tail;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the sequence index of the first retained entry.
        /// </summary>
        internal long FirstIndex { get; private set; }

        /// <summary>
        /// Gets the sequence index reserved for the next entry.
        /// </summary>
        internal long EndIndex { get; private set; }

        /// <summary>
        /// Gets the number of retained entries.
        /// </summary>
        internal int Count => checked((int)(EndIndex - FirstIndex));

        #endregion

        #region Internal

        /// <summary>
        /// Appends an entry at the end of the retained range.
        /// </summary>
        /// <param name="value">The timestamp or reading to append.</param>
        /// <returns>The sequence index of the new entry.</returns>
        internal long Add(T value)
        {
            var index = EndIndex;
            var offset = (int)(index % SegmentSize);

            if (_tail == null || offset == 0)
            {
                _tail = new T[SegmentSize];
                _segments.Add(index / SegmentSize, _tail);
            }

            _tail[offset] = value;

            ++EndIndex;

            return index;
        }

        /// <summary>
        /// Returns the segment and offset for a retained sequence index.
        /// </summary>
        /// <param name="index">The sequence index of a retained entry.</param>
        /// <param name="offset">Receives the offset in the segment.</param>
        /// <returns>The segment containing the entry.</returns>
        internal T[] GetSegment(long index, out int offset)
        {
            offset = (int)(index % SegmentSize);

            return _segments[index / SegmentSize];
        }

        /// <summary>
        /// Drops entries before the given index and releases segments with no retained entries.
        /// </summary>
        /// <param name="firstIndex">The first index to retain, between the current first and end indices.</param>
        internal void TrimBefore(long firstIndex)
        {
            if (firstIndex == FirstIndex)
            {
                return;
            }

            if (firstIndex == EndIndex)
            {
                _segments.Clear();
                _tail = null;
            }
            else
            {
                var firstRetainedSegment = firstIndex / SegmentSize;

                // Release each segment that lies entirely before the new first entry.
                for (var segment = FirstIndex / SegmentSize; segment < firstRetainedSegment; ++segment)
                {
                    _segments.Remove(segment);
                }
            }

            FirstIndex = firstIndex;
        }

        #endregion
    }
}

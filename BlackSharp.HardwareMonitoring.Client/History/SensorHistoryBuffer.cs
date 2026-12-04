// SPDX-License-Identifier: MPL-2.0

namespace BlackSharp.HardwareMonitoring.Client.History
{
    /// <summary>
    /// Stores sensor values and maps consecutive samples to ranges on the shared observation timeline.
    /// </summary>
    internal sealed class SensorHistoryBuffer
    {
        #region Fields

        /// <summary>
        /// Holds the readings in append order, including explicit missing values.
        /// </summary>
        private readonly SensorHistorySegments<double> _values = new();

        /// <summary>
        /// Holds observation ranges that precede the current range, when there are discontinuities.
        /// </summary>
        private Queue<TimeRange> _previousRanges;

        /// <summary>
        /// Holds the first timeline index of the current range.
        /// </summary>
        private long _rangeStart;

        /// <summary>
        /// Holds the exclusive end of the current range on the timeline.
        /// </summary>
        private long _rangeEnd;

        /// <summary>
        /// Holds the timeline cutoff already applied to the previous ranges.
        /// </summary>
        private long _firstRetainedTimeIndex;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the number of retained values.
        /// </summary>
        internal int Count => _values.Count;

        #endregion

        #region Internal

        /// <summary>
        /// Appends a reading at the supplied observation index.
        /// </summary>
        /// <param name="timeIndex">The index of the observation in the shared timeline.</param>
        /// <param name="value">The reading, or <see cref="double.NaN"/> for an explicit missing value.</param>
        internal void Add(long timeIndex, double value)
        {
            if (_values.Count == 0)
            {
                _rangeStart = timeIndex;
            }
            else if (timeIndex != _rangeEnd)
            {
                // An absent sensor or a repeated ID starts another range.
                (_previousRanges ??= new Queue<TimeRange>()).Enqueue(new TimeRange(_rangeStart, _rangeEnd));

                _rangeStart = timeIndex;
            }

            _rangeEnd = timeIndex + 1;
            _values.Add(value);
        }

        /// <summary>
        /// Removes values whose observation indices precede the retained timeline.
        /// </summary>
        /// <param name="firstTimeIndex">The first retained index in the shared timeline.</param>
        internal void TrimBefore(long firstTimeIndex)
        {
            long removed = 0L;

            if (_previousRanges != null)
            {
                // Count expired observations and discard earlier ranges that have no retained values.
                while (_previousRanges.Count != 0)
                {
                    var range = _previousRanges.Peek();
                    var start = Math.Max(range.Start, _firstRetainedTimeIndex);

                    if (start >= firstTimeIndex)
                    {
                        break;
                    }

                    var end = Math.Min(firstTimeIndex, range.End);
                    removed += end - start;

                    if (end < range.End)
                    {
                        break;
                    }

                    _previousRanges.Dequeue();
                }

                if (_previousRanges.Count == 0)
                {
                    _previousRanges = null;
                }
            }

            var startOfRetainedRange = Math.Min(Math.Max(firstTimeIndex, _rangeStart), _rangeEnd);
            removed += startOfRetainedRange - _rangeStart;

            _rangeStart             = startOfRetainedRange;
            _firstRetainedTimeIndex = firstTimeIndex;

            _values.TrimBefore(_values.FirstIndex + removed);
        }

        /// <summary>
        /// Copies the retained readings with their original observation timestamps.
        /// </summary>
        /// <typeparam name="T">The destination point type.</typeparam>
        /// <param name="timeline">The shared observation timeline.</param>
        /// <param name="createPoint">Creates a destination point from a timestamp and reading.</param>
        /// <returns>An independent array of points in observation order.</returns>
        internal T[] Copy<T>(SensorHistorySegments<DateTime> timeline, Func<DateTime, double, T> createPoint)
        {
            var result = new T[_values.Count];
            var valueIndex = _values.FirstIndex;

            int targetIndex = 0;

            if (_previousRanges != null)
            {
                // Copy the retained parts of the ranges that precede the current range.
                foreach (var range in _previousRanges)
                {
                    CopyRange(Math.Max(range.Start, _firstRetainedTimeIndex), range.End);
                }
            }

            CopyRange(_rangeStart, _rangeEnd);

            return result;

            void CopyRange(long timeIndex, long end)
            {
                // Resolve each pair of segments once and copy the points they cover.
                while (timeIndex < end)
                {
                    var times  = timeline.GetSegment(timeIndex, out var timeOffset);
                    var values = _values.GetSegment(valueIndex, out var valueOffset);

                    var length = (int)Math.Min(end - timeIndex, Math.Min(times.Length - timeOffset, values.Length - valueOffset));

                    // Match the corresponding timestamp and value within the current segments.
                    for (int index = 0; index < length; ++index)
                    {
                        result[targetIndex++] = createPoint(times[timeOffset + index], values[valueOffset + index]);
                    }

                    timeIndex  += length;
                    valueIndex += length;
                }
            }
        }

        #endregion

        #region Nested Types

        /// <summary>
        /// Identifies consecutive observations on the shared timeline.
        /// </summary>
        private readonly struct TimeRange
        {
            #region Constructor

            /// <summary>
            /// Stores the first and exclusive end indices of an observation range.
            /// </summary>
            /// <param name="start">The first observation index.</param>
            /// <param name="end">The exclusive end of the range.</param>
            internal TimeRange(long start, long end)
            {
                Start = start;
                End   = end;
            }

            #endregion

            #region Properties

            /// <summary>
            /// Gets the first observation index.
            /// </summary>
            internal long Start { get; }

            /// <summary>
            /// Gets the exclusive end of the range.
            /// </summary>
            internal long End { get; }

            #endregion
        }

        #endregion
    }
}

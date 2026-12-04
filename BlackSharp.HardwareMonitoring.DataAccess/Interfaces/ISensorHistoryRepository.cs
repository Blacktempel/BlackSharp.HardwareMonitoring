// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Export;
using BlackSharp.HardwareMonitoring.DataAccess.Models;

namespace BlackSharp.HardwareMonitoring.DataAccess.Interfaces
{
    /// <summary>
    /// Defines storage and retrieval operations for persistent sensor observations.
    /// </summary>
    public interface ISensorHistoryRepository : IDisposable
    {
        /// <summary>
        /// Initializes the storage schema.
        /// </summary>
        /// <param name="cancellationToken">Cancels initialization.</param>
        /// <returns>A task that completes when storage is ready.</returns>
        Task InitializeAsync(CancellationToken cancellationToken);

        /// <summary>
        /// Stores a batch of observations atomically.
        /// </summary>
        /// <param name="samples">The observations to store.</param>
        /// <param name="cancellationToken">Cancels the write.</param>
        /// <returns>A task that completes when the batch has been stored.</returns>
        Task AppendAsync(IReadOnlyList<RecordedSensorSample> samples, CancellationToken cancellationToken);

        /// <summary>
        /// Stores hardware metadata and the source-system description.
        /// </summary>
        /// <param name="metadata">The current hardware and source description.</param>
        /// <param name="cancellationToken">Cancels the write.</param>
        /// <returns>A task that completes when the metadata is stored.</returns>
        Task SaveMetadataAsync(SensorHistoryDatabaseMetadata metadata, CancellationToken cancellationToken);

        /// <summary>
        /// Reads a sensor series from the requested time interval.
        /// </summary>
        /// <param name="hardwareID">The owning hardware identifier.</param>
        /// <param name="sensorID">The sensor identifier.</param>
        /// <param name="startUtc">The inclusive interval beginning.</param>
        /// <param name="endUtc">The inclusive interval end.</param>
        /// <param name="maximumSamples">The maximum number of returned observations.</param>
        /// <param name="cancellationToken">Cancels the query.</param>
        /// <returns>Time-ordered observations for the sensor.</returns>
        Task<IReadOnlyList<RecordedSensorSample>> ReadAsync(
            string hardwareID,
            string sensorID,
            DateTime startUtc,
            DateTime endUtc,
            int maximumSamples,
            CancellationToken cancellationToken);

        /// <summary>
        /// Removes observations older than the retention boundary.
        /// </summary>
        /// <param name="cutoffUtc">The oldest retained observation time.</param>
        /// <param name="cancellationToken">Cancels cleanup.</param>
        /// <returns>A task that completes when expired observations have been removed.</returns>
        Task DeleteBeforeAsync(DateTime cutoffUtc, CancellationToken cancellationToken);
    }
}

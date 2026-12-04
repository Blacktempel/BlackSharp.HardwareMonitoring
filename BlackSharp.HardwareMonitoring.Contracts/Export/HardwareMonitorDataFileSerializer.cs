// SPDX-License-Identifier: MPL-2.0

using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using BlackSharp.HardwareMonitoring.Contracts.Telemetry;
using System.Text.Json;

namespace BlackSharp.HardwareMonitoring.Contracts.Export
{
    /// <summary>
    /// Serializes and validates the current hardware data file format.
    /// </summary>
    public static class HardwareMonitorDataFileSerializer
    {
        #region Constants

        /// <summary>
        /// Defines the largest hardware data file accepted by the importer.
        /// </summary>
        public const int MaximumFileSizeBytes = 256 * 1024 * 1024;

        /// <summary>
        /// Defines the largest number of hardware, information and state nodes accepted by the importer.
        /// </summary>
        public const int MaximumNodeCount = 100000;

        /// <summary>
        /// Defines the deepest supported hardware, information or state hierarchy.
        /// </summary>
        public const int MaximumTreeDepth = 32;

        /// <summary>
        /// Defines the length of a hexadecimal SHA3-512 report hash.
        /// </summary>
        public const int ReportHashHexLength = 128;

        #endregion

        #region Public

        /// <summary>
        /// Serializes a hardware data file to UTF-8 JSON.
        /// </summary>
        /// <param name="dataFile">The hardware data file to serialize.</param>
        /// <returns>The serialized UTF-8 JSON document.</returns>
        public static byte[] SerializeToUtf8Bytes(HardwareMonitorDataFile dataFile)
        {
            Validate(dataFile);

            var result = JsonSerializer.SerializeToUtf8Bytes(
                dataFile,
                HardwareMonitorDataFileJsonContext.Default.HardwareMonitorDataFile);

            if (result.Length > MaximumFileSizeBytes)
            {
                throw new InvalidDataException($"The hardware data file exceeds the {MaximumFileSizeBytes} byte limit.");
            }

            return result;
        }

        /// <summary>
        /// Streams a validated document as JSON to the destination.
        /// </summary>
        /// <param name="output">The writable, seekable destination stream.</param>
        /// <param name="dataFile">The hardware data to write.</param>
        /// <param name="cancellationToken">A token that cancels serialization.</param>
        /// <returns>A task that completes when the JSON has been written.</returns>
        public static async Task SerializeAsync(
            Stream output,
            HardwareMonitorDataFile dataFile,
            CancellationToken cancellationToken)
        {
            if (output == null)
            {
                throw new ArgumentNullException(nameof(output));
            }

            if (!output.CanWrite || !output.CanSeek)
            {
                throw new ArgumentException("The output stream must be writable and seekable.", nameof(output));
            }

            Validate(dataFile);

            await JsonSerializer.SerializeAsync(
                output,
                dataFile,
                HardwareMonitorDataFileJsonContext.Default.HardwareMonitorDataFile,
                cancellationToken).ConfigureAwait(false);

            if (output.Length > MaximumFileSizeBytes)
            {
                throw new InvalidDataException($"The hardware data file exceeds the {MaximumFileSizeBytes} byte limit.");
            }
        }

        /// <summary>
        /// Deserializes and validates a UTF-8 hardware data file.
        /// </summary>
        /// <param name="utf8Json">The UTF-8 JSON document to deserialize.</param>
        /// <returns>The validated hardware data file.</returns>
        public static HardwareMonitorDataFile Deserialize(ReadOnlySpan<byte> utf8Json)
        {
            if (utf8Json.Length == 0)
            {
                throw new InvalidDataException("The hardware data file is empty.");
            }

            if (utf8Json.Length > MaximumFileSizeBytes)
            {
                throw new InvalidDataException($"The hardware data file exceeds the {MaximumFileSizeBytes} byte limit.");
            }

            HardwareMonitorDataFile dataFile;

            try
            {
                dataFile = JsonSerializer.Deserialize(
                    utf8Json,
                    HardwareMonitorDataFileJsonContext.Default.HardwareMonitorDataFile);
            }
            catch (JsonException ex)
            {
                throw new InvalidDataException("The hardware data file contains invalid JSON.", ex);
            }

            Validate(dataFile);

            return dataFile;
        }

        /// <summary>
        /// Reads and validates a hardware data file directly from its stream.
        /// </summary>
        /// <param name="input">The readable, seekable JSON stream.</param>
        /// <returns>The validated hardware data file.</returns>
        public static HardwareMonitorDataFile Deserialize(Stream input)
        {
            if (input == null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            if (!input.CanRead || !input.CanSeek)
            {
                throw new ArgumentException("The input stream must be readable and seekable.", nameof(input));
            }

            if (input.Length - input.Position == 0 || input.Length - input.Position > MaximumFileSizeBytes)
            {
                throw new InvalidDataException("The hardware data file is empty or exceeds the supported size limit.");
            }

            HardwareMonitorDataFile dataFile;

            try
            {
                dataFile = JsonSerializer.Deserialize(
                    input,
                    HardwareMonitorDataFileJsonContext.Default.HardwareMonitorDataFile);
            }
            catch (JsonException ex)
            {
                throw new InvalidDataException("The hardware data file contains invalid JSON.", ex);
            }

            Validate(dataFile);

            return dataFile;
        }

        #endregion

        #region Internal

        /// <summary>
        /// Validates all recursive snapshot collections with explicit depth and item limits.
        /// </summary>
        /// <param name="hardware">The root hardware nodes to validate.</param>
        internal static void ValidateHardware(IReadOnlyList<HardwareModel> hardware)
        {
            int nodeCount = 0;

            var hardwareQueue    = new Queue<NodeDepth<HardwareModel>>();
            var informationQueue = new Queue<NodeDepth<InformationModel>>();
            var stateQueue       = new Queue<NodeDepth<HardwareStateModel>>();

            // Enqueue each root hardware node at depth one.
            foreach (var node in hardware)
            {
                hardwareQueue.Enqueue(new NodeDepth<HardwareModel>(node, 1));
            }

            // Validate queued hardware nodes and add their children to the pending queues.
            while (hardwareQueue.Count > 0)
            {
                var entry = hardwareQueue.Dequeue();
                var node  = entry.Node;
                int depth = entry.Depth;

                ValidateNode(node, depth, ref nodeCount);

                if (node.Sensors == null || node.Controls == null || node.Information == null || node.State == null || node.SubHardware == null)
                {
                    throw new InvalidDataException("The hardware data file contains an incomplete hardware node.");
                }

                nodeCount = checked(nodeCount + node.Sensors.Count + node.Controls.Count);
                ValidateNodeCount(nodeCount);

                ValidateLeafNodes(node.Sensors);
                ValidateLeafNodes(node.Controls);

                // Enqueue each child hardware node at the next depth.
                foreach (var child in node.SubHardware)
                {
                    hardwareQueue.Enqueue(new NodeDepth<HardwareModel>(child, depth + 1));
                }

                // Enqueue each root information node for validation.
                foreach (var information in node.Information)
                {
                    informationQueue.Enqueue(new NodeDepth<InformationModel>(information, 1));
                }

                // Enqueue each root state node for validation.
                foreach (var state in node.State)
                {
                    stateQueue.Enqueue(new NodeDepth<HardwareStateModel>(state, 1));
                }
            }

            ValidateInformation(informationQueue, ref nodeCount);

            ValidateState(stateQueue, ref nodeCount);
        }

        #endregion

        #region Private

        /// <summary>
        /// Validates the document identity, capture metadata, report hash, and hardware hierarchy.
        /// </summary>
        /// <param name="dataFile">The hardware data file to validate.</param>
        private static void Validate(HardwareMonitorDataFile dataFile)
        {
            if (dataFile == null)
            {
                throw new InvalidDataException("The hardware data file does not contain a document.");
            }

            if (!string.Equals(
                dataFile.FormatIdentifier,
                HardwareMonitorDataFile.CurrentFormatIdentifier,
                StringComparison.Ordinal))
            {
                throw new InvalidDataException("The hardware data file has an unsupported format identifier.");
            }

            if (dataFile.SchemaVersion != HardwareMonitorDataFile.CurrentSchemaVersion)
            {
                throw new InvalidDataException($"Hardware data schema version {dataFile.SchemaVersion} is not supported.");
            }

            if (!Guid.TryParseExact(dataFile.CaptureID, "D", out _))
            {
                throw new InvalidDataException("The hardware data file has an invalid capture identifier.");
            }

            if (dataFile.CapturedUtc == default)
            {
                throw new InvalidDataException("The hardware data file has no capture timestamp.");
            }

            if (!Enum.IsDefined(typeof(HardwareMonitorReportKind), dataFile.ReportKind))
            {
                throw new InvalidDataException("The hardware data file has an invalid report kind.");
            }

            if (dataFile.Snapshot == null || dataFile.Snapshot.Hardware == null)
            {
                throw new InvalidDataException("The hardware data file has no hardware snapshot.");
            }

            ValidateReportHash(dataFile.ReportHash);

            ValidateHardware(dataFile.Snapshot.Hardware);

        }

        /// <summary>
        /// Validates the report hash in the single hexadecimal encoding defined by the current format.
        /// </summary>
        /// <param name="reportHash">The report hash to validate.</param>
        private static void ValidateReportHash(string reportHash)
        {
            if (reportHash == null || reportHash.Length != ReportHashHexLength)
            {
                throw new InvalidDataException("The hardware data file has an invalid report SHA3-512 hash.");
            }

            foreach (var character in reportHash)
            {
                if (!Uri.IsHexDigit(character))
                {
                    throw new InvalidDataException("The hardware data file has an invalid report SHA3-512 hash.");
                }
            }
        }

        /// <summary>
        /// Validates queued information nodes and enqueues their children.
        /// </summary>
        /// <param name="queue">The queued information nodes.</param>
        /// <param name="nodeCount">The shared imported node count.</param>
        private static void ValidateInformation(Queue<NodeDepth<InformationModel>> queue, ref int nodeCount)
        {
            // Validate queued information nodes and enqueue their descendants.
            while (queue.Count > 0)
            {
                var entry = queue.Dequeue();
                var node  = entry.Node;
                int depth = entry.Depth;

                ValidateNode(node, depth, ref nodeCount);

                if (node.Children == null)
                {
                    throw new InvalidDataException("The hardware data file contains an incomplete information node.");
                }

                // Enqueue each child information node at the next depth.
                foreach (var child in node.Children)
                {
                    queue.Enqueue(new NodeDepth<InformationModel>(child, depth + 1));
                }
            }
        }

        /// <summary>
        /// Validates queued state nodes and enqueues their children.
        /// </summary>
        /// <param name="queue">The queued state nodes.</param>
        /// <param name="nodeCount">The shared imported node count.</param>
        private static void ValidateState(Queue<NodeDepth<HardwareStateModel>> queue, ref int nodeCount)
        {
            // Validate queued state nodes and enqueue their descendants.
            while (queue.Count > 0)
            {
                var entry = queue.Dequeue();
                var node  = entry.Node;
                int depth = entry.Depth;

                ValidateNode(node, depth, ref nodeCount);

                if (node.Children == null)
                {
                    throw new InvalidDataException("The hardware data file contains an incomplete state node.");
                }

                // Enqueue each child state node at the next depth.
                foreach (var child in node.Children)
                {
                    queue.Enqueue(new NodeDepth<HardwareStateModel>(child, depth + 1));
                }
            }
        }

        /// <summary>
        /// Validates one non-null node and advances the shared count.
        /// </summary>
        /// <typeparam name="TNode">The node type.</typeparam>
        /// <param name="node">The node to validate.</param>
        /// <param name="depth">The depth of the node.</param>
        /// <param name="nodeCount">The shared imported node count.</param>
        private static void ValidateNode<TNode>(TNode node, int depth, ref int nodeCount)
            where TNode : class
        {
            if (node == null)
            {
                throw new InvalidDataException("The hardware data file contains a null node.");
            }

            if (depth > MaximumTreeDepth)
            {
                throw new InvalidDataException($"The hardware data file exceeds the {MaximumTreeDepth} level hierarchy limit.");
            }

            ValidateNodeCount(++nodeCount);
        }

        /// <summary>
        /// Rejects null entries in a leaf-node collection.
        /// </summary>
        /// <typeparam name="TNode">The leaf node type.</typeparam>
        /// <param name="nodes">The leaf nodes to validate.</param>
        private static void ValidateLeafNodes<TNode>(IReadOnlyList<TNode> nodes)
            where TNode : class
        {
            if (nodes.Any(node => node == null))
            {
                throw new InvalidDataException("The hardware data file contains a null leaf node.");
            }
        }

        /// <summary>
        /// Validates the cumulative imported item count.
        /// </summary>
        /// <param name="nodeCount">The cumulative node count.</param>
        private static void ValidateNodeCount(int nodeCount)
        {
            if (nodeCount > MaximumNodeCount)
            {
                throw new InvalidDataException($"The hardware data file exceeds the {MaximumNodeCount} item limit.");
            }
        }

        #endregion

        #region Nested Types

        /// <summary>
        /// Tracks an imported node at its current validation depth.
        /// </summary>
        /// <typeparam name="T">The imported node type.</typeparam>
        private readonly struct NodeDepth<T>
        {
            #region Constructor

            /// <summary>
            /// Creates a value that tracks an imported node at its current validation depth.
            /// </summary>
            /// <param name="node">The node to validate.</param>
            /// <param name="depth">The node depth. The root depth is one.</param>
            public NodeDepth(T node, int depth)
            {
                Node  = node;
                Depth = depth;
            }

            #endregion

            #region Properties

            /// <summary>
            /// Gets the node to validate.
            /// </summary>
            public T Node { get; }

            /// <summary>
            /// Gets the node depth. The root depth is one.
            /// </summary>
            public int Depth { get; }

            #endregion
        }

        #endregion
    }
}

// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Buffers;
using BlackSharp.Core.Extensions;
using BlackSharp.HardwareMonitoring.Contracts.Protocol.Messages;
using System.Buffers;
using System.Buffers.Binary;
using System.Diagnostics;
using System.Text.Json;

namespace BlackSharp.HardwareMonitoring.Contracts.Protocol
{
    /// <summary>
    /// Reads and writes length-prefixed JSON protocol messages.
    /// </summary>
    public static class HardwareMonitorProtocolStream
    {
        #region Fields

        /// <summary>
        /// Sets the initial capacity of the serialized frame buffer in bytes.
        /// </summary>
        private const int InitialWriteBufferSize = 16 * 1024;

        /// <summary>
        /// Sets the length-prefix size in bytes.
        /// </summary>
        private const int LengthPrefixSize       = 4;

        /// <summary>
        /// Limits the JSON payload size in bytes.
        /// </summary>
        private const int MaximumMessageSize     = 16 * 1024 * 1024;

        /// <summary>
        /// Stores the most recent JSON deserialization duration in milliseconds.
        /// </summary>
        private static long s_lastDeserializationDurationMilliseconds = -1;

        /// <summary>
        /// Stores the most recent incoming JSON payload size in bytes.
        /// </summary>
        private static long s_lastReadMessageSizeBytes                = -1;

        /// <summary>
        /// Stores the most recent JSON serialization duration in milliseconds.
        /// </summary>
        private static long s_lastSerializationDurationMilliseconds   = -1;

        /// <summary>
        /// Stores the most recent outgoing JSON payload size in bytes.
        /// </summary>
        private static long s_lastWriteMessageSizeBytes               = -1;

        #endregion

        #region Properties

        /// <summary>
        /// Gets the last deserialization duration milliseconds.
        /// </summary>
        public static long? LastDeserializationDurationMilliseconds => ReadOptionalValue(ref s_lastDeserializationDurationMilliseconds);

        /// <summary>
        /// Gets the last read message size bytes.
        /// </summary>
        public static long? LastReadMessageSizeBytes                => ReadOptionalValue(ref s_lastReadMessageSizeBytes);

        /// <summary>
        /// Gets the last serialization duration milliseconds.
        /// </summary>
        public static long? LastSerializationDurationMilliseconds   => ReadOptionalValue(ref s_lastSerializationDurationMilliseconds);

        /// <summary>
        /// Gets the last write message size bytes.
        /// </summary>
        public static long? LastWriteMessageSizeBytes               => ReadOptionalValue(ref s_lastWriteMessageSizeBytes);

        #endregion

        #region Public

        /// <summary>
        /// Reads a length-prefixed protocol message using the protocol's maximum frame size.
        /// </summary>
        /// <param name="stream">The source stream.</param>
        /// <param name="cancellationToken">Cancels the read.</param>
        /// <returns>The concrete protocol message decoded from the frame.</returns>
        /// <exception cref="ArgumentNullException">
        /// Thrown when <paramref name="stream"/> is <see langword="null"/>.
        /// </exception>
        /// <exception cref="InvalidDataException">The frame length or message kind is invalid.</exception>
        public static Task<HardwareMonitorProtocolMessage> ReadMessageAsync(
            Stream stream,
            CancellationToken cancellationToken)
        {
            return ReadMessageAsync(stream, cancellationToken, MaximumMessageSize);
        }

        /// <summary>
        /// Reads a frame with a caller-specific limit.
        /// </summary>
        /// <param name="stream">The source stream.</param>
        /// <param name="cancellationToken">Cancels the operation.</param>
        /// <param name="maximumMessageSize">The maximum payload length, between one byte and the protocol limit.</param>
        /// <returns>The decoded message when its complete payload has been read.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="stream"/> is <see langword="null"/>.</exception>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="maximumMessageSize"/> is not between one byte and the protocol's maximum payload size.
        /// </exception>
        /// <exception cref="InvalidDataException">The frame length or decoded message is invalid.</exception>
        /// <exception cref="OperationCanceledException">The cancellation token is canceled.</exception>
        public static async Task<HardwareMonitorProtocolMessage> ReadMessageAsync(
            Stream stream,
            CancellationToken cancellationToken,
            int maximumMessageSize)
        {
            if (maximumMessageSize <= 0 || maximumMessageSize > MaximumMessageSize)
            {
                throw new ArgumentOutOfRangeException(nameof(maximumMessageSize));
            }

            if (stream == null)
            {
                throw new ArgumentNullException(nameof(stream));
            }

            var lengthBuffer = ArrayPool<byte>.Shared.Rent(LengthPrefixSize);

            // Read the length prefix and validate the payload size before renting its buffer from the shared pool.
            try
            {
                await ReadExactlyAsync(
                    stream,
                    lengthBuffer,
                    0,
                    LengthPrefixSize,
                    cancellationToken).ConfigureAwait(false);

                var messageSize = BinaryPrimitives.ReadInt32BigEndian(lengthBuffer.AsSpan(0, LengthPrefixSize));

                if (messageSize <= 0 || messageSize > maximumMessageSize)
                {
                    throw new InvalidDataException("Invalid protocol message size.");
                }

                var  messageBuffer = ArrayPool<byte>.Shared.Rent(messageSize);
                bool clearMessageBuffer = false;

                try
                {
                    await ReadExactlyAsync(
                        stream,
                        messageBuffer,
                        0,
                        messageSize,
                        cancellationToken).ConfigureAwait(false);

                    var deserializationStopwatch = Stopwatch.StartNew();

                    var messageBytes = messageBuffer.AsMemory(0, messageSize);
                    var kind         = ReadMessageKind(messageBytes);
                    var typeInfo     = HardwareMonitorProtocolMessageTypes.GetTypeInfo(kind);
                    var message      = JsonSerializer.Deserialize(messageBytes.Span, typeInfo)
                        as HardwareMonitorProtocolMessage;

                    clearMessageBuffer = message is HelloProtocolMessage hello
                        && !string.IsNullOrEmpty(hello.AuthenticationToken);

                    deserializationStopwatch.Stop();

                    Interlocked.Exchange(ref s_lastReadMessageSizeBytes, messageSize);
                    Interlocked.Exchange(
                        ref s_lastDeserializationDurationMilliseconds,
                        TimeSpanExtensions.ToDurationMilliseconds(deserializationStopwatch.Elapsed));

                    return message ?? throw new InvalidDataException("Invalid protocol message.");
                }
                finally
                {
                    ArrayPool<byte>.Shared.Return(messageBuffer, clearMessageBuffer);
                }
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(lengthBuffer);
            }
        }

        /// <summary>
        /// Writes a length-prefixed concrete protocol message to a stream.
        /// </summary>
        /// <param name="stream">The destination stream.</param>
        /// <param name="message">The concrete message to serialize.</param>
        /// <param name="cancellationToken">Cancels the write.</param>
        /// <returns>A task that completes after the frame is flushed.</returns>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="stream"/> or <paramref name="message"/> is <see langword="null"/>.
        /// </exception>
        /// <exception cref="InvalidDataException">The type and kind differ, or the payload exceeds the protocol limit.</exception>
        public static async Task WriteMessageAsync(
            Stream stream,
            HardwareMonitorProtocolMessage message,
            CancellationToken cancellationToken)
        {
            if (stream == null)
            {
                throw new ArgumentNullException(nameof(stream));
            }

            if (message == null)
            {
                throw new ArgumentNullException(nameof(message));
            }

            // Reserve the length prefix and serialize the payload in one buffer before writing the frame.
            using var messageBuffer = new PooledByteBufferWriter(
                InitialWriteBufferSize,
                message is HelloProtocolMessage hello
                    && !string.IsNullOrEmpty(hello.AuthenticationToken));

            messageBuffer.GetSpan(LengthPrefixSize);
            messageBuffer.Advance(LengthPrefixSize);

            var serializationStopwatch = Stopwatch.StartNew();

            using (var jsonWriter = new Utf8JsonWriter(messageBuffer))
            {
                var typeInfo = HardwareMonitorProtocolMessageTypes.GetTypeInfo(message.Kind);

                if (typeInfo.Type != message.GetType())
                {
                    throw new InvalidDataException("The protocol message type does not match its kind.");
                }

                JsonSerializer.Serialize(
                    jsonWriter,
                    message,
                    typeInfo);

                jsonWriter.Flush();
            }

            serializationStopwatch.Stop();

            var messageSize = messageBuffer.WrittenCount - LengthPrefixSize;

            if (messageSize > MaximumMessageSize)
            {
                throw new InvalidDataException("Protocol message is too large.");
            }

            BinaryPrimitives.WriteInt32BigEndian(
                messageBuffer.WrittenSpan.Slice(0, LengthPrefixSize),
                messageSize);

            Interlocked.Exchange(
                ref s_lastSerializationDurationMilliseconds,
                TimeSpanExtensions.ToDurationMilliseconds(serializationStopwatch.Elapsed));

            Interlocked.Exchange(ref s_lastWriteMessageSizeBytes, messageSize);

            var writtenSegment = messageBuffer.WrittenSegment;

            await stream.WriteAsync(
                writtenSegment.Array,
                writtenSegment.Offset,
                writtenSegment.Count,
                cancellationToken).ConfigureAwait(false);

            await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
        }

        #endregion

        #region Private

        /// <summary>
        /// Reads the message discriminator from a JSON frame.
        /// </summary>
        /// <param name="json">The complete JSON frame.</param>
        /// <returns>The encoded message kind.</returns>
        /// <exception cref="InvalidDataException">The frame has no numeric message kind.</exception>
        private static HardwareMonitorProtocolMessageKind ReadMessageKind(ReadOnlyMemory<byte> json)
        {
            var reader = new Utf8JsonReader(json.Span);

            if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject)
            {
                throw new InvalidDataException("Invalid protocol message.");
            }

            // Locate the discriminator using the same case-insensitive property matching as the JSON context.
            while (reader.Read())
            {
                if (reader.TokenType == JsonTokenType.PropertyName
                 && reader.CurrentDepth == 1
                 && string.Equals(reader.GetString(), nameof(HardwareMonitorProtocolMessage.Kind),
                     StringComparison.OrdinalIgnoreCase))
                {
                    if (reader.Read()
                     && reader.TokenType == JsonTokenType.Number
                     && reader.TryGetInt32(out var value))
                    {
                        return (HardwareMonitorProtocolMessageKind)value;
                    }

                    break;
                }
            }

            throw new InvalidDataException("The protocol message kind is missing or invalid.");
        }

        /// <summary>
        /// Reads exactly the requested number of bytes or throws when the stream ends prematurely.
        /// </summary>
        /// <param name="stream">The stream used by the operation.</param>
        /// <param name="buffer">The destination buffer.</param>
        /// <param name="offset">The initial destination offset.</param>
        /// <param name="count">The number of bytes to read.</param>
        /// <param name="cancellationToken">A token that signals when the operation should be canceled.</param>
        /// <returns>A task that represents the asynchronous read operation.</returns>
        private static async Task ReadExactlyAsync(
            Stream stream,
            byte[] buffer,
            int offset,
            int count,
            CancellationToken cancellationToken)
        {
            // Continue reading until the requested byte count has been copied into the destination buffer.
            while (count > 0)
            {
                var readCount = await stream
                    .ReadAsync(buffer, offset, count, cancellationToken)
                    .ConfigureAwait(false);

                if (readCount == 0)
                {
                    throw new EndOfStreamException();
                }

                offset += readCount;
                count  -= readCount;
            }
        }

        /// <summary>
        /// Returns the last recorded metric, treating a negative sentinel as unavailable.
        /// </summary>
        /// <param name="value">The metric to read atomically.</param>
        /// <returns>The recorded metric, or <see langword="null"/> when unavailable.</returns>
        private static long? ReadOptionalValue(ref long value)
        {
            var current = Interlocked.Read(ref value);

            return current < 0 ? null : current;
        }

        #endregion
    }
}

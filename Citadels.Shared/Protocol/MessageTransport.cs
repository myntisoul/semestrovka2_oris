using System.Buffers.Binary;

namespace Citadels.Shared.Protocol;

public class MessageTransport
{
    private readonly Stream _stream;

    private readonly SemaphoreSlim _sendLock = new(1, 1);

    private const int MaxMessageSize = 1024 * 1024;

    public MessageTransport(Stream stream)
    {
        _stream = stream;
    }

    public async Task SendAsync(
        Message message,
        CancellationToken cancellationToken = default)
    {
        byte[] body = MessageSerializer.Serialize(message);

        if (body.Length > MaxMessageSize)
            throw new InvalidDataException("Message is too large");

        byte[] header = new byte[4];

        BinaryPrimitives.WriteInt32BigEndian(
            header, body.Length);

        await _sendLock.WaitAsync(cancellationToken);

        try
        {
            await _stream.WriteAsync(header, cancellationToken);
            await _stream.WriteAsync(body, cancellationToken);
        }
        finally
        {
            _sendLock.Release();
        }
    }

    public async Task<Message?> ReceiveAsync(
        CancellationToken cancellationToken = default)
    {
        byte[] header = new byte[4];

        int bytesRead = await _stream.ReadAsync(
            header.AsMemory(0, 4), cancellationToken);

        if (bytesRead == 0)
            return null;

        if (bytesRead < 4)
        {
            await _stream.ReadExactlyAsync(
                header.AsMemory(bytesRead),
                cancellationToken);
        }

        int length = BinaryPrimitives.ReadInt32BigEndian(header);

        if (length <= 0 || length > MaxMessageSize)
            throw new InvalidDataException("Invalid message size");

        byte[] body = new byte[length];

        await _stream.ReadExactlyAsync(
            body, cancellationToken);

        return MessageSerializer.Deserialize(body);
    }
}
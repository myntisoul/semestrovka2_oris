using System.Net.Sockets;

namespace Citadels.Services;

public sealed class TcpChatClient : IDisposable
{
    private TcpClient? _client;
    private StreamReader? _reader;
    private StreamWriter? _writer;

    public event Action<string>? MessageReceived;

    public async Task ConnectAsync(
        string host,
        int port,
        string userName)
    {
        if (_client is not null)
        {
            throw new InvalidOperationException(
                "Клиент уже подключён.");
        }

        var client = new TcpClient();

        try
        {
            await client.ConnectAsync(host, port);

            NetworkStream stream = client.GetStream();

            var reader = new StreamReader(stream);
            var writer = new StreamWriter(stream)
            {
                AutoFlush = true
            };

            await writer.WriteLineAsync(userName);

            _client = client;
            _reader = reader;
            _writer = writer;

            _ = ReceiveMessagesAsync();
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }

    public async Task SendMessageAsync(string message)
    {
        if (_writer is null)
        {
            throw new InvalidOperationException(
                "Нет подключения к серверу.");
        }

        await _writer.WriteLineAsync(message);
    }

    private async Task ReceiveMessagesAsync()
    {
        try
        {
            while (_reader is not null)
            {
                string? message =
                    await _reader.ReadLineAsync();

                if (message is null)
                {
                    break;
                }

                MessageReceived?.Invoke(message);
            }
        }
        catch (IOException)
        {
            MessageReceived?.Invoke(
                "Соединение с сервером прервано.");
        }
        catch (ObjectDisposedException)
        {
        }
        finally { Dispose(); }
    }

    public void Dispose()
    {
        _writer?.Dispose();
        _reader?.Dispose();
        _client?.Dispose();

        _reader = null;
        _writer = null;
        _client = null;
    }
}
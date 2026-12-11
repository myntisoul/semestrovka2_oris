using System.Net.Sockets;

namespace Citadels.Services;

/// <summary>
/// Предоставляет методы подключения к TCP-серверу,
/// отправки и получения текстовых сообщений.
/// </summary>
public sealed class TcpChatClient : IDisposable
{
    private TcpClient? _client;
    private StreamReader? _reader;
    private StreamWriter? _writer;

    /// <summary>
    /// Возникает при получении сообщения от сервера.
    /// </summary>
    public event Action<string>? MessageReceived;

    /// <summary>
    /// Подключается к серверу и передаёт имя пользователя.
    /// </summary>
    /// <param name="host">Адрес сервера.</param>
    /// <param name="port">TCP-порт сервера.</param>
    /// <param name="userName">Имя пользователя.</param>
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

            // Первое сообщение — имя пользователя.
            await writer.WriteLineAsync(userName);

            _client = client;
            _reader = reader;
            _writer = writer;

            // Ожидаем сообщения независимо от UI.
            _ = ReceiveMessagesAsync();
        }
        catch
        {
            client.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Отправляет текстовое сообщение серверу.
    /// </summary>
    public async Task SendMessageAsync(string message)
    {
        if (_writer is null)
        {
            throw new InvalidOperationException(
                "Нет подключения к серверу.");
        }

        await _writer.WriteLineAsync(message);
    }

    /// <summary>
    /// Непрерывно получает сообщения от сервера.
    /// </summary>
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
            // Соединение закрыто пользователем.
        }
        finally { Dispose(); }
    }

    /// <summary>
    /// Закрывает TCP-соединение.
    /// </summary>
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
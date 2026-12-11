using System.Net.Sockets;
using Citadels.Shared.Protocol;
using Citadels.Shared.DTOs;

namespace Citadels.Services;

public class TcpGameClient
{
    private TcpClient? _client;
    private MessageTransport? _transport;

    public async Task ConnectAsync(
        string host,
        int port,
        string nickname,
        string email)
    {
        _client = new TcpClient();

        await _client.ConnectAsync(host, port);

        _transport = new MessageTransport(
            _client.GetStream());

        var message = Message.Create(
            MessageType.JoinGame,
            new JoinGameDto
            {
                Nickname = nickname,
                Email = email
            });

        await SendAsync(message);
    }

    public async Task SendAsync(Message message)
    {
        if (_transport == null)
            throw new InvalidOperationException("Нет соединения");

        await _transport.SendAsync(message);
    }

    public async Task<Message?> ReceiveAsync()
    {
        if (_transport == null)
            throw new InvalidOperationException("Нет соединения");

        return await _transport.ReceiveAsync();
    }

    public void Disconnect()
    {
        _client?.Close();
        _client = null;
        _transport = null;
    }
}
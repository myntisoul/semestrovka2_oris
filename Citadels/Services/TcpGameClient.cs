using Citadels.Shared.DTOs;
using Citadels.Shared.Protocol;

namespace Citadels.Services;

public class TcpGameClient
{
    private GameConnection? connection;

    public async Task ConnectAsync(string host, int port, string? fingerprint, string nickname, string email)
    {
        connection = await GameConnection.ConnectAsync(host, port, fingerprint);
        await SendAsync(Message.Create(MessageType.JoinGame, new JoinGameDto { Nickname = nickname, Email = email }));
    }

    public async Task SendAsync(Message message)
    {
        var activeConnection = connection ?? throw new InvalidOperationException("Нет соединения");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(4));
        try
        {
            await activeConnection.Transport.SendAsync(message, timeout.Token);
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or OperationCanceledException)
        {
            Disconnect();
            throw;
        }
    }

    public Task<Message?> ReceiveAsync() =>
        (connection ?? throw new InvalidOperationException("Нет соединения")).Transport.ReceiveAsync();

    public void Disconnect()
    {
        connection?.Dispose();
        connection = null;
    }
}

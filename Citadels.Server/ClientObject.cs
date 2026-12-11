using System.Net.Mail;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using Citadels.Server.Models;
using Citadels.Shared.DTOs;
using Citadels.Shared.Protocol;

namespace Citadels.Server;

internal sealed class ClientObject(TcpClient socket, ServerObject server)
{
    private MessageTransport? transport;
    private Player? player;

    public Player Player => player ?? throw new InvalidOperationException("Игрок не зарегистрирован");

    public async Task ProcessAsync(X509Certificate2 certificate, CancellationToken cancellationToken)
    {
        using var tls = new SslStream(socket.GetStream(), leaveInnerStreamOpen: false);
        try
        {
            using var handshake = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            handshake.CancelAfter(TimeSpan.FromSeconds(10));
            await tls.AuthenticateAsServerAsync(new SslServerAuthenticationOptions
            {
                ServerCertificate = certificate,
                EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13
            }, handshake.Token);

            transport = new MessageTransport(tls);
            var first = await transport.ReceiveAsync(handshake.Token);
            if (first == null)
                return;
            if (first.Type != MessageType.JoinGame)
            {
                await SendErrorAsync("Сначала подключитесь к лобби");
                return;
            }

            var profile = first.GetPayload<JoinGameDto>();
            string? nickname = profile?.Nickname?.Trim();
            string? email = profile?.Email?.Trim();

            if (string.IsNullOrWhiteSpace(nickname) || nickname.Length > 24 || nickname.Any(char.IsControl)
                || string.IsNullOrWhiteSpace(email) || email.Length > 100
                || !MailAddress.TryCreate(email, out var address) || address.Address != email)
            {
                await SendErrorAsync("Укажите никнейм до 24 символов и корректную электронную почту");
                return;
            }

            player = new Player { Nickname = nickname, Email = email };
            if (!await server.JoinAsync(this))
                return;

            while (await transport.ReceiveAsync(cancellationToken) is { } message)
                await server.HandleGameMessageAsync(this, message);
        }
        catch (Exception ex) when (ex is IOException or SocketException or AuthenticationException or OperationCanceledException
            or ObjectDisposedException or InvalidDataException or JsonException)
        {
            if (!cancellationToken.IsCancellationRequested)
                Console.WriteLine($"Соединение закрыто: {ex.Message}");
        }
        finally
        {
            Close();
            if (player != null)
                await server.RemoveConnectionAsync(this);
        }
    }

    public async Task SendAsync(Message message)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(3));
        await transport!.SendAsync(message, timeout.Token);
    }

    public Task SendErrorAsync(string description) =>
        SendAsync(Message.Create(MessageType.Error, new ErrorDto { Description = description }));

    public void Close() => socket.Dispose();
}

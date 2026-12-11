using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text.Json;
using Citadels.Server.Models;
using Citadels.Shared.DTOs;
using Citadels.Shared.Protocol;

namespace Citadels.Server;

public class ServerObject(int port = GameConnection.DefaultPort, bool publishLocalFingerprint = true)
{
    private readonly TcpListener listener = new(IPAddress.Any, port);
    private readonly List<ClientObject> clients = new();
    private readonly SemaphoreSlim clientsLock = new(1, 1);
    private readonly GameEngine game = new();

    public int Port { get; private set; }
    public string Fingerprint { get; private set; } = "";

    public async Task ListenAsync(CancellationToken cancellationToken = default)
    {
        using var certificate = ServerCertificate.Create();
        using var shutdown = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var connections = new List<Task>();
        listener.Start();

        try
        {
            Port = ((IPEndPoint)listener.LocalEndpoint).Port;
            Fingerprint = certificate.GetCertHashString(HashAlgorithmName.SHA256);
            Console.WriteLine($"Сервер слушает TCP-порт {Port}");
            Console.WriteLine($"TLS SHA-256: {Fingerprint}");
            if (publishLocalFingerprint)
                ServerCertificate.PublishLocalFingerprint(Port, Fingerprint);

            while (!shutdown.IsCancellationRequested)
            {
                var socket = await listener.AcceptTcpClientAsync(shutdown.Token);
                connections.RemoveAll(connection => connection.IsCompleted);
                connections.Add(new ClientObject(socket, this).ProcessAsync(certificate, shutdown.Token));
            }
        }
        catch (OperationCanceledException) when (shutdown.IsCancellationRequested)
        {
        }
        finally
        {
            listener.Stop();
            await shutdown.CancelAsync();
            await Task.WhenAll(connections);
        }
    }

    internal async Task<bool> JoinAsync(ClientObject client)
    {
        await clientsLock.WaitAsync();
        try
        {
            if (game.State.Phase != GamePhase.Lobby)
                return await RejectAsync(client, "Партия уже началась");
            if (clients.Count >= GameRules.PlayerCount)
                return await RejectAsync(client, "Лобби заполнено");
            if (clients.Any(c => string.Equals(c.Player.Nickname, client.Player.Nickname, StringComparison.OrdinalIgnoreCase)))
                return await RejectAsync(client, "Этот никнейм уже занят");

            clients.Add(client);
            Console.WriteLine($"{client.Player.Nickname} подключился ({clients.Count}/{GameRules.PlayerCount})");
            await BroadcastPlayerListAsync();
            return true;
        }
        finally
        {
            clientsLock.Release();
        }
    }

    private static async Task<bool> RejectAsync(ClientObject client, string reason)
    {
        await client.SendErrorAsync(reason);
        return false;
    }

    internal async Task RemoveConnectionAsync(ClientObject client)
    {
        await clientsLock.WaitAsync();
        try
        {
            if (!clients.Remove(client))
                return;

            var phase = game.State.Phase;
            if (phase != GamePhase.Lobby)
                game.Reset();

            await BroadcastPlayerListAsync();
            if (phase is GamePhase.CharacterSelection or GamePhase.PlayerTurn)
                await BroadcastAsync(Error("Игрок покинул партию. Лобби снова открыто."));

            Console.WriteLine($"{client.Player.Nickname} отключился");
        }
        finally
        {
            clientsLock.Release();
        }
    }

    internal async Task HandleGameMessageAsync(ClientObject client, Message message)
    {
        await clientsLock.WaitAsync();
        try
        {
            var playerId = client.Player.Id;
            switch (message.Type)
            {
                case MessageType.StartGame:
                    if (game.State.Phase is not (GamePhase.Lobby or GamePhase.Finished))
                        return;
                    game.Start(clients.Select(c => c.Player).ToList());
                    break;
                case MessageType.SelectCharacter:
                    game.SelectCharacter(playerId, (CharacterType)Require<SelectedCharacterDto>(message).CharId);
                    break;
                case MessageType.TakeGold:
                    game.TakeGold(playerId);
                    break;
                case MessageType.DrawCards:
                    game.DrawCards(playerId);
                    break;
                case MessageType.SelectDistrict:
                    game.SelectDistrict(playerId, Require<SelectDistrictDto>(message).DistrictId);
                    break;
                case MessageType.BuildDistrict:
                    game.BuildDistrict(playerId, Require<BuildDistrictDto>(message).DistrictId);
                    break;
                case MessageType.UseAbility:
                    game.UseAbility(playerId, Require<UseAbilityDto>(message));
                    break;
                case MessageType.EndTurn:
                    game.EndTurn(playerId);
                    break;
                default:
                    throw new InvalidOperationException("Неизвестное действие");
            }

            await Task.WhenAll(clients.Select(c =>
                SendSafelyAsync(c, Message.Create(MessageType.GameState, game.SnapshotFor(c.Player)))));

            if (game.State.Result is { } result)
            {
                Console.WriteLine($"Победитель: {result.WinnerName} ({result.Standings[0].Score} очк.)");
                await BroadcastAsync(Message.Create(MessageType.GameOver, result));
            }
        }
        catch (JsonException)
        {
            await SendSafelyAsync(client, Error("Некорректные данные действия"));
        }
        catch (InvalidOperationException ex)
        {
            await SendSafelyAsync(client, Error(ex.Message));
        }
        finally
        {
            clientsLock.Release();
        }
    }

    private static T Require<T>(Message message) where T : class =>
        message.GetPayload<T>() ?? throw new JsonException("Отсутствуют данные действия");

    private static Message Error(string description) => Message.Create(MessageType.Error,
        new ErrorDto { Description = description });

    // Все рассылки выполняются под clientsLock, чтобы события приходили в порядке применения действий.
    private Task BroadcastPlayerListAsync() => BroadcastAsync(Message.Create(MessageType.PlayerList, new PlayerListDto
    {
        Players = clients.Select(c => new PlayerDto { Id = c.Player.Id, Nickname = c.Player.Nickname }).ToList()
    }));

    private Task BroadcastAsync(Message message) => Task.WhenAll(clients.Select(c => SendSafelyAsync(c, message)));

    private static async Task SendSafelyAsync(ClientObject client, Message message)
    {
        try
        {
            await client.SendAsync(message);
        }
        catch (Exception ex) when (ex is IOException or SocketException or ObjectDisposedException or OperationCanceledException)
        {
            client.Close();
        }
    }
}

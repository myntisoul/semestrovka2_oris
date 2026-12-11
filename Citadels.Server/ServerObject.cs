using Citadels.Server.Models;
using Citadels.Shared.DTOs;
using Citadels.Shared.Protocol;
using System.Net;
using System.Net.Sockets;

namespace Citadels.Server;

public class ServerObject
{
    private readonly TcpListener tcpListener = new TcpListener(IPAddress.Any, 8888);
    private readonly List<ClientObject> clients = new();
    private readonly SemaphoreSlim clientsLock = new(1, 1);
    private const int MaxPlayers = GameEngine.RequiredPlayerCount;
    private readonly GameEngine game = new();

    public async Task ListenAsync()
    {
        tcpListener.Start();

        Console.WriteLine("Сервер запущен");

        try
        {
            while (true)
            {
                TcpClient tcpClient =
                    await tcpListener.AcceptTcpClientAsync();

                var client = new ClientObject(tcpClient, this);

                _ = client.ProcessAsync();
            }
        }
        finally
        {
            tcpListener.Stop();
        }
    }

    public async Task<bool> JoinAsync(ClientObject client)
    {
        await clientsLock.WaitAsync();

        try
        {
            if (game.State.Phase != GamePhase.Lobby)
            {
                await client.SendErrorAsync("Игра уже началась");

                return false;
            }

            if (clients.Count >= MaxPlayers)
            {
                await client.SendErrorAsync(
                    "Лобби заполнено");

                return false;
            }

            clients.Add(client);

            Console.WriteLine(
                $"{client.Player!.Nickname} подключился. " +
                $"Игроков: {clients.Count}/{MaxPlayers}");

            await BroadcastPlayerListAsync();

            return true;
        }
        finally
        {
            clientsLock.Release();
        }
    }

    public async Task RemoveConnectionAsync(
        ClientObject client)
    {
        await clientsLock.WaitAsync();

        try
        {
            if (clients.Remove(client))
            {
                if (game.State.Phase != GamePhase.Lobby)
                {
                    game.Reset();

                    await BroadcastMessageAsync(
                        Message.Create(
                            MessageType.Error,
                            new ErrorDto
                            {
                                Description = "Игрок покинул партию"
                            }));
                }
                Console.WriteLine(
                    $"{client.Player!.Nickname} отключился");

                await BroadcastPlayerListAsync();
            }
        }
        finally
        {
            clientsLock.Release();
        }
    }

    private async Task BroadcastPlayerListAsync()
    {
        var playerDtos = clients.Select(c => new PlayerDto
        {
            Id = c.Player!.Id,
            Nickname = c.Player.Nickname
        }).ToList();

        var message = Message.Create(
            MessageType.PlayerList,
            new PlayerListDto
            {
                Players = playerDtos
            });

        await BroadcastMessageAsync(message);
    }

    // Вызывается внутри защищённого участка clientsLock.
    private async Task BroadcastMessageAsync(Message message)
    {
        foreach (var client in clients)
        {
            try
            {
                await client.SendAsync(message);
            }
            catch (Exception ex) when (
                ex is IOException or SocketException
                or ObjectDisposedException
                or OperationCanceledException)
            {
                Console.WriteLine(ex.Message);

                client.Close();
            }
        }
    }
    public async Task HandleGameMessageAsync(ClientObject client, Message message)
    {
        await clientsLock.WaitAsync();

        try
        {
            switch (message.Type)
            {
                case MessageType.StartGame:
                    if (game.State.Phase != GamePhase.Lobby)
                        return;

                    game.Start(
                        clients.Select(c => c.Player!).ToList());

                    break;

                case MessageType.SelectCharacter:

                    var data = message
                        .GetPayload<SelectedCharacterDto>();

                    if (data == null)
                        throw new InvalidOperationException(
                            "Не указан персонаж");

                    game.SelectCharacter(
                        client.Player!.Id,
                        (CharacterType)data.CharId);

                    break;

                default:

                    await client.SendErrorAsync(
                        "Неизвестное действие");

                    return;
            }

            await BroadcastGameStateAsync();
        }
        catch (InvalidOperationException ex)
        {
            await client.SendErrorAsync(ex.Message);
        }
        finally
        {
            clientsLock.Release();
        }
    }

    private async Task BroadcastGameStateAsync()
    {
        foreach (var client in clients)
        {
            var player = client.Player!;

            var dto = new GameStateDto
            {
                Round = game.State.Round,
                Phase = game.State.Phase.ToString(),

                YourId = player.Id,
                CurrentPlayerId = game.State.CurrentPlayerId,

                Gold = player.Gold,

                Character = player.Character?.ToString(),

                Hand = player.Hand.Select(d =>
                    new DistrictDto(
                        d.Id,
                        d.Name,
                        d.Cost,
                        d.Type.ToString()))
                    .ToList()
            };

            if (game.State.Phase == GamePhase.CharacterSelection
                && game.State.CurrentPlayerId == player.Id)
            {
                dto.AvailableCharacters = game.State
                    .AvailableCharacters
                    .Select(c => new CharacterDto(
                        (int)c,
                        c.ToString()))
                    .ToList();
            }

            var message = Message.Create(
                MessageType.GameState,
                dto);

            try
            {
                await client.SendAsync(message);
            }
            catch (Exception ex) when (
                ex is IOException or SocketException
                or ObjectDisposedException
                or OperationCanceledException)
            {
                client.Close();
            }
        }
    }
}

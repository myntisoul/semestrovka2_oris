using System.Net;
using System.Net.Sockets;
using Citadels.Shared.Protocol;
using Citadels.Shared.DTOs;

namespace Citadels.Server;

public class ServerObject
{
    private readonly TcpListener tcpListener =
        new TcpListener(IPAddress.Any, 8888);

    private readonly List<ClientObject> clients = new();

    private readonly SemaphoreSlim clientsLock = new(1, 1);

    private const int MaxPlayers = 4;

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
}
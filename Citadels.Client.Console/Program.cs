using System.Net.Sockets;
using Citadels.Shared.Protocol;
using Citadels.Shared.DTOs;

string host = "127.0.0.1";
int port = 8888;

Console.Write("Введите никнейм: ");
string nickname = Console.ReadLine() ?? "";

Console.Write("Введите почту: ");
string email = Console.ReadLine() ?? "";

using TcpClient client = new();

try
{
    await client.ConnectAsync(host, port);

    var transport = new MessageTransport(
        client.GetStream());

    var message = Message.Create(
        MessageType.JoinGame,
        new JoinGameDto
        {
            Nickname = nickname,
            Email = email
        });

    await transport.SendAsync(message);

    while (true)
    {
        Message? received = await transport.ReceiveAsync();

        if (received == null)
        {
            Console.WriteLine("Соединение закрыто");
            break;
        }

        switch (received.Type)
        {
            case MessageType.PlayerList:

                var data =
                    received.GetPayload<PlayerListDto>();

                if (data == null)
                    break;

                Console.Clear();

                Console.WriteLine("=== CITADELS ===");

                Console.WriteLine(
                    $"Игроков: {data.Players.Count}/4");

                foreach (var player in data.Players)
                {
                    Console.WriteLine(player.Nickname);
                }

                if (data.Players.Count == 4)
                {
                    Console.WriteLine(
                        "\nВсе игроки подключились!");
                }
                else
                {
                    Console.WriteLine(
                        "\nОжидание игроков...");
                }

                break;

            case MessageType.Error:

                var error =
                    received.GetPayload<ErrorDto>();

                Console.WriteLine(
                    $"Ошибка: {error?.Description}");

                break;
        }
    }
}
catch (Exception ex)
{
    Console.WriteLine(ex.Message);
}
using Citadels.Shared.DTOs;
using Citadels.Shared.Protocol;

string host = args.ElementAtOrDefault(0) ?? "127.0.0.1";
int port = GameConnection.DefaultPort;
if (args.Length > 1 && (!int.TryParse(args[1], out port) || port is < 1 or > 65535))
{
    Console.Error.WriteLine("Укажите TCP-порт от 1 до 65535");
    return;
}

Console.WriteLine("Цитадели");
Console.Write("Никнейм: ");
string nickname = Console.ReadLine() ?? "";
Console.Write("Почта: ");
string email = Console.ReadLine() ?? "";
string? fingerprint = args.ElementAtOrDefault(2);
if (fingerprint == null)
{
    Console.Write("Отпечаток TLS (Enter для локального сервера): ");
    fingerprint = Console.ReadLine();
}

using var shutdown = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    shutdown.Cancel();
};

GameStateDto? latestState = null;
try
{
    using var connection = await GameConnection.ConnectAsync(host, port, fingerprint, shutdown.Token);
    var transport = connection.Transport;
    await transport.SendAsync(Message.Create(MessageType.JoinGame, new JoinGameDto { Nickname = nickname, Email = email }),
        shutdown.Token);

    Console.WriteLine("Команды: start, role <ID>, gold, draw, keep <ID>, build <ID>, ability <номер действия из списка> (или exchange <ID карт через пробел>), end, quit");
    var reader = ReceiveAsync(transport, shutdown.Token, next => latestState = next);
    while (!reader.IsCompleted)
    {
        var input = Task.Run(Console.ReadLine, shutdown.Token);
        if (await Task.WhenAny(reader, input) == reader)
            break;

        string? command = await input;
        if (command == null || command.Trim().Equals("quit", StringComparison.OrdinalIgnoreCase))
            break;

        var message = ParseCommand(command, latestState);
        if (message == null)
            Console.WriteLine("Нераспознанная команда или отсутствует идентификатор.");
        else
            await transport.SendAsync(message, shutdown.Token);
    }

    await shutdown.CancelAsync();
    await reader;
}
catch (OperationCanceledException) when (shutdown.IsCancellationRequested)
{
}
catch (Exception ex)
{
    Console.Error.WriteLine(ex.Message);
}

static Message? ParseCommand(string input, GameStateDto? state)
{
    string[] words = input.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    string argument = words.ElementAtOrDefault(1) ?? "";
    bool hasNumber = int.TryParse(argument, out int id);
    return words.FirstOrDefault()?.ToLowerInvariant() switch
    {
        "start" => Message.Create(MessageType.StartGame),
        "role" when hasNumber => Message.Create(MessageType.SelectCharacter, new SelectedCharacterDto(id)),
        "gold" => Message.Create(MessageType.TakeGold),
        "draw" => Message.Create(MessageType.DrawCards),
        "keep" when hasNumber => Message.Create(MessageType.SelectDistrict, new SelectDistrictDto(id)),
        "build" when hasNumber => Message.Create(MessageType.BuildDistrict, new BuildDistrictDto(id)),
        "ability" when hasNumber && state != null && id >= 1 && id <= state.AbilityOptions.Count =>
            Message.Create(MessageType.UseAbility, state.AbilityOptions[id - 1].Request),
        "exchange" when words.Length > 1 && words.Skip(1).All(w => int.TryParse(w, out _)) =>
            Message.Create(MessageType.UseAbility, new UseAbilityDto(Mode: "exchangeDeck", DistrictIds: words.Skip(1).Select(int.Parse).ToList())),
        "end" => Message.Create(MessageType.EndTurn),
        _ => null
    };
}

static async Task ReceiveAsync(MessageTransport transport, CancellationToken cancellationToken, Action<GameStateDto?> onState)
{
    while (await transport.ReceiveAsync(cancellationToken) is { } message)
    {
        switch (message.Type)
        {
            case MessageType.PlayerList:
                onState(null);
                var players = message.GetPayload<PlayerListDto>()!.Players;
                Console.WriteLine($"Лобби {players.Count}/{GameRules.PlayerCount} · {string.Join(", ", players.Select(p => p.Nickname))}");
                break;
            case MessageType.GameState:
                var snapshot = message.GetPayload<GameStateDto>()!;
                onState(snapshot);
                WriteState(snapshot);
                break;
            case MessageType.GameOver:
                var result = message.GetPayload<GameOverDto>()!;
                Console.WriteLine($"Победитель — {result.WinnerName}");
                foreach (var item in result.Standings)
                    Console.WriteLine($"{item.Nickname} · {item.Score} очк.");
                break;
            case MessageType.Error:
                Console.WriteLine(message.GetPayload<ErrorDto>()!.Description);
                break;
        }
    }

    Console.WriteLine("Соединение закрыто");
}

static void WriteState(GameStateDto state)
{
    string? active = state.Players.Find(p => p.Id == state.CurrentPlayerId)?.Nickname;
    string phase = state.Phase switch
    {
        GamePhase.CharacterSelection => active == null ? "Выбор роли" : $"Роль выбирает {active}",
        GamePhase.PlayerTurn => $"Ходит {active}",
        GamePhase.Finished => "Партия завершена",
        _ => "Лобби"
    };
    Console.WriteLine($"Раунд {state.Round} · {phase} · Ваши монеты {state.Gold}");
    Console.WriteLine($"Рука: {Describe(state.Hand)}");
    if (state.Character is { } character)
        Console.WriteLine($"Ваша роль — {character.Name}. {character.Description}");
    foreach (var role in state.AvailableCharacters)
        Console.WriteLine($"role {role.Id} · {role.Name}. {role.Description}");
    if (state.DrawOptions.Count > 0)
        Console.WriteLine($"keep <ID>: {Describe(state.DrawOptions)}");
    if (state.BuildOptions.Count > 0)
        Console.WriteLine($"build <ID>: {Describe(state.BuildOptions)}");
    for (int i = 0; i < state.AbilityOptions.Count; i++)
        Console.WriteLine($"ability {i+1} · {state.AbilityOptions[i].Label}");
    if (state.CanExchangeWithDeck) Console.WriteLine("exchange <ID карт через пробел>");
    if (state.RoundNotice != null) Console.WriteLine(state.RoundNotice);
    Console.WriteLine("Сброшены открыто: " + string.Join(", ", state.OpenDiscardedCharacters.Select(c => c.Name)));
    foreach (var player in state.Players)
        Console.WriteLine($"{player.Nickname} · {player.Score} очк. · {Describe(player.City)}");
}

static string Describe(IEnumerable<DistrictDto> districts) =>
    string.Join(", ", districts.Select(item => $"{item.Id} — {item.Name} ({item.Cost})"));

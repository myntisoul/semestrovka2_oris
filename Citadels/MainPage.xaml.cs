using System.Collections.ObjectModel;
using Citadels.Services;
using Citadels.Shared.DTOs;
using Citadels.Shared.Protocol;

namespace Citadels;

public partial class MainPage : ContentPage
{
    private readonly TcpGameClient _client = new();

    private readonly ObservableCollection<PlayerDto>
        players = new();

    public MainPage()
    {
        InitializeComponent();

        PlayersView.ItemsSource = players;
    }

    private async void ConnectButton_Clicked(object sender, EventArgs e)
    {
        string nickname = UserNameEntry.Text?.Trim() ?? "";
        string email = EmailEntry.Text?.Trim() ?? "";

        if (string.IsNullOrWhiteSpace(nickname) ||
            string.IsNullOrWhiteSpace(email))
        {
            SetError("Заполните все поля");
            return;
        }

        SetError(null);
        ConnectButton.IsEnabled = false;

        try
        {
            await _client.ConnectAsync("127.0.0.1", 8888, nickname, email);
            await ReceiveLoopAsync();
        }
        catch (Exception ex)
        {
            SetError($"Ошибка соединения: {ex.Message}");
        }
        finally
        {
            _client.Disconnect();

            players.Clear();
            PlayerCountLabel.Text = "0/4";

            LoginLayout.IsVisible = true;
            LobbyLayout.IsVisible = false;
            GameLayout.IsVisible = false;

            ConnectButton.IsEnabled = true;
        }
    }

    private async Task ReceiveLoopAsync()
    {
        while (true)
        {
            Message? message = await _client.ReceiveAsync();
            if (message == null)
                break;

            switch (message.Type)
            {
                case MessageType.GameState:
                    var state = message.GetPayload<GameStateDto>();
                    if (state != null)
                        UpdateGameState(state);
                    break;

                case MessageType.PlayerList:
                    var data = message.GetPayload<PlayerListDto>();
                    if (data != null)
                        UpdatePlayerList(data);
                    break;

                case MessageType.Error:
                    var error = message.GetPayload<ErrorDto>();
                    SetError(error?.Description ?? "Неизвестная ошибка");
                    EnableAvailableActions();
                    break;
            }
        }
    }

    private void UpdatePlayerList(PlayerListDto data)
    {
        players.Clear();
        foreach (var player in data.Players)
        {
            players.Add(player);
        }

        PlayerCountLabel.Text = $"{players.Count}/4";
        LoginLayout.IsVisible = false;
        GameLayout.IsVisible = false;
        LobbyLayout.IsVisible = true;
        EnableAvailableActions();
    }

    private void UpdateGameState(GameStateDto state)
    {
        SetError(null);
        LoginLayout.IsVisible = false;
        LobbyLayout.IsVisible = false;
        GameLayout.IsVisible = true;

        RoundLabel.Text = $"Раунд {state.Round}";
        GoldLabel.Text = $"Золото: {state.Gold}";
        CharacterLabel.Text = $"Ваш персонаж: {state.Character}";
        CharacterLabel.IsVisible = state.Character != null;
        HandLabel.Text = string.Join("\n", state.Hand.Select(d => $"{d.Name} — {d.Cost} золота"));

        bool isYourTurn = state.CurrentPlayerId == state.YourId;
        string? currentPlayer = players.FirstOrDefault(p => p.Id == state.CurrentPlayerId)?.Nickname;
        TurnLabel.Text = state.Phase switch
        {
            "CharacterSelection" when isYourTurn => "Выберите персонажа",
            "CharacterSelection" when currentPlayer != null => $"Персонажа выбирает {currentPlayer}",
            "CharacterSelection" => "Ожидаем выбора персонажа",
            "PlayerTurn" when isYourTurn => "Ваш ход",
            "PlayerTurn" when currentPlayer != null => $"Ходит {currentPlayer}",
            "PlayerTurn" => "Ожидаем хода игрока",
            _ => state.Phase
        };

        BindableLayout.SetItemsSource(CharacterChoices, state.AvailableCharacters);
        CharacterChoices.IsVisible = isYourTurn && state.AvailableCharacters.Count > 0;
        EnableAvailableActions();
    }

    private void SetError(string? error)
    {
        ErrorLabel.Text = error;
        ErrorLabel.IsVisible = !string.IsNullOrEmpty(error);
    }

    private void EnableAvailableActions()
    {
        StartGameButton.IsEnabled = LobbyLayout.IsVisible && players.Count == 4;
        CharacterChoices.IsEnabled = true;
    }

    private async void StartGameButton_Clicked(object sender, EventArgs e)
    {
        if (StartGameButton.IsEnabled)
            await SendGameActionAsync(Message.Create(MessageType.StartGame, new object()));
    }

    private async void CharacterButton_Clicked(object sender, EventArgs e)
    {
        if (!CharacterChoices.IsEnabled || sender is not Button { CommandParameter: CharacterDto character })
            return;

        await SendGameActionAsync(
            Message.Create(MessageType.SelectCharacter, new SelectedCharacterDto(character.Id)));
    }

    private async Task SendGameActionAsync(Message message)
    {
        SetError(null);
        StartGameButton.IsEnabled = false;
        CharacterChoices.IsEnabled = false;

        try
        {
            await _client.SendAsync(message);
        }
        catch (Exception ex)
        {
            SetError(ex.Message);
            EnableAvailableActions();
        }
    }
}

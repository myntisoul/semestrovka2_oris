using System.Security.Authentication;
using Citadels.Services;
using Citadels.Shared.DTOs;
using Citadels.Shared.Protocol;

namespace Citadels;

public partial class MainPage : ContentPage
{
    private readonly TcpGameClient client = new();
    private GameStateDto? state;
    private int playerCount;
    private bool pending;
    private bool leaving;

    public MainPage()
    {
        InitializeComponent();
    }

    private async void ConnectClicked(object sender, EventArgs e)
    {
        string nickname = NicknameEntry.Text?.Trim() ?? "";
        string email = EmailEntry.Text?.Trim() ?? "";
        string host = HostEntry.Text?.Trim() ?? "";
        if (nickname.Length == 0 || email.Length == 0 || host.Length == 0)
        {
            ShowError("Укажите никнейм, почту и адрес сервера");
            return;
        }

        if (!int.TryParse(PortEntry.Text, out int port) || port is < 1 or > 65535)
        {
            ShowError("Введите TCP-порт от 1 до 65535");
            return;
        }

        ShowError(null);
        leaving = false;
        ConnectButton.IsEnabled = false;
        ConnectButton.Text = "Подключаемся…";
        ProfileLabel.Text = $"{nickname} · {email}";

        try
        {
            await client.ConnectAsync(host, port, FingerprintEntry.Text, nickname, email);
            await ReceiveLoopAsync();
        }
        catch (AuthenticationException) when (!leaving)
        {
            ShowError("Проверка TLS не пройдена. Сверьте отпечаток с отпечатком в окне сервера.");
        }
        catch (OperationCanceledException) when (!leaving)
        {
            ShowError("Сервер не ответил вовремя. Проверьте адрес и порт.");
        }
        catch (Exception ex)
        {
            if (!leaving && !ErrorPanel.IsVisible)
                ShowError(ex.Message);
        }
        finally
        {
            client.Disconnect();
            ResetGame();
            pending = false;
            playerCount = 0;
            LoginPanel.IsVisible = true;
            LobbyPanel.IsVisible = false;
            DisconnectButton.IsVisible = false;
            ConnectButton.IsEnabled = true;
            ConnectButton.Text = "Подключиться";
        }
    }

    private void DisconnectClicked(object sender, EventArgs e)
    {
        leaving = true;
        ShowError(null);
        client.Disconnect();
    }

    private async Task ReceiveLoopAsync()
    {
        while (await client.ReceiveAsync() is { } message)
        {
            pending = false;
            switch (message.Type)
            {
                case MessageType.PlayerList:
                    UpdateLobby(message.GetPayload<PlayerListDto>()!.Players);
                    break;
                case MessageType.GameState:
                    UpdateGame(message.GetPayload<GameStateDto>()!);
                    break;
                case MessageType.GameOver:
                    ShowResults(message.GetPayload<GameOverDto>()!);
                    break;
                case MessageType.Error:
                    ShowError(message.GetPayload<ErrorDto>()!.Description);
                    RefreshActions();
                    break;
            }
        }

        if (!leaving && !ErrorPanel.IsVisible)
            ShowError("Сервер закрыл соединение");
    }

    private void UpdateLobby(IReadOnlyCollection<PlayerDto> players)
    {
        ResetGame();
        playerCount = players.Count;
        PlayerCount.Text = $"{playerCount} / {GameRules.PlayerCount}";
        LobbyPlayers.Children.Clear();
        foreach (var player in players)
            LobbyPlayers.Children.Add(TextLabel(player.Nickname, bold: true));

        int remaining = GameRules.PlayerCount - playerCount;
        LobbyStatus.Text = remaining == 0 ? "Все игроки подключились" : $"Свободных мест: {remaining}";
        LoginPanel.IsVisible = false;
        LobbyPanel.IsVisible = true;
        DisconnectButton.IsVisible = true;
        RefreshActions();
    }

    private void UpdateGame(GameStateDto next)
    {
        var previous = state;
        bool sameMatch = previous?.MatchId == next.MatchId;
        if (!sameMatch)
            ResetGame();

        state = next;
        ShowError(null);
        LobbyPanel.IsVisible = false;
        GamePanel.IsVisible = true;
        bool isYourTurn = next.CurrentPlayerId == next.YourId;
        string? active = next.Players.Find(p => p.Id == next.CurrentPlayerId)?.Nickname;

        RoundLabel.Text = next.IsFinalRound ? $"Раунд {next.Round} · заключительный" : $"Раунд {next.Round}";
        TurnLabel.Text = next.Phase switch
        {
            GamePhase.CharacterSelection when isYourTurn => "Выберите персонажа",
            GamePhase.CharacterSelection => $"Персонажа выбирает {active}",
            GamePhase.PlayerTurn when next.DrawOptions.Count > 0 => $"Оставьте карт: {next.DrawKeepCount}",
            GamePhase.PlayerTurn when isYourTurn => "Ваш ход",
            GamePhase.PlayerTurn => $"Ходит {active}",
            GamePhase.Finished => "Партия завершена",
            _ => ""
        };
        if (next.OpenDiscardedCharacters.Count > 0)
            TurnLabel.Text += "\nСброшены открыто: " + string.Join(", ", next.OpenDiscardedCharacters.Select(c => c.Name));
        if (next.RoundNotice != null) TurnLabel.Text += "\n" + next.RoundNotice;
        GoldLabel.Text = next.Gold.ToString();
        RoleLabel.IsVisible = next.Character != null;
        RoleLabel.Text = next.Character is { } role ? $"Ваш персонаж — {role.Name}. {role.Description}" : "";

        HandCards.Children.Clear();
        if (next.Hand.Count == 0)
            HandCards.Children.Add(TextLabel("В руке нет карт", muted: true));
        foreach (var district in next.Hand)
            HandCards.Children.Add(DistrictCard(district));

        RenderCities(next);
        RefreshActions();

        ConstructionNotice.IsVisible = next.LastConstruction != null;
        if (next.LastConstruction is { } build)
        {
            ConstructionLabel.Text = $"{build.Nickname} · новый квартал «{build.DistrictName}»";
            if (previous?.LastConstruction?.DistrictId != build.DistrictId || !sameMatch)
                PlayConstructionAnimation();
        }

        if (sameMatch && next.Gold > previous!.Gold)
            PlayGoldAnimation();

        if (!sameMatch || next.Phase != previous!.Phase || (isYourTurn && previous.CurrentPlayerId != next.YourId))
            _ = ContentScroll.ScrollToAsync(0, 0, animated: false);
    }

    private void RenderCities(GameStateDto game)
    {
        Cities.Children.Clear();
        foreach (var player in game.Players)
        {
            bool isCurrent = player.Id == game.CurrentPlayerId;
            var header = new Grid { ColumnSpacing = 10 };
            header.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            header.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
            header.Add(TextLabel(player.Nickname + (player.HasCrown ? " ♛" : "") + (player.Id == game.YourId ? " · вы" : ""), bold: true,
                color: isCurrent ? ThemeColor("Accent") : null));
            header.Add(TextLabel($"{player.Score} очк.", bold: true), 1);

            var view = new VerticalStackLayout { Spacing = 5, Padding = new Thickness(10, 8) };
            view.Children.Add(header);
            string role = player.RevealedCharacter == null ? "" : $" · {player.RevealedCharacter}";
            view.Children.Add(TextLabel($"Монеты {player.Gold} · карты {player.HandCount}{role}", muted: true));
            view.Children.Add(TextLabel(player.City.Count == 0 ? "Кварталов пока нет"
                : string.Join(", ", player.City.Select(d => d.Name)), muted: true));

            Cities.Children.Add(new Border
            {
                Content = view,
                BackgroundColor = Color.FromArgb(isCurrent ? "#303044" : "#161F2A"),
                StrokeThickness = 0,
                StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 9 }
            });
        }
    }

    private void RefreshActions()
    {
        StartButton.IsEnabled = !pending && playerCount == GameRules.PlayerCount;
        ResultsPanel.IsEnabled = !pending;
        Actions.Children.Clear();
        if (state is not { } game)
        {
            ActionPanel.IsVisible = false;
            return;
        }

        foreach (var role in game.AvailableCharacters)
            Actions.Children.Add(CharacterCard(role));

        var resources = NewActionRow();
        if (game.CanTakeGold)
            resources.Children.Add(ActionButton("Взять 2 монеты", Message.Create(MessageType.TakeGold)));
        if (game.CanDrawCards)
            resources.Children.Add(ActionButton("Посмотреть карты", Message.Create(MessageType.DrawCards)));
        AddActions("Ресурсы", resources);

        var draw = NewActionRow();
        foreach (var district in game.DrawOptions)
            draw.Children.Add(DistrictCard(district, Message.Create(MessageType.SelectDistrict, new SelectDistrictDto(district.Id))));
        AddActions("Выбор карты", draw);

        if (game.AbilityOptions.Count > 0 || game.CanExchangeWithDeck)
            RenderAbility(game);

        var build = NewActionRow();
        foreach (var district in game.BuildOptions)
            build.Children.Add(ActionButton($"{district.Name} · {district.Cost}",
                Message.Create(MessageType.BuildDistrict, new BuildDistrictDto(district.Id))));
        AddActions("Строительство", build);

        if (game.CanEndTurn)
            Actions.Children.Add(ActionButton("Завершить ход", Message.Create(MessageType.EndTurn), secondary: true));

        ActionPanel.IsVisible = Actions.Children.Count > 0;
        ActionPanel.IsEnabled = !pending;
    }

    private void RenderAbility(GameStateDto game)
    {
        var row = NewActionRow();
        foreach (var option in game.AbilityOptions)
            row.Children.Add(ActionButton(option.Label,
                Message.Create(MessageType.UseAbility, option.Request), secondary: true));
        AddActions("Способности персонажа и кварталов", row);
        if (game.CanExchangeWithDeck)
        {
            var exchange = new VerticalStackLayout { Spacing = 5 };
            exchange.Children.Add(TextLabel("Чародей: отметьте карты для обмена с колодой", bold: true));
            var selected = new HashSet<int>();
            var submit = new Button { Text = "Обменять выбранные карты", IsEnabled = false };
            foreach (var district in game.Hand)
            {
                var check = new CheckBox();
                check.CheckedChanged += (_, e) =>
                {
                    if (e.Value) selected.Add(district.Id); else selected.Remove(district.Id);
                    submit.IsEnabled = selected.Count > 0 && !pending;
                };
                var line = new HorizontalStackLayout { Spacing = 8 };
                line.Children.Add(check);
                line.Children.Add(TextLabel(district.Name));
                exchange.Children.Add(line);
            }
            submit.Clicked += async (_, _) =>
            {
                if (selected.Count > 0)
                    await SendActionAsync(Message.Create(MessageType.UseAbility,
                        new UseAbilityDto(Mode: "exchangeDeck", DistrictIds: selected.ToList())));
            };
            exchange.Children.Add(submit);
            Actions.Children.Add(exchange);
        }
    }

    private void ShowResults(GameOverDto result)
    {
        WinnerLabel.Text = result.WinnerId == state?.YourId ? "Вы победили!" : $"Победитель — {result.WinnerName}";
        Standings.Children.Clear();
        for (int position = 0; position < result.Standings.Count; position++)
        {
            var player = result.Standings[position];
            Standings.Children.Add(TextLabel(
                $"{position + 1}. {player.Nickname} · {player.Score} очк. · кварталы {player.Districts} · монеты {player.Gold}",
                bold: position == 0));
        }

        ResultsPanel.IsVisible = true;
        RefreshActions();
        _ = ContentScroll.ScrollToAsync(0, 0, animated: false);
    }

    private void ResetGame()
    {
        state = null;
        GamePanel.IsVisible = false;
        ResultsPanel.IsVisible = false;
        ConstructionNotice.IsVisible = false;
        this.AbortAnimation("GoldGain");
        this.AbortAnimation("Construction");
        GoldBadge.Scale = 1;
        ConstructionNotice.Opacity = 1;
        ConstructionNotice.TranslationY = 0;
    }

    private void PlayGoldAnimation()
    {
        this.AbortAnimation("GoldGain");
        this.Animate("GoldGain", new Animation(progress =>
            GoldBadge.Scale = 1 + 0.18 * Math.Sin(Math.PI * progress)), length: 420);
    }

    private void PlayConstructionAnimation()
    {
        this.AbortAnimation("Construction");
        ConstructionNotice.Opacity = 0.25;
        ConstructionNotice.TranslationY = 10;
        this.Animate("Construction", new Animation(progress =>
        {
            ConstructionNotice.Opacity = 0.25 + 0.75 * progress;
            ConstructionNotice.TranslationY = 10 * (1 - progress);
        }), length: 460, easing: Easing.CubicOut);
    }

    private Color ThemeColor(string key) => (Color)Resources[key];

    private Label TextLabel(string text, bool bold = false, bool muted = false, Color? color = null) => new()
    {
        Text = text,
        TextColor = color ?? ThemeColor(muted ? "Muted" : "Ink"),
        FontAttributes = bold ? FontAttributes.Bold : FontAttributes.None
    };

    private Border CharacterCard(CharacterDto role)
    {
        Color accent = ThemeColor("Accent");
        var title = TextLabel(role.Name, bold: true);
        title.FontSize = 17;
        var order = TextLabel(role.Id.ToString(), bold: true, color: accent);
        order.VerticalOptions = LayoutOptions.Center;
        order.FontSize = 24;
        SemanticProperties.SetDescription(order, $"Порядок хода {role.Id}");

        var info = new VerticalStackLayout { Spacing = 4 };
        info.Children.Add(title);
        if (!string.IsNullOrEmpty(role.Image))
            info.Children.Add(new Image { Source = role.Image, HeightRequest = 140, Aspect = Aspect.AspectFit, HorizontalOptions = LayoutOptions.Start });
        info.Children.Add(TextLabel(role.Description, muted: true));

        var select = ActionButton("Выбрать", Message.Create(MessageType.SelectCharacter, new SelectedCharacterDto(role.Id)));
        select.Margin = new Thickness(0);
        select.VerticalOptions = LayoutOptions.Center;
        SemanticProperties.SetDescription(select, $"Выбрать персонажа {role.Name}");

        var layout = new Grid { ColumnSpacing = 12 };
        layout.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
        layout.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
        layout.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
        layout.Add(order);
        layout.Add(info, 1);
        layout.Add(select, 2);
        return CardFrame(layout, accent);
    }

    private Border DistrictCard(DistrictDto district, Message? select = null)
    {
        Color accent = Color.FromArgb(district.Type switch
        {
            "Дворянский" => "#F4CC67",
            "Торговый" => "#8BD3AB",
            "Церковный" => "#9EBFFF",
            "Воинский" => "#F2A5A8",
            "Бонусный" => "#C2A0F0",
            _ => "#FFD18A"
        });

        var info = new VerticalStackLayout { Spacing = 4 };
        if (!string.IsNullOrEmpty(district.Image))
            info.Children.Add(new Image { Source = district.Image, HeightRequest = 150, WidthRequest = 105, Aspect = Aspect.AspectFit });
        info.Children.Add(TextLabel(district.Type, color: accent));
        var title = TextLabel(district.Name, bold: true);
        title.FontSize = 17;
        info.Children.Add(title);
        info.Children.Add(TextLabel($"Цена постройки {district.Cost}", muted: true));

        if (select != null)
        {
            var button = ActionButton("Оставить", select);
            button.Margin = new Thickness(0, 4, 0, 0);
            SemanticProperties.SetDescription(button, $"Оставить квартал {district.Name}");
            info.Children.Add(button);
        }

        var card = CardFrame(info, accent);
        card.MinimumWidthRequest = 132;
        card.Margin = new Thickness(0, 0, 8, 8);
        return card;
    }

    private static Border CardFrame(View content, Color accent) => new()
    {
        Content = content,
        Padding = new Thickness(12, 10),
        BackgroundColor = Color.FromArgb("#263344"),
        Stroke = new SolidColorBrush(accent),
        StrokeThickness = 1,
        StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 8 }
    };

    private static FlexLayout NewActionRow() => new() { Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap };

    private void AddActions(string heading, FlexLayout row)
    {
        if (row.Children.Count == 0)
            return;
        Actions.Children.Add(TextLabel(heading, bold: true));
        Actions.Children.Add(row);
    }

    private Button ActionButton(string caption, Message message, bool secondary = false)
    {
        var button = new Button
        {
            Text = caption,
            Style = (Style)Resources[secondary ? "SecondaryAction" : "Action"],
            Margin = new Thickness(0, 0, 8, 4)
        };
        button.Clicked += async (_, _) => await SendActionAsync(message);
        return button;
    }

    private void ShowError(string? error)
    {
        ErrorLabel.Text = error;
        ErrorPanel.IsVisible = !string.IsNullOrWhiteSpace(error);
    }

    private async void StartClicked(object sender, EventArgs e) =>
        await SendActionAsync(Message.Create(MessageType.StartGame));

    private async Task SendActionAsync(Message message)
    {
        if (pending)
            return;
        pending = true;
        ShowError(null);
        StartButton.IsEnabled = false;
        ActionPanel.IsEnabled = false;
        ResultsPanel.IsEnabled = false;

        try
        {
            await client.SendAsync(message);
        }
        catch (Exception ex)
        {
            pending = false;
            if (!leaving)
                ShowError(ex.Message);
            RefreshActions();
        }
    }
}

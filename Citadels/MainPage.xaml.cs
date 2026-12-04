using System.Collections.ObjectModel;
using Citadels.Services;

namespace Citadels;

public partial class MainPage : ContentPage
{
    private readonly TcpChatClient _client = new();

    public ObservableCollection<string> Messages { get; }
        = new();

    public MainPage()
    {
        InitializeComponent();

        MessagesCollectionView.ItemsSource = Messages;

        _client.MessageReceived += OnMessageReceived;
    }

    private async void ConnectButton_Clicked(
        object sender,
        EventArgs e)
    {
        string userName =
            UserNameEntry.Text?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(userName))
        {
            await DisplayAlert(
                "Ошибка",
                "Введите имя пользователя",
                "ОК");

            return;
        }

        try
        {
            await _client.ConnectAsync(
                "127.0.0.1",
                8888,
                userName);

            UserNameLabel.Text =
                $"Пользователь: {userName}";

            LoginLayout.IsVisible = false;
            ChatLayout.IsVisible = true;
        }
        catch (Exception ex)
        {
            await DisplayAlert(
                "Ошибка подключения",
                ex.Message,
                "ОК");
        }
    }

    private async void SendButton_Clicked(
        object sender,
        EventArgs e)
    {
        string message =
            MessageEntry.Text?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(message))
        {
            return;
        }

        try
        {
            await _client.SendMessageAsync(message);

            MessageEntry.Text = string.Empty;
        }
        catch (Exception ex)
        {
            await DisplayAlert(
                "Ошибка отправки",
                ex.Message,
                "ОК");
        }
    }

    private void OnMessageReceived(string message)
    {
        MainThread.BeginInvokeOnMainThread(() =>
        {
            Messages.Add(message);
        });
    }
}
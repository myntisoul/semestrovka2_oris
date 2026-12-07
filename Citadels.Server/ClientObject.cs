using Citadels.Server.Models;
using Citadels.Shared.DTOs;
using Citadels.Shared.Protocol;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace Citadels.Server
{
    public class ClientObject
    {
        protected internal string Id { get; } = Guid.NewGuid().ToString();
        protected internal MessageTransport Transport { get; }
        public Player? Player { get; private set; }

        TcpClient client;
        ServerObject server; // объект сервера

        public ClientObject(TcpClient tcpClient, ServerObject serverObject)
        {
            client = tcpClient;
            server = serverObject;
            // получаем NetworkStream для взаимодействия с сервером
            var stream = client.GetStream();
            Transport = new MessageTransport(stream);
        }

        public async Task ProcessAsync()
        {
            try
            {
                // Первое сообщение от клиента — JoinGame
                Message? message = await Transport.ReceiveAsync();

                if (message == null)
                    return;

                if (message.Type != MessageType.JoinGame)
                {
                    await SendErrorAsync(
                        "Сначала необходимо войти в игру");

                    return;
                }

                var data = message.GetPayload<JoinGameDto>();

                if (data == null ||
                    string.IsNullOrWhiteSpace(data.Nickname) ||
                    string.IsNullOrWhiteSpace(data.Email))
                {
                    await SendErrorAsync(
                        "Некорректные данные игрока");

                    return;
                }

                Player = new Player
                {
                    Nickname = data.Nickname.Trim(),
                    Email = data.Email.Trim()
                };

                bool joined = await server.JoinAsync(this);

                if (!joined)
                    return;

                // Получение дальнейших сообщений
                while (true)
                {
                    message = await Transport.ReceiveAsync();

                    if (message == null)
                        break;

                    await HandleMessageAsync(message);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex.Message);
            }
            finally
            {
                Close();
                await server.RemoveConnectionAsync(this);
            }
        }

        private async Task HandleMessageAsync(Message message)
        {
            switch (message.Type)
            {
                // Здесь в дальнейшем будет обработка
                // игровых действий.

                default:
                    await SendErrorAsync(
                        "Данный тип сообщения пока не поддерживается");
                    break;
            }
        }
        public async Task SendAsync(Message message)
        {
            using var cts = new CancellationTokenSource(
                TimeSpan.FromSeconds(3));

            await Transport.SendAsync(message, cts.Token);
        }

        public async Task SendErrorAsync(string description)
        {
            var message = Message.Create(
                MessageType.Error,
                new ErrorDto
                {
                    Description = description
                });

            await SendAsync(message);
        }

        public void Close()
        {
            client.Close();
        }
    }
}

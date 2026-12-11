using Citadels.Server;
using Citadels.Shared.Protocol;

int port = GameConnection.DefaultPort;
if (args.Length > 0 && (!int.TryParse(args[0], out port) || port is < 1 or > 65535))
{
    Console.Error.WriteLine("Укажите TCP-порт от 1 до 65535");
    return;
}

using var shutdown = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    shutdown.Cancel();
};
await new ServerObject(port).ListenAsync(shutdown.Token);

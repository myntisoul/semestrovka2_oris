using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;

namespace Citadels.Shared.Protocol;

public sealed class GameConnection : IDisposable
{
    public const int DefaultPort = 8888;
    private readonly TcpClient client;
    private readonly SslStream stream;

    public MessageTransport Transport { get; }

    private GameConnection(TcpClient client, SslStream stream)
    {
        this.client = client;
        this.stream = stream;
        Transport = new MessageTransport(stream);
    }

    public static async Task<GameConnection> ConnectAsync(string host, int port, string? fingerprint,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(fingerprint) && IsLoopbackHost(host))
            fingerprint = ReadLocalFingerprint(port);

        var pin = ParseFingerprint(fingerprint);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(8));

        var client = new TcpClient();
        SslStream? stream = null;
        try
        {
            await client.ConnectAsync(host, port, timeout.Token).ConfigureAwait(false);
            stream = new SslStream(client.GetStream(), leaveInnerStreamOpen: false,
                (_, certificate, _, _) => certificate != null &&
                    CryptographicOperations.FixedTimeEquals(certificate.GetCertHash(HashAlgorithmName.SHA256), pin));

            await stream.AuthenticateAsClientAsync(new SslClientAuthenticationOptions
            {
                TargetHost = host,
                EnabledSslProtocols = SslProtocols.Tls12 | SslProtocols.Tls13
            }, timeout.Token).ConfigureAwait(false);

            return new GameConnection(client, stream);
        }
        catch
        {
            stream?.Dispose();
            client.Dispose();
            throw;
        }
    }

    private static bool IsLoopbackHost(string host) =>
        string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase)
        || (IPAddress.TryParse(host, out var address) && IPAddress.IsLoopback(address));

    private static byte[] ParseFingerprint(string? fingerprint)
    {
        if (string.IsNullOrWhiteSpace(fingerprint))
            throw new InvalidOperationException("Введите отпечаток TLS из окна сервера");

        string hex = fingerprint.Replace(":", "").Replace(" ", "").Trim();
        if (hex.Length == 64 && hex.All(Uri.IsHexDigit))
            return Convert.FromHexString(hex);

        throw new InvalidOperationException("Отпечаток TLS должен содержать 64 шестнадцатеричных символа");
    }

    public static string LocalFingerprintPath(int port)
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(local, "Citadels", $"server-{port}.sha256");
    }

    private static string? ReadLocalFingerprint(int port)
    {
        try
        {
            return File.ReadAllText(LocalFingerprintPath(port));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public void Dispose()
    {
        stream.Dispose();
        client.Dispose();
    }
}

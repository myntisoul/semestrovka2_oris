using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Citadels.Shared.Protocol;

namespace Citadels.Server;

internal static class ServerCertificate
{
    public static X509Certificate2 Create()
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=Citadels Game Server", key,
            HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
        request.CertificateExtensions.Add(new X509KeyUsageExtension(
            X509KeyUsageFlags.DigitalSignature | X509KeyUsageFlags.KeyEncipherment, true));
        request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(
            new OidCollection { new("1.3.6.1.5.5.7.3.1") }, false));

        using var generated = request.CreateSelfSigned(
            DateTimeOffset.UtcNow.AddMinutes(-5), DateTimeOffset.UtcNow.AddDays(1));

        // Schannel needs a private key in a Windows key container during the handshake.
        // Import without PersistKeySet so disposing the certificate also removes the key.
        string password = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
        byte[] pfx = generated.Export(X509ContentType.Pkcs12, password);
        try
        {
            var flags = OperatingSystem.IsWindows()
                ? X509KeyStorageFlags.UserKeySet
                : X509KeyStorageFlags.EphemeralKeySet;
            return new X509Certificate2(pfx, password, flags);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(pfx);
        }
    }

    public static void PublishLocalFingerprint(int port, string fingerprint)
    {
        string path = GameConnection.LocalFingerprintPath(port);
        string temporaryPath = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(temporaryPath, fingerprint);
            File.Move(temporaryPath, path, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Console.WriteLine("Для подключения введите отпечаток TLS вручную.");
        }
        finally
        {
            try
            {
                File.Delete(temporaryPath);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // На возможность подключения влияет основной файл отпечатка.
            }
        }
    }
}

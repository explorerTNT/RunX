using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

namespace RunX.IntegrationTests.Support;

/// <summary>
/// Самоподписанный сертификат сервера для тестов. Создаётся в памяти, файлов не требует.
/// </summary>
internal static class TestCertificates
{
    /// <summary>
    /// Создаёт новый самоподписанный сертификат с закрытым ключом.
    /// </summary>
    /// <remarks>
    /// Сертификат перезагружается из PKCS#12 в памяти: SslStream на macOS не работает
    /// с ключом, созданным напрямую в памяти.
    /// </remarks>
    public static X509Certificate2 Create()
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=runx-test", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var raw = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(30));

        var pfx = raw.Export(X509ContentType.Pfx);
        return X509CertificateLoader.LoadPkcs12(pfx, null, X509KeyStorageFlags.DefaultKeySet);
    }
}

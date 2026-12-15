using System.Security.Cryptography;
using RunX.ConsoleServices.Adapters;
using RunX.ConsoleServices.Ports;

namespace RunX.UnitTests.Support.ConsoleServices;

/// <summary>
/// Ключ подписи токенов для тестов: RSA 2048, синтетический. Ключ генерируется один раз
/// на процесс (генерация медленная), каждый подписывающий получает собственную копию.
/// </summary>
internal static class TestTokenKey
{
    private static readonly Lazy<RSAParameters> Parameters = new(CreateParameters);

    /// <summary>Создаёт подписывающий ключ теста.</summary>
    public static RsaTokenSigner CreateSigner()
    {
        var rsa = RSA.Create();
        rsa.ImportParameters(Parameters.Value);
        return new RsaTokenSigner(rsa);
    }

    /// <summary>Закрытый ключ теста в PKCS#8 PEM.</summary>
    public static string ExportPrivateKeyPem()
    {
        using var rsa = RSA.Create();
        rsa.ImportParameters(Parameters.Value);
        return rsa.ExportPkcs8PrivateKeyPem();
    }

    /// <summary>Читает ключ из источника и возвращает подписывающий ключ RSA; тест освобождает его сам.</summary>
    public static RsaTokenSigner Open(ITokenKeySource source) => Assert.IsType<RsaTokenSigner>(source.GetSigner());

    private static RSAParameters CreateParameters()
    {
        using var rsa = RSA.Create(2048);
        return rsa.ExportParameters(true);
    }
}

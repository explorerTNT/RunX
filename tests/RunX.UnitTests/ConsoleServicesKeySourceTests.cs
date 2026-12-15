using System.Buffers.Text;
using System.Security.Cryptography;
using RunX.ConsoleServices.Adapters;
using RunX.ConsoleServices.Ports;
using RunX.UnitTests.Support.ConsoleServices;

namespace RunX.UnitTests;

/// <summary>
/// Ключ подписи токенов в PEM-файле: создаётся, когда файла нет, читается обратно тем же
/// самым, слабый и повреждённый ключ останавливают запуск. Временный ключ для разработки
/// создаётся заново при каждом запуске.
/// </summary>
public sealed class ConsoleServicesKeySourceTests
{
    [Fact]
    public void GetSigner_CreatesPemFileWhenMissing()
    {
        using var directory = new TemporaryDirectory();
        var path = directory.File(Path.Combine("nested", "rsa.pem"));
        var source = new PemFileTokenKeySource(path);

        using var signer = TestTokenKey.Open(source);

        Assert.True(source.CreatedNewKey);
        var pem = File.ReadAllText(path);
        Assert.StartsWith("-----BEGIN PRIVATE KEY-----", pem, StringComparison.Ordinal);
        Assert.Equal(256, signer.ExportPublicNumbers().Modulus.Length);
    }

    [Fact]
    public void GetSigner_ReadsTheSameKeyBack()
    {
        using var directory = new TemporaryDirectory();
        var path = directory.File("rsa.pem");
        using var first = TestTokenKey.Open(new PemFileTokenKeySource(path));
        var source = new PemFileTokenKeySource(path);

        using var second = TestTokenKey.Open(source);

        Assert.False(source.CreatedNewKey);
        Assert.Equal(first.Kid, second.Kid);
        Assert.Equal(first.ExportPublicNumbers().Modulus.ToArray(), second.ExportPublicNumbers().Modulus.ToArray());

        // То, что подписано первым ключом, проверяется открытыми числами второго.
        var data = "RunX"u8.ToArray();
        var numbers = second.ExportPublicNumbers();
        using var rsa = RSA.Create();
        rsa.ImportParameters(new RSAParameters { Modulus = numbers.Modulus.ToArray(), Exponent = numbers.Exponent.ToArray() });
        Assert.True(rsa.VerifyData(data, first.Sign(data), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1));
    }

    [Fact]
    public void GetSigner_DoesNotRewriteExistingFile()
    {
        using var directory = new TemporaryDirectory();
        var path = directory.File("rsa.pem");
        using var created = TestTokenKey.Open(new PemFileTokenKeySource(path));
        var before = File.ReadAllText(path);
        var writtenAt = File.GetLastWriteTimeUtc(path);

        using var loaded = TestTokenKey.Open(new PemFileTokenKeySource(path));

        Assert.Equal(before, File.ReadAllText(path));
        Assert.Equal(writtenAt, File.GetLastWriteTimeUtc(path));
        Assert.Equal(created.Kid, loaded.Kid);
    }

    [Fact]
    public void GetSigner_RejectsWeakKey()
    {
        using var directory = new TemporaryDirectory();
        var path = directory.File("rsa.pem");
        using (var weak = RSA.Create(1024))
        {
            File.WriteAllText(path, weak.ExportPkcs8PrivateKeyPem());
        }

        var error = Assert.Throws<InvalidOperationException>(() => TestTokenKey.Open(new PemFileTokenKeySource(path)));

        Assert.Contains("2048", error.Message, StringComparison.Ordinal);
        Assert.Contains(path, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void GetSigner_RejectsCorruptFile()
    {
        using var directory = new TemporaryDirectory();
        var path = directory.File("rsa.pem");
        File.WriteAllText(path, "not a key");

        Assert.Throws<InvalidOperationException>(() => TestTokenKey.Open(new PemFileTokenKeySource(path)));
    }

    [Fact]
    public void GetSigner_RejectsPublicKeyOnly()
    {
        using var directory = new TemporaryDirectory();
        var path = directory.File("rsa.pem");
        using (var key = RSA.Create(2048))
        {
            File.WriteAllText(path, key.ExportSubjectPublicKeyInfoPem());
        }

        Assert.Throws<InvalidOperationException>(() => TestTokenKey.Open(new PemFileTokenKeySource(path)));
    }

    [Fact]
    public void GetSigner_AcceptsPkcs1Key()
    {
        using var directory = new TemporaryDirectory();
        var path = directory.File("rsa.pem");
        using (var key = RSA.Create(2048))
        {
            File.WriteAllText(path, key.ExportRSAPrivateKeyPem());
        }

        using var signer = TestTokenKey.Open(new PemFileTokenKeySource(path));

        Assert.Equal(256, signer.ExportPublicNumbers().Modulus.Length);
    }

    [Fact]
    public void GetSigner_KidMatchesSignerOfSameKeyMaterial()
    {
        using var directory = new TemporaryDirectory();
        var path = directory.File("rsa.pem");
        File.WriteAllText(path, TestTokenKey.ExportPrivateKeyPem());
        using var reference = TestTokenKey.CreateSigner();

        using var signer = TestTokenKey.Open(new PemFileTokenKeySource(path));

        // Идентификатор выводится из ключа, а не из файла или момента запуска.
        Assert.Equal(reference.Kid, signer.Kid);
    }

    [Fact]
    public void EphemeralTokenKeySource_CreatesNewKeyEveryTime()
    {
        using var first = TestTokenKey.Open(new EphemeralTokenKeySource());
        using var second = TestTokenKey.Open(new EphemeralTokenKeySource());

        Assert.NotEqual(first.Kid, second.Kid);
        Assert.True(new EphemeralTokenKeySource().CreatedNewKey);
    }

    [Fact]
    public void RsaTokenSigner_KidIsStableForKeyAndDiffersForOtherKey()
    {
        using var same = TestTokenKey.CreateSigner();
        using var copy = TestTokenKey.CreateSigner();
        using var other = TestTokenKey.Open(new EphemeralTokenKeySource());

        Assert.Equal(same.Kid, copy.Kid);
        Assert.NotEqual(same.Kid, other.Kid);
        Assert.Equal("AQAB", Base64Url.EncodeToString(same.ExportPublicNumbers().Exponent.Span));
    }

    [Fact]
    public void OnUnix_KeyFileIsReadableOnlyByOwner()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        using var directory = new TemporaryDirectory();

        using (TestTokenKey.Open(new PemFileTokenKeySource(directory.File("rsa.pem"))))
        {
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(directory.File("rsa.pem")));
        }
    }

    [Fact]
    public void Constructor_RejectsMissingArguments()
    {
        Assert.Throws<ArgumentNullException>(() => new RsaTokenSigner(null!));
        Assert.Throws<ArgumentException>(() => new PemFileTokenKeySource(" "));
    }
}

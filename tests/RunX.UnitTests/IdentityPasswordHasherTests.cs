using RunX.Identity.Adapters;
using RunX.Identity.Domain;

namespace RunX.UnitTests;

/// <summary>
/// Хеш пароля: формат PHC, параметры читаются из строки, проверка берёт параметры из строки,
/// испорченная строка не разбирается и не проверяется, ToString не раскрывает хеш.
/// </summary>
public class IdentityPasswordHasherTests
{
    private const string Password = "correct-horse-battery";
    private const int FastIterations = IdentityOptions.MinPasswordIterations;

    [Fact]
    public async Task Hash_ProducesPhcStringWithParameters()
    {
        var hasher = new Pbkdf2PasswordHasher(new IdentityOptions { PasswordIterations = FastIterations });

        var hash = await hasher.HashAsync(Password, CancellationToken.None);

        var text = hash.ToPhcString();
        Assert.StartsWith("$pbkdf2-sha256$", text);
        var parts = text.Split('$');
        Assert.Equal(5, parts.Length);
        Assert.Equal(string.Empty, parts[0]);
        Assert.Equal("pbkdf2-sha256", parts[1]);
        Assert.Equal($"i={FastIterations}", parts[2]);
        Assert.Equal("pbkdf2-sha256", hash.Algorithm);
        Assert.Equal(FastIterations, hash.Iterations);
        Assert.Equal(16, hash.Salt.Length);
        Assert.Equal(32, hash.Hash.Length);
        Assert.Equal(FastIterations.ToString(), hash.Parameters["i"]);
    }

    [Fact]
    public async Task Verify_AcceptsCorrectPasswordAndRejectsWrong()
    {
        var hasher = new Pbkdf2PasswordHasher(new IdentityOptions { PasswordIterations = FastIterations });
        var hash = await hasher.HashAsync(Password, CancellationToken.None);

        Assert.True(await hasher.VerifyAsync(Password, hash, CancellationToken.None));
        Assert.False(await hasher.VerifyAsync(Password + " ", hash, CancellationToken.None));
        Assert.False(await hasher.VerifyAsync(string.Empty, hash, CancellationToken.None));
    }

    [Fact]
    public async Task Verify_UsesParametersFromHashString()
    {
        var old = new Pbkdf2PasswordHasher(new IdentityOptions { PasswordIterations = FastIterations });
        var current = new Pbkdf2PasswordHasher(new IdentityOptions { PasswordIterations = FastIterations * 2 });
        var hash = await old.HashAsync(Password, CancellationToken.None);

        // Число итераций повышено после создания хеша: проверка берёт его из строки.
        Assert.True(await current.VerifyAsync(Password, hash, CancellationToken.None));
        Assert.False(await current.VerifyAsync("wrong-password-1", hash, CancellationToken.None));
        Assert.True(await current.IsOutdatedAsync(hash, CancellationToken.None));
        Assert.False(await old.IsOutdatedAsync(hash, CancellationToken.None));
    }

    [Fact]
    public async Task IsOutdated_FalseWhenHashIsNotWeakerThanCurrent()
    {
        var strong = new Pbkdf2PasswordHasher(new IdentityOptions { PasswordIterations = FastIterations * 2 });
        var weak = new Pbkdf2PasswordHasher(new IdentityOptions { PasswordIterations = FastIterations });
        var hash = await strong.HashAsync(Password, CancellationToken.None);

        Assert.False(await weak.IsOutdatedAsync(hash, CancellationToken.None));
        Assert.False(await strong.IsOutdatedAsync(hash, CancellationToken.None));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("pbkdf2")]
    [InlineData("$pbkdf2-sha256")]
    [InlineData("$pbkdf2-sha256$")]
    [InlineData("$pbkdf2-sha256$i=10")]
    [InlineData("$pbkdf2-sha256$i=10$c2FsdA")]
    [InlineData("$pbkdf2-sha256$i=10$c2FsdA$aGFzaA$")]
    [InlineData("$PBKDF2-SHA256$i=10$c2FsdA$aGFzaA")]
    [InlineData("$pbkdf2-sha256$$c2FsdA$aGFzaA")]
    [InlineData("$pbkdf2-sha256$i=10,i=20$c2FsdA$aGFzaA")]
    [InlineData("$pbkdf2-sha256$i$c2FsdA$aGFzaA")]
    [InlineData("$pbkdf2-sha256$=10$c2FsdA$aGFzaA")]
    [InlineData("$pbkdf2-sha256$i=10$c2FsdB$aGFzaA")]
    [InlineData("$pbkdf2-sha256$i=10$c2FsdA$aGFzaB")]
    [InlineData("$pbkdf2-sha256$i=10$c2Fs=A$aGFzaA")]
    [InlineData(" $pbkdf2-sha256$i=10$c2FsdA$aGFzaA")]
    public void Parse_RejectsMalformedStrings(string? value)
    {
        Assert.False(PasswordHash.TryParse(value, out var hash));
        Assert.Null(hash);
        Assert.Throws<FormatException>(() => PasswordHash.Parse(value!));
    }

    [Fact]
    public void Parse_ReadsWellFormedString()
    {
        var hash = PasswordHash.Parse("$pbkdf2-sha256$i=10$c2FsdA$aGFzaA");

        Assert.Equal("pbkdf2-sha256", hash.Algorithm);
        Assert.Equal(10, hash.Iterations);
        Assert.Equal("salt", System.Text.Encoding.UTF8.GetString(hash.Salt.Span));
        Assert.Equal("hash", System.Text.Encoding.UTF8.GetString(hash.Hash.Span));
        Assert.Equal("$pbkdf2-sha256$i=10$c2FsdA$aGFzaA", hash.ToPhcString());
    }

    [Fact]
    public void Create_WritesParametersInOrdinalOrder()
    {
        var parameters = new Dictionary<string, string> { ["l"] = "32", ["i"] = "600000" };

        var hash = PasswordHash.Create("pbkdf2-sha256", parameters, new byte[] { 1, 2, 3, 4 }, new byte[] { 5, 6, 7, 8 });

        Assert.Equal("$pbkdf2-sha256$i=600000,l=32$AQIDBA$BQYHCA", hash.ToPhcString());
    }

    [Fact]
    public async Task Verify_UnsupportedAlgorithm_ReturnsFalse()
    {
        var hasher = new Pbkdf2PasswordHasher(new IdentityOptions { PasswordIterations = FastIterations });
        var foreign = PasswordHash.Parse("$argon2id$v=19,m=65536,t=2,p=1$c2FsdA$aGFzaA");

        Assert.False(await hasher.VerifyAsync(Password, foreign, CancellationToken.None));
        Assert.True(await hasher.IsOutdatedAsync(foreign, CancellationToken.None));
    }

    [Fact]
    public async Task Verify_CorruptedIterations_ReturnsFalse()
    {
        var hasher = new Pbkdf2PasswordHasher(new IdentityOptions { PasswordIterations = FastIterations });
        var corrupted = PasswordHash.Parse("$pbkdf2-sha256$i=abc$c2FsdA$aGFzaA");

        Assert.Null(corrupted.Iterations);
        Assert.False(await hasher.VerifyAsync(Password, corrupted, CancellationToken.None));
    }

    [Fact]
    public async Task ToString_DoesNotRevealHash()
    {
        var hasher = new Pbkdf2PasswordHasher(new IdentityOptions { PasswordIterations = FastIterations });
        var hash = await hasher.HashAsync(Password, CancellationToken.None);

        var text = hash.ToString();
        Assert.DoesNotContain(Password, text);
        Assert.DoesNotContain(hash.ToPhcString(), text);
        Assert.Contains("pbkdf2-sha256", text);
    }

    [Fact]
    public void DefaultParameters_MatchSpec()
    {
        var hasher = new Pbkdf2PasswordHasher();

        Assert.Equal(600_000, hasher.Iterations);
        Assert.Equal(16, hasher.SaltLength);
        Assert.Equal(32, hasher.KeyLength);
    }

    [Fact]
    public void Constructor_NullOptions_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new Pbkdf2PasswordHasher(null!));
    }

    [Fact]
    public async Task HashAsync_Cancelled_Throws()
    {
        var hasher = new Pbkdf2PasswordHasher(new IdentityOptions { PasswordIterations = FastIterations });
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => hasher.HashAsync(Password, cancellation.Token).AsTask());
    }
}

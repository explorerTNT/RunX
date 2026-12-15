using RunX.Admin.Adapters.Security;
using RunX.Admin.Ports;

namespace RunX.AdminTests;

/// <summary>
/// Проверки хеширования пароля администратора: формат записи, случайная соль, проверка
/// за постоянное время и отказ от слабых хешей.
/// </summary>
public sealed class PasswordHasherTests
{
    private const string Password = "correct-horse-battery";

    private readonly IPasswordHasher _hasher = new Pbkdf2PasswordHasher();

    [Fact]
    public void Hash_WritesPbkdf2Sha256WithMinimumIterationsAndSalt()
    {
        var encoded = _hasher.Hash(Password);

        var parts = encoded.Split('$');
        Assert.Equal(4, parts.Length);
        Assert.Equal(Pbkdf2PasswordHasher.Algorithm, parts[0]);
        Assert.Equal(Pbkdf2PasswordHasher.DefaultIterations, int.Parse(parts[1], System.Globalization.CultureInfo.InvariantCulture));
        Assert.True(Convert.FromBase64String(parts[2]).Length >= 16);
        Assert.Equal(Pbkdf2PasswordHasher.HashSize, Convert.FromBase64String(parts[3]).Length);
    }

    [Fact]
    public void Hash_UsesFreshRandomSalt()
    {
        var first = _hasher.Hash(Password);
        var second = _hasher.Hash(Password);

        Assert.NotEqual(first, second);
        Assert.NotEqual(first.Split('$')[2], second.Split('$')[2]);
    }

    [Fact]
    public void Verify_AcceptsCorrectPasswordAndRejectsWrong()
    {
        var encoded = _hasher.Hash(Password);

        Assert.True(_hasher.Verify(encoded, Password));
        Assert.False(_hasher.Verify(encoded, Password + "x"));
        Assert.False(_hasher.Verify(encoded, string.Empty));
    }

    [Fact]
    public void Verify_RejectsMalformedHashWithoutThrowing()
    {
        Assert.False(_hasher.Verify(string.Empty, Password));
        Assert.False(_hasher.Verify("not-a-hash", Password));
        Assert.False(_hasher.Verify("bcrypt$210000$AAAA$AAAA", Password));
        Assert.False(_hasher.Verify("pbkdf2-sha256$abc$AAAA$AAAA", Password));
        Assert.False(_hasher.Verify("pbkdf2-sha256$210000$%%%not-base64%%%$AAAA", Password));
        Assert.False(_hasher.Verify("pbkdf2-sha256$210000$AAAA", Password));
    }

    [Fact]
    public void Verify_RejectsHashBelowMinimumIterations()
    {
        var encoded = _hasher.Hash(Password);
        var weakened = encoded.Replace("$" + Pbkdf2PasswordHasher.DefaultIterations + "$", "$1000$", StringComparison.Ordinal);

        Assert.False(_hasher.Verify(weakened, Password));
        Assert.False(_hasher.IsValid(weakened));
    }

    [Fact]
    public void Constructor_RejectsIterationsBelowMinimum()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Pbkdf2PasswordHasher(Pbkdf2PasswordHasher.MinIterations - 1));
    }

    [Fact]
    public void Constructor_AllowsStrongerIterations()
    {
        var hasher = new Pbkdf2PasswordHasher(Pbkdf2PasswordHasher.MinIterations + 1_000);
        var encoded = hasher.Hash(Password);

        Assert.Contains("$211000$", encoded, StringComparison.Ordinal);
        Assert.True(hasher.Verify(encoded, Password));
        Assert.True(_hasher.Verify(encoded, Password));
    }

    [Fact]
    public void VerifyUnknown_AlwaysReturnsFalseButDoesTheWork()
    {
        Assert.False(_hasher.VerifyUnknown(Password));
        Assert.False(_hasher.VerifyUnknown("runx-admin-unknown-user"));
        Assert.False(_hasher.VerifyUnknown(string.Empty));
    }

    [Fact]
    public void IsValid_ReportsWhetherHashIsUsable()
    {
        Assert.True(_hasher.IsValid(_hasher.Hash(Password)));
        Assert.False(_hasher.IsValid(string.Empty));
        Assert.False(_hasher.IsValid("pbkdf2-sha256$210000$AAAA"));
    }
}

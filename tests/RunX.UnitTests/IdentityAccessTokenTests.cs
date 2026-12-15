using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using RunX.Identity.Adapters;
using RunX.Identity.Domain;

namespace RunX.UnitTests;

/// <summary>
/// Токен доступа: 32 случайных байта в base64url с префиксом вида сессии, две выдачи подряд
/// различны, ToString не раскрывает секрет, хеш токена детерминирован.
/// </summary>
public class IdentityAccessTokenTests
{
    // 42 и 43 символа «A»: 43 символа base64url кодируют 32 нулевых байта.
    private const string SecretA42 = "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA";
    private const string SecretA = SecretA42 + "A";

    [Theory]
    [InlineData(SessionKind.User, "u.")]
    [InlineData(SessionKind.Device, "d.")]
    public void FromSecret_ProducesBase64urlWithKindPrefix(SessionKind kind, string prefix)
    {
        var token = AccessToken.FromSecret(kind, RandomNumberGenerator.GetBytes(AccessToken.SecretSize));

        Assert.Equal(AccessToken.Length, token.Value.Length);
        Assert.Equal(prefix, token.Value[..2]);
        Assert.Equal(43, token.Value.Length - 2);
        Assert.All(token.Value[2..], character => Assert.True(char.IsAsciiLetterOrDigit(character) || character is '_' or '-'));
        Assert.DoesNotContain("=", token.Value);
        Assert.Equal(kind, token.Kind);
    }

    [Fact]
    public void FromSecret_TwoConsecutiveSecretsDiffer()
    {
        var secrets = new RandomSecretGenerator();

        var first = AccessToken.FromSecret(SessionKind.User, secrets.NextBytes(AccessToken.SecretSize));
        var second = AccessToken.FromSecret(SessionKind.User, secrets.NextBytes(AccessToken.SecretSize));

        Assert.NotEqual(first, second);
        Assert.NotEqual(first.Value, second.Value);
    }

    [Fact]
    public void FromSecret_EncodesSecretWithoutPadding()
    {
        var secret = Enumerable.Range(0, AccessToken.SecretSize).Select(value => (byte)value).ToArray();

        var token = AccessToken.FromSecret(SessionKind.Device, secret);

        Assert.Equal("d." + Base64Url.EncodeToString(secret), token.Value);
        Assert.Equal(secret, Base64Url.DecodeFromChars(token.Value.AsSpan(2)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(16)]
    [InlineData(33)]
    public void FromSecret_WrongSize_Throws(int length)
    {
        Assert.Throws<ArgumentException>(() => AccessToken.FromSecret(SessionKind.User, new byte[length]));
    }

    [Theory]
    [InlineData(SessionKind.User)]
    [InlineData(SessionKind.Device)]
    public void TryParse_RoundTripsToken(SessionKind kind)
    {
        var token = AccessToken.FromSecret(kind, RandomNumberGenerator.GetBytes(AccessToken.SecretSize));

        Assert.True(AccessToken.TryParse(token.Value, out var parsed));
        Assert.Equal(token, parsed);
        Assert.Equal(kind, parsed!.Kind);
        Assert.Equal(token.Value, AccessToken.Parse(token.Value).Value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("u")]
    [InlineData("u.")]
    [InlineData("u." + SecretA + "A")]
    [InlineData("u." + SecretA42)]
    [InlineData("x." + SecretA)]
    [InlineData("u-" + SecretA)]
    [InlineData("u." + SecretA42 + "B")]
    [InlineData("u." + SecretA42 + "+")]
    [InlineData("u." + SecretA42 + "=")]
    public void TryParse_RejectsMalformedTokens(string? value)
    {
        Assert.False(AccessToken.TryParse(value, out var token));
        Assert.Null(token);
        Assert.Throws<FormatException>(() => AccessToken.Parse(value!));
    }

    [Fact]
    public void TryParse_AcceptsCanonicalZeroSecret()
    {
        Assert.True(AccessToken.TryParse("u." + SecretA, out var token));
        Assert.Equal(SessionKind.User, token!.Kind);
    }

    [Fact]
    public void ToString_DoesNotRevealSecret()
    {
        var token = AccessToken.FromSecret(SessionKind.User, RandomNumberGenerator.GetBytes(AccessToken.SecretSize));

        var text = token.ToString();
        Assert.DoesNotContain(token.Value, text);
        Assert.DoesNotContain(token.Value[2..], text);
        Assert.Contains("User", text);
    }

    [Fact]
    public async Task TokenHash_IsDeterministicAndMatchesSha256()
    {
        var hasher = new Sha256TokenHasher();
        var token = AccessToken.FromSecret(SessionKind.User, RandomNumberGenerator.GetBytes(AccessToken.SecretSize));

        var first = await hasher.HashAsync(token, CancellationToken.None);
        var second = await hasher.HashAsync(AccessToken.Parse(token.Value), CancellationToken.None);

        Assert.Equal(first, second);
        Assert.Equal(64, first.Length);
        Assert.All(first, character => Assert.True(char.IsAsciiHexDigit(character) && !char.IsUpper(character)));
        var expected = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token.Value))).ToLowerInvariant();
        Assert.Equal(expected, first);
    }

    [Fact]
    public async Task TokenHash_DiffersForDifferentTokens()
    {
        var secrets = new RandomSecretGenerator();
        var hasher = new Sha256TokenHasher();
        var first = AccessToken.FromSecret(SessionKind.User, secrets.NextBytes(AccessToken.SecretSize));
        var second = AccessToken.FromSecret(SessionKind.Device, secrets.NextBytes(AccessToken.SecretSize));

        Assert.NotEqual(await hasher.HashAsync(first, CancellationToken.None), await hasher.HashAsync(second, CancellationToken.None));
    }

    [Fact]
    public async Task TokenHash_DoesNotContainToken()
    {
        var hasher = new Sha256TokenHasher();
        var token = AccessToken.FromSecret(SessionKind.User, RandomNumberGenerator.GetBytes(AccessToken.SecretSize));

        var hash = await hasher.HashAsync(token, CancellationToken.None);

        Assert.DoesNotContain(token.Value, hash);
        Assert.DoesNotContain(token.Value[2..], hash);
    }

    [Fact]
    public async Task TokenHash_NullToken_Throws()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(() => new Sha256TokenHasher().HashAsync(null!, CancellationToken.None).AsTask());
    }
}

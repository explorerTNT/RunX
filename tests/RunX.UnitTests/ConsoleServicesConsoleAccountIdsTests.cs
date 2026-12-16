using System.Buffers.Text;
using System.Text.Json;
using RunX.ConsoleServices.Adapters;
using RunX.ConsoleServices.Domain;
using RunX.Identity.Domain;
using RunX.UnitTests.Support.ConsoleServices;

namespace RunX.UnitTests;

/// <summary>
/// Идентификаторы аккаунта RunX для консоли выводятся детерминированно из внутреннего
/// идентификатора: 16 шестнадцатеричных цифр, разные для сервера аккаунтов и сервера
/// аккаунтов консоли, код друга из 12 цифр. По ним нельзя восстановить внутренний
/// идентификатор. Разбор полезной нагрузки токена Accounts проверяет согласованность.
/// </summary>
public sealed class ConsoleServicesConsoleAccountIdsTests
{
    private static readonly SystemConsoleDigest Digest = new();

    [Fact]
    public void ConsoleIds_AreDeterministicHexOf16Digits()
    {
        var id = new AccountId(0x0123_4567_89AB_CDEF);

        var nintendo = ConsoleAccountIds.NintendoAccountId(id, Digest);
        var baas = ConsoleAccountIds.BaasUserId(id, Digest);

        Assert.Equal(16, nintendo.Length);
        Assert.Equal(16, baas.Length);
        Assert.Matches("^[0-9a-f]{16}$", nintendo);
        Assert.Matches("^[0-9a-f]{16}$", baas);
        Assert.Equal(nintendo, ConsoleAccountIds.NintendoAccountId(id, Digest));
        Assert.Equal(baas, ConsoleAccountIds.BaasUserId(id, Digest));
        Assert.NotEqual(nintendo, baas);
        Assert.NotEqual(nintendo, ConsoleAccountIds.NintendoAccountId(new AccountId(id.Value + 1), Digest));
        Assert.NotEqual(id.Value.ToString("x16"), nintendo);
    }

    [Fact]
    public void FriendCode_HasTwelveDigits()
    {
        var code = ConsoleAccountIds.FriendCode(new AccountId(42), Digest);

        Assert.Matches("^[0-9]{12}$", code);
        Assert.Equal(code, ConsoleAccountIds.FriendCode(new AccountId(42), Digest));
        Assert.NotEqual(code, ConsoleAccountIds.FriendCode(new AccountId(43), Digest));
    }

    [Fact]
    public void ConsoleIds_RejectUnsetAccount()
    {
        Assert.Throws<ArgumentException>(() => ConsoleAccountIds.NintendoAccountId(AccountId.None, Digest));
        Assert.Throws<ArgumentException>(() => ConsoleAccountIds.BaasUserId(AccountId.None, Digest));
    }

    [Theory]
    [InlineData("0123456789abcdef", true)]
    [InlineData("ABCDEF0123456789", true)]
    [InlineData("0123456789abcde", false)]
    [InlineData("0123456789abcdef0", false)]
    [InlineData(" Nintendo", false)]
    [InlineData("", false)]
    public void IsConsoleId_ChecksShape(string value, bool expected) =>
        Assert.Equal(expected, ConsoleAccountIds.IsConsoleId(value));

    [Fact]
    public void TokenIdentifier_DerivesStableUuidPerLabel()
    {
        var digest = new SystemConsoleDigest();

        var baas = TokenIdentifier.Derive(digest, "key", "baas");
        var accounts = TokenIdentifier.Derive(digest, "key", "accounts");

        Assert.Equal(baas, TokenIdentifier.Derive(digest, "key", "baas"));
        Assert.NotEqual(baas, accounts);
        Assert.NotEqual(baas, TokenIdentifier.Derive(digest, "other-key", "baas"));
        Assert.Matches("^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$", baas);
    }

    [Fact]
    public void Subject_FromPayloadReadsAccountAndChecksConsoleId()
    {
        var id = new AccountId(77);
        var nintendoId = ConsoleAccountIds.NintendoAccountId(id, Digest);
        var payload = JsonSerializer.SerializeToElement(new Dictionary<string, object>
        {
            ["sub"] = nintendoId,
            ["aud"] = "6ffd70c434d303c8",
            ["nonce"] = "n-1",
            ["runx:aid"] = id.Value.ToString("x16"),
        });

        var subject = AccountTokenSubject.FromPayload(payload);

        Assert.Equal(id, subject.AccountId);
        Assert.Equal(nintendoId, subject.NintendoAccountId);
        Assert.Equal("6ffd70c434d303c8", subject.ClientId);
        Assert.Equal("n-1", subject.Nonce);

        Assert.Throws<FormatException>(() => AccountTokenSubject.FromPayload(JsonDocument.Parse("{}").RootElement));
        Assert.Throws<FormatException>(() => AccountTokenSubject.FromPayload(JsonDocument.Parse("[]").RootElement));
    }

    [Fact]
    public void Reader_ReadsOwnTokensAndRejectsTamperedOnes()
    {
        var id = new AccountId(77);
        using var context = ConsoleAccountsTestContext.Create();
        var subject = context.SubjectFor(id);

        Assert.Equal(id, context.Reader.ReadUnverified(context.TokenIssuer.IssueAccessToken(subject).Token).AccountId);
        Assert.Equal(id, context.Reader.ReadVerified(context.TokenIssuer.IssueRefreshToken(subject).Token, AccountTokenIssuer.RefreshTokenType).AccountId);
        Assert.Equal(id, context.Reader.ReadVerified(context.TokenIssuer.IssueSessionToken(subject).Token, AccountTokenIssuer.SessionTokenType).AccountId);
        Assert.Throws<FormatException>(() => context.Reader.ReadVerified("not-a-token", AccountTokenIssuer.RefreshTokenType));
        Assert.Throws<FormatException>(() => context.Reader.ReadVerified("a.b.c", AccountTokenIssuer.RefreshTokenType));

        // Полезная нагрузка с внутренним идентификатором, у которого не тот идентификатор консоли, не читается даже без проверки подписи.
        var forged = context.Writer.Write(AccountTokenIssuer.KeysUrl, context.Keys.AccountsKid, new Dictionary<string, object>
        {
            ["sub"] = "0000000000000000",
            ["aud"] = "6ffd70c434d303c8",
            ["runx:aid"] = id.Value.ToString("x16"),
        });
        Assert.Throws<FormatException>(() => context.Reader.ReadUnverified(forged.Compact));
        Assert.Throws<FormatException>(() => context.Reader.ReadVerified(forged.Compact, AccountTokenIssuer.TokenType));
    }
}

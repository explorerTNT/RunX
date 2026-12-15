using RunX.Identity.Domain;
using RunX.Identity.Ports;
using static RunX.SecurityTests.IdentitySecurityTestSupport;

namespace RunX.SecurityTests;

/// <summary>
/// Аудит и диагностика не получают секретов: событие аудита не имеет свободных текстовых полей,
/// ни одно событие не содержит паролей, токенов и их хешей, а ToString объектов с секретами
/// секрет не раскрывает.
/// </summary>
public class IdentityAuditSecurityTests
{
    [Fact]
    public void AuditEvent_HasNoFreeTextFields()
    {
        var stringProperties = typeof(IdentityAuditEvent).GetProperties()
            .Where(property => property.PropertyType == typeof(string))
            .ToList();

        Assert.Empty(stringProperties);
    }

    [Fact]
    public async Task Audit_NeverReceivesPasswordsOrTokens()
    {
        var stack = Create();
        var account = await RegisterAsync(stack, "Player", Password);
        var original = await stack.Store.FindByAccountIdAsync(account.Id, CancellationToken.None);
        var token = await SignInAsync(stack, "Player", Password);
        var tokenHash = stack.Store.Sessions[0].TokenHash;

        // Все сценарии, которые пишут в аудит: успехи и отказы.
        await stack.Services.SignIn.SignInAsync("Player", OtherPassword, CancellationToken.None);
        await stack.Services.SignIn.SignInAsync("Nobody", OtherPassword, CancellationToken.None);
        await stack.Services.TokenValidator.ValidateAsync("garbage", CancellationToken.None);
        await stack.Services.TokenValidator.ValidateAsync(token, CancellationToken.None);
        await stack.Services.SessionRevocation.RevokeAsync(account.Id, 424242, CancellationToken.None);
        await stack.Services.SessionRevocation.RevokeAsync(account.Id, stack.Store.Sessions[0].Id, CancellationToken.None);
        await stack.Services.TokenValidator.ValidateAsync(token, CancellationToken.None);
        await stack.Services.SessionRevocation.RevokeAllAsync(account.Id, CancellationToken.None);
        await stack.Services.PasswordChange.ChangeAsync(account.Id, "definitely-wrong-1", OtherPassword, CancellationToken.None);
        await stack.Services.PasswordChange.ChangeAsync(account.Id, Password, Password, CancellationToken.None);
        await stack.Services.PasswordChange.ChangeAsync(account.Id, Password, OtherPassword, CancellationToken.None);
        var changed = await stack.Store.FindByAccountIdAsync(account.Id, CancellationToken.None);
        await stack.Services.AccountStatus.DisableAsync(account.Id, CancellationToken.None);
        await stack.Services.AccountStatus.EnableAsync(account.Id, CancellationToken.None);
        await stack.Services.AccountStatus.DeleteAsync(account.Id, CancellationToken.None);

        var secrets = new[]
        {
            Password,
            OtherPassword,
            token,
            token[2..],
            tokenHash,
            original!.Hash.ToPhcString(),
            changed!.Hash.ToPhcString(),
            Convert.ToBase64String(original.Hash.Salt.ToArray()),
            Convert.ToBase64String(original.Hash.Hash.ToArray()),
            Convert.ToBase64String(changed.Hash.Hash.ToArray()),
        };

        var events = stack.Audit.Events;
        Assert.NotEmpty(events);
        foreach (var kind in new[]
                 {
                     IdentityAuditKind.Registered, IdentityAuditKind.SignInSucceeded, IdentityAuditKind.SignInFailed,
                     IdentityAuditKind.TokenRejected, IdentityAuditKind.SessionRevoked, IdentityAuditKind.SessionsRevoked,
                     IdentityAuditKind.PasswordChanged, IdentityAuditKind.PasswordChangeFailed, IdentityAuditKind.AccountStatusChanged,
                 })
        {
            Assert.Contains(events, audit => audit.Kind == kind);
        }

        foreach (var audit in events)
        {
            AssertNoSecrets(audit.ToString(), secrets, audit.Kind);
            foreach (var property in typeof(IdentityAuditEvent).GetProperties())
            {
                var value = property.GetValue(audit)?.ToString() ?? string.Empty;
                AssertNoSecrets(value, secrets, audit.Kind);
            }
        }
    }

    [Fact]
    public async Task ToString_OfObjectsHoldingSecrets_DoesNotRevealThem()
    {
        var stack = Create();
        var account = await RegisterAsync(stack, "Player", Password);
        var credential = await stack.Store.FindByAccountIdAsync(account.Id, CancellationToken.None);

        var signIn = await stack.Services.SignIn.SignInAsync("Player", Password, CancellationToken.None);
        var token = signIn.Value.Session.Token;
        var session = signIn.Value.Session.Session;
        var validated = await stack.Services.TokenValidator.ValidateAsync(token.Value, CancellationToken.None);
        var secrets = new[]
        {
            Password, token.Value, token.Value[2..], session.TokenHash,
            credential!.Hash.ToPhcString(), Convert.ToBase64String(credential.Hash.Salt.ToArray()),
        };

        var texts = new[]
        {
            token.ToString(), session.ToString(), credential.ToString(), credential.Hash.ToString(),
            signIn.Value.Session.ToString(), signIn.Value.ToString(), validated.Value.ToString(),
            $"{token}", $"{session}", $"{credential}",
        };

        Assert.All(texts, text => AssertNoSecrets(text, secrets, "ToString"));
    }

    [Fact]
    public async Task FailedSignIn_AuditCarriesReasonButNoPassword()
    {
        var stack = Create();
        var account = await RegisterAsync(stack, "Player", Password);

        await stack.Services.SignIn.SignInAsync("Player", OtherPassword, CancellationToken.None);
        await stack.Services.SignIn.SignInAsync("Nobody", OtherPassword, CancellationToken.None);

        var failures = stack.Audit.Events.Where(audit => audit.Kind == IdentityAuditKind.SignInFailed).ToList();
        Assert.Equal(2, failures.Count);
        Assert.All(failures, audit => Assert.Equal(IdentityError.InvalidCredentials, audit.Error));
        Assert.Equal(account.Id, failures[0].AccountId);
        Assert.Null(failures[1].AccountId);
        Assert.DoesNotContain(OtherPassword, failures[0].ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(OtherPassword, failures[1].ToString(), StringComparison.Ordinal);
    }

    private static void AssertNoSecrets(string text, string[] secrets, object context)
    {
        foreach (var secret in secrets)
        {
            Assert.False(text.Contains(secret, StringComparison.Ordinal), $"Секрет найден в {context}: {text.Length} символов.");
        }
    }
}

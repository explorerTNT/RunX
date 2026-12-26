using RunX.Identity.Domain;
using RunX.Identity.Ports;
using RunX.UnitTests.Support.Identity;

namespace RunX.UnitTests;

/// <summary>
/// Адрес электронной почты аккаунта RunX: проверка формы (один адрес, без пробелов и отображаемого
/// имени, до 254 знаков), сохранение при регистрации, отказ до хеширования при неверном адресе,
/// регистрация без адреса для способов, которые его не передают. В аудит адрес не попадает.
/// </summary>
public sealed class IdentityEmailTests
{
    private const string Email = "Player@Example.com";

    [Theory]
    [InlineData(" Player@Example.com ", "Player@Example.com", "player@example.com")]
    [InlineData("user+tag@sub.example.org", "user+tag@sub.example.org", "user+tag@sub.example.org")]
    [InlineData("user@localhost", "user@localhost", "user@localhost")]
    public void TryCreate_TrimsAndNormalizes(string value, string display, string normalized)
    {
        Assert.True(EmailAddress.TryCreate(value, out var email));

        Assert.Equal(display, email.Display);
        Assert.Equal(normalized, email.Normalized);
        Assert.False(email.IsEmpty);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("no-at-sign")]
    [InlineData("two@at@signs")]
    [InlineData("@example.com")]
    [InlineData("user@")]
    [InlineData("Name <user@example.com>")]
    [InlineData("user name@example.com")]
    [InlineData("user@name@example.com")]
    [InlineData("first@example.com,second@example.com")]
    [InlineData("first@example.com;second@example.com")]
    public void TryCreate_RejectsInvalidAddresses(string? value)
    {
        Assert.False(EmailAddress.TryCreate(value, out var email));
        Assert.True(email.IsEmpty);
        Assert.Equal(string.Empty, email.Display);
    }

    [Fact]
    public void TryCreate_RejectsAddressLongerThanLimit()
    {
        var local = new string('a', EmailAddress.MaxLength - "@example.com".Length);

        Assert.True(EmailAddress.TryCreate(local + "@example.com", out _));
        Assert.False(EmailAddress.TryCreate(local + "a@example.com", out _));
    }

    [Fact]
    public void Equality_IgnoresCase()
    {
        Assert.True(EmailAddress.TryCreate(Email, out var first));
        Assert.True(EmailAddress.TryCreate("player@example.COM", out var second));

        Assert.Equal(first, second);
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
        Assert.NotEqual(default, first);
        Assert.True(EmailAddress.TryCreate("other@example.com", out var other));
        Assert.NotEqual(first, other);
    }

    [Fact]
    public async Task Register_WithEmail_StoresItAndHashesPassword()
    {
        var context = IdentityTestContext.Create();

        var result = await context.Services.Registration.RegisterAsync("Player", IdentityTestContext.Password, " " + Email + " ", CancellationToken.None);

        Assert.True(result.IsSuccess, $"Регистрация не прошла: {result.Error}.");
        Assert.Equal(Email, result.Value.Email.Display);
        Assert.Equal("player@example.com", result.Value.Email.Normalized);
        var stored = Assert.Single(context.Accounts.Accounts);
        Assert.Equal(result.Value, stored);
        Assert.Equal(Email, stored.Email.Display);
        Assert.NotNull(await context.Passwords.FindByAccountIdAsync(stored.Id, CancellationToken.None));

        // В аудите регистрация как прежде: идентификатор и ник, без адреса.
        var audit = Assert.Single(context.Audit.Events);
        Assert.Equal(IdentityAuditKind.Registered, audit.Kind);
    }

    [Fact]
    public async Task Register_WithoutEmail_LeavesItEmpty()
    {
        var context = IdentityTestContext.Create();

        // Явный null и прежний вызов без адреса: регистрация без email для способов, которые его не передают.
        var withoutEmail = await context.Services.Registration.RegisterAsync("Player", IdentityTestContext.Password, null, CancellationToken.None);
        var legacy = await context.Services.Registration.RegisterAsync("Second", IdentityTestContext.Password, CancellationToken.None);

        Assert.True(withoutEmail.IsSuccess);
        Assert.True(legacy.IsSuccess);
        Assert.True(withoutEmail.Value.Email.IsEmpty);
        Assert.True(legacy.Value.Email.IsEmpty);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not-an-email")]
    public async Task Register_WithInvalidEmail_RejectedBeforeHashing(string email)
    {
        var context = IdentityTestContext.Create();

        var result = await context.Services.Registration.RegisterAsync("Player", IdentityTestContext.Password, email, CancellationToken.None);

        Assert.Equal(IdentityError.InvalidEmail, result.Error);
        Assert.Equal(0, context.Hasher.HashCalls);
        Assert.Empty(context.Accounts.Accounts);
        Assert.Empty(context.Audit.Events);
    }

    [Fact]
    public async Task Account_Changes_KeepEmail()
    {
        var context = IdentityTestContext.Create();
        var account = await context.Services.Registration.RegisterAsync("Player", IdentityTestContext.Password, Email, CancellationToken.None);

        var disabled = account.Value.WithStatus(AccountStatus.Disabled, context.Clock.UtcNow);
        var changed = account.Value.WithPasswordChanged(context.Clock.UtcNow);

        Assert.Equal(account.Value.Email, disabled.Email);
        Assert.Equal(account.Value.Email, changed.Email);
        Assert.Equal(2, disabled.Version);
        Assert.Equal(2, changed.Version);
    }
}

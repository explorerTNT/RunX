using RunX.Admin;
using RunX.Admin.Adapters.Security;

namespace RunX.AdminTests;

/// <summary>
/// Проверки проверки настроек при запуске: имена администраторов обрезаются, слабые
/// и повторяющиеся записи и недопустимые пределы останавливают хост.
/// </summary>
public sealed class AdminOptionsValidationTests
{
    private const string Password = "very-secret-passphrase";

    private readonly Pbkdf2PasswordHasher _hasher = new();

    [Fact]
    public void NormalizeAndValidate_TrimsNames()
    {
        var options = new AdminOptions
        {
            Administrators = [new AdministratorCredentials { Name = " owner ", PasswordHash = _hasher.Hash(Password) }],
        };

        var normalized = AdminOptionsValidation.NormalizeAndValidate(options, _hasher);

        Assert.Equal("owner", Assert.Single(normalized.Administrators).Name);
    }

    [Fact]
    public void NormalizeAndValidate_RejectsPlainTextPassword()
    {
        var options = OptionsWith("owner", "plain-text");

        Assert.Throws<InvalidOperationException>(() => AdminOptionsValidation.NormalizeAndValidate(options, _hasher));
    }

    [Fact]
    public void NormalizeAndValidate_RejectsWeakHash()
    {
        var weakened = _hasher.Hash(Password).Replace("$" + Pbkdf2PasswordHasher.DefaultIterations + "$", "$1000$", StringComparison.Ordinal);
        var options = OptionsWith("owner", weakened);

        Assert.Throws<InvalidOperationException>(() => AdminOptionsValidation.NormalizeAndValidate(options, _hasher));
    }

    [Fact]
    public void NormalizeAndValidate_RejectsEmptyName()
    {
        var options = OptionsWith("   ", _hasher.Hash(Password));

        Assert.Throws<InvalidOperationException>(() => AdminOptionsValidation.NormalizeAndValidate(options, _hasher));
    }

    [Fact]
    public void NormalizeAndValidate_RejectsDuplicateNamesIgnoringCase()
    {
        var options = new AdminOptions
        {
            Administrators =
            [
                new AdministratorCredentials { Name = "same", PasswordHash = _hasher.Hash(Password) },
                new AdministratorCredentials { Name = "SAME", PasswordHash = _hasher.Hash(Password) },
            ],
        };

        Assert.Throws<InvalidOperationException>(() => AdminOptionsValidation.NormalizeAndValidate(options, _hasher));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(59)]
    [InlineData(7 * 24 * 60 * 60 + 1)]
    public void NormalizeAndValidate_RejectsSessionLifetimeOutOfLimits(int seconds)
    {
        var options = OptionsWith("owner", _hasher.Hash(Password)) with { SessionLifetime = TimeSpan.FromSeconds(seconds) };

        Assert.Throws<InvalidOperationException>(() => AdminOptionsValidation.NormalizeAndValidate(options, _hasher));
    }

    [Fact]
    public void NormalizeAndValidate_AcceptsDefaultOptionsWithoutAdministrators()
    {
        var normalized = AdminOptionsValidation.NormalizeAndValidate(new AdminOptions(), _hasher);

        Assert.Empty(normalized.Administrators);
        Assert.False(normalized.DemoMode);
    }

    private AdminOptions OptionsWith(string name, string passwordHash) => new()
    {
        Administrators = [new AdministratorCredentials { Name = name, PasswordHash = passwordHash }],
    };
}

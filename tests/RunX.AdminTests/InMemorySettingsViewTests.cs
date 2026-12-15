using RunX.Admin;
using RunX.Admin.Adapters.Memory;
using RunX.Admin.Domain;
using RunX.AdminTests.Support;

namespace RunX.AdminTests;

/// <summary>
/// Проверки временного просмотра настроек: обычные значения видны, секретные скрыты маской
/// ещё на выходе адаптера.
/// </summary>
public sealed class InMemorySettingsViewTests
{
    [Fact]
    public async Task GetAll_ListsPublicValuesAndMasksSecrets()
    {
        var view = new InMemorySettingsView(new AdminOptions { DemoMode = true, LoginRequestsPerMinute = 7 }, new TestHostEnvironment("Testing"));

        var entries = await view.GetAllAsync(CancellationToken.None);

        Assert.Contains(entries, entry => entry.Key == "Admin:DemoMode" && entry.Value == "true" && !entry.IsSecret);
        Assert.Contains(entries, entry => entry.Key == "Admin:LoginRequestsPerMinute" && entry.Value == "7");
        Assert.Contains(entries, entry => entry.Key == "ASPNETCORE_ENVIRONMENT" && entry.Value == "Testing");
        var secret = Assert.Single(entries, entry => entry.Key == "Admin:Administrators:PasswordHash");
        Assert.True(secret.IsSecret);
        Assert.Equal(SettingEntry.SecretMask, secret.Value);
        Assert.All(entries.Where(entry => entry.IsSecret), entry => Assert.Equal(SettingEntry.SecretMask, entry.Value));
    }

    [Fact]
    public async Task GetAll_ReportsAdministratorsCountNotHashes()
    {
        var view = new InMemorySettingsView(
            new AdminOptions
            {
                Administrators =
                [
                    new AdministratorCredentials { Name = "owner", PasswordHash = "pbkdf2-sha256$210000$c2FsdA$aGFzaA" },
                ],
            },
            new TestHostEnvironment("Production"));

        var entries = await view.GetAllAsync(CancellationToken.None);

        var administrators = Assert.Single(entries, entry => entry.Key == "Admin:Administrators");
        Assert.Equal("1", administrators.Value);
        Assert.DoesNotContain(entries, entry => entry.Value.Contains("pbkdf2", StringComparison.Ordinal));
    }
}

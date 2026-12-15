using Microsoft.Extensions.Hosting;
using RunX.Admin.Domain;
using RunX.Admin.Ports;

namespace RunX.Admin.Adapters.Memory;

/// <summary>
/// ВРЕМЕННЫЙ просмотр настроек: собирает список из конфигурации панели. Секреты объявляются
/// только фабрикой <see cref="SettingEntry.Secret"/> без значения, поэтому хеши и ключи
/// не покидают этот класс.
/// </summary>
public sealed class InMemorySettingsView(AdminOptions options, IHostEnvironment environment) : ISettingsView
{
    /// <inheritdoc />
    public Task<IReadOnlyList<SettingEntry>> GetAllAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var entries = new List<SettingEntry>
        {
            SettingEntry.Public("ASPNETCORE_ENVIRONMENT", environment.EnvironmentName, "Окружение хоста."),
            SettingEntry.Public("Admin:DemoMode", options.DemoMode ? "true" : "false", "Демо-режим с вымышленными данными."),
            SettingEntry.Public("Admin:SessionLifetime", options.SessionLifetime.ToString(@"hh\:mm\:ss"), "Срок действия cookie входа."),
            SettingEntry.Public("Admin:LoginRequestsPerMinute", options.LoginRequestsPerMinute.ToString(), "Лимит попыток входа с одного адреса в минуту."),
            SettingEntry.Public("Admin:PageRequestsPerMinute", options.PageRequestsPerMinute.ToString(), "Лимит запросов к страницам с одного адреса в минуту."),
            SettingEntry.Public("Admin:Administrators", options.Administrators.Length.ToString(), "Число администраторов в конфигурации."),
            SettingEntry.Secret("Admin:Administrators:PasswordHash", "Хеши паролей администраторов. Значение скрыто."),
            SettingEntry.Secret("NEX:AccessKey", "Ключ доступа NEX. Значение скрыто."),
        };
        return Task.FromResult<IReadOnlyList<SettingEntry>>(entries);
    }
}

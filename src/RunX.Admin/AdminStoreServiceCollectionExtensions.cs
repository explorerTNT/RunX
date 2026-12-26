using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using RunX.Admin.Adapters;
using RunX.Admin.Adapters.Accounts;
using RunX.Admin.Adapters.Consoles;
using RunX.Admin.Ports;
using RunX.Identity.Ports;

namespace RunX.Admin;

/// <summary>
/// Подключение панели к настоящим хранилищам вместо собственных временных. Вызывается хостом
/// после регистрации модулей и только вне демо-режима: аккаунты RunX читаются из хранилища
/// Identity, профили консоли и активность игры приходят из адаптеров, которые хост регистрирует
/// по портам <see cref="IConsoleProfileSource"/> и <see cref="IGameActivity"/> после <c>AddAdmin</c>.
/// Порты панели не меняются, заменяются только реализации.
/// </summary>
public static class AdminStoreServiceCollectionExtensions
{
    /// <summary>
    /// Заменяет временные хранилища панели настоящими: аккаунты из Identity (только чтение),
    /// счётчики обзора из хранилищ модулей. Профили консоли пересобираются над источником, который
    /// зарегистрирован последним.
    /// </summary>
    public static IServiceCollection AddAdminLiveStores(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        var startedAt = DateTimeOffset.UtcNow;
        services.Replace(ServiceDescriptor.Singleton<IAccountStore>(provider =>
            new IdentityAccountStore(provider.GetRequiredService<IAccountRepository>())));
        services.Replace(ServiceDescriptor.Singleton<IConsoleProfiles>(provider =>
            new ConsoleProfileStore(provider.GetRequiredService<IConsoleProfileSource>(), provider.GetRequiredService<IAccountStore>())));
        services.Replace(ServiceDescriptor.Singleton<IAccountEditing>(AccountEditing.Disabled));
        services.Replace(ServiceDescriptor.Singleton<IServerStatus>(provider => new LiveServerStatus(
            provider.GetRequiredService<IAccountStore>(),
            provider.GetRequiredService<IConsoleProfiles>(),
            provider.GetRequiredService<IGameActivity>(),
            provider.GetRequiredService<IDeviceStore>(),
            provider.GetRequiredService<ISessionStore>(),
            startedAt,
            provider.GetRequiredService<IAdminClock>())));
        return services;
    }
}

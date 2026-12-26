using RunX.Admin.Domain;
using RunX.Admin.Ports;
using RunX.ConsoleServices.Ports;

namespace RunX.ConsoleServices.Adapters;

/// <summary>
/// Источник профилей консоли для панели администратора над хранилищем пользователей BaaS: панель
/// показывает те же записи, с которыми работают вход и привязка консоли. Наружу уходят только
/// привязка к аккаунту RunX (в форме идентификатора панели) и времена; внешние идентификаторы
/// профиля, аккаунты устройства и поля консоли в запись не попадают.
/// </summary>
public sealed class BaasConsoleProfileSource(IBaasAccountStore store) : IConsoleProfileSource
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<ConsoleProfileEntry>> ListAsync(int offset, int limit, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);

        var users = await store.ListUsersAsync(offset, limit, cancellationToken);
        return users
            .Select(user => new ConsoleProfileEntry(
                user.AccountId is { } accountId ? RunXAccountId.ToGuid(accountId.Value) : null,
                user.CreatedAt,
                user.LastSeenAt))
            .ToArray();
    }
}

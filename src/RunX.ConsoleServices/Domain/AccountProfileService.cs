using RunX.Identity.Ports;

namespace RunX.ConsoleServices.Domain;

/// <summary>
/// Профиль аккаунта RunX для консоли по токену доступа сервера аккаунтов. Подпись токена
/// на этом шаге не проверяется: разбирается полезная нагрузка, по ней находится активный
/// аккаунт. Значение токена в журнал не попадает.
/// </summary>
public sealed class AccountProfileService
{
    private readonly AccountTokenReader _reader;
    private readonly IAccountDirectory _accounts;
    private readonly ConsoleServicesOptions _options;

    /// <summary>Создаёт службу профиля.</summary>
    public AccountProfileService(AccountTokenReader reader, IAccountDirectory accounts, ConsoleServicesOptions options)
    {
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(accounts);
        ArgumentNullException.ThrowIfNull(options);
        _reader = reader;
        _accounts = accounts;
        _options = options;
    }

    /// <summary>Возвращает профиль владельца токена или null, если токен или аккаунт недействителен.</summary>
    public async Task<IReadOnlyDictionary<string, object?>?> FindAsync(string accessToken, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(accessToken);
        if (Read(accessToken) is not { } subject)
        {
            return null;
        }

        return await ProfileAsync(subject, cancellationToken);
    }

    /// <summary>
    /// Возвращает профиль владельца токена, если запрошен его идентификатор: чужой профиль
    /// не выдаётся. null, если токен, идентификатор или аккаунт недействителен.
    /// </summary>
    public async Task<IReadOnlyDictionary<string, object?>?> FindAsync(string accessToken, string userId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(accessToken);
        ArgumentNullException.ThrowIfNull(userId);
        if (Read(accessToken) is not { } subject || !string.Equals(subject.NintendoAccountId, userId, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return await ProfileAsync(subject, cancellationToken);
    }

    private async Task<IReadOnlyDictionary<string, object?>?> ProfileAsync(AccountTokenSubject subject, CancellationToken cancellationToken)
    {
        var account = await _accounts.FindActiveAsync(subject.AccountId, cancellationToken);
        return account is null ? null : AccountProfile.From(subject.NintendoAccountId, account.Nickname, _options.MembershipActive);
    }

    private AccountTokenSubject? Read(string token)
    {
        try
        {
            return _reader.ReadUnverified(token);
        }
        catch (FormatException)
        {
            return null;
        }
    }
}

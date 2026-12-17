using RunX.Admin.Ports;
using RunX.ConsoleServices.Domain;
using RunX.Identity.Domain;
using RunX.Identity.Ports;

namespace RunX.ConsoleServices.Adapters;

/// <summary>
/// Выдача кодов привязки для панели администратора: находит аккаунт RunX по нику
/// и выпускает для него случайный код. Ник нормализуется так же, как при входе. Отключённый
/// и удалённый аккаунт кода не получает.
/// </summary>
public sealed class ConsoleLinkCodeIssuer : IConsoleLinkCodes
{
    private readonly IAccountRepository _accounts;
    private readonly AccountLinkCodeService _codes;

    /// <summary>Создаёт выдачу кодов над хранилищем аккаунтов и сценарием кодов.</summary>
    public ConsoleLinkCodeIssuer(IAccountRepository accounts, AccountLinkCodeService codes)
    {
        ArgumentNullException.ThrowIfNull(accounts);
        ArgumentNullException.ThrowIfNull(codes);
        _accounts = accounts;
        _codes = codes;
    }

    /// <inheritdoc />
    public bool IsAvailable => true;

    /// <inheritdoc />
    public async Task<ConsoleLinkCode?> IssueAsync(string nickname, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(nickname);

        if (!Nickname.TryCreate(nickname, out var parsed))
        {
            return null;
        }

        var account = await _accounts.FindByNicknameAsync(parsed.Normalized, cancellationToken);
        if (account is null || account.Status != AccountStatus.Active)
        {
            return null;
        }

        var code = await _codes.IssueAsync(new AccountDirectoryEntry(account.Id, account.Nickname.Display), cancellationToken);
        return new ConsoleLinkCode(code.Code, account.Nickname.Display, code.ExpiresAt);
    }
}

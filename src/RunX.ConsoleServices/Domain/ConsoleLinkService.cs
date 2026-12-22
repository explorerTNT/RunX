using RunX.Identity.Ports;

namespace RunX.ConsoleServices.Domain;

/// <summary>
/// Привязка консоли из домашней программы RunX Link. Программа работает на самой консоли, проверяет
/// ник и пароль на сервере RunX по HTTPS и получает код привязки для аккаунта. Код равнозначен паролю
/// аккаунта, поэтому выдаётся только после проверки пароля или сразу после регистрации. Для неверного
/// ника и неверного пароля сообщение одно: программа не раскрывает, существует ли ник.
/// </summary>
public sealed class ConsoleLinkService
{
    /// <summary>Сообщение об отказе, когда более точного нет.</summary>
    public const string FailedMessage = "Привязка не выполнена.";

    private readonly AccountAuthorizationService _authorizations;
    private readonly AccountLinkCodeService _codes;

    /// <summary>Создаёт сценарий привязки над проверкой учётных данных и выдачей кодов.</summary>
    public ConsoleLinkService(AccountAuthorizationService authorizations, AccountLinkCodeService codes)
    {
        ArgumentNullException.ThrowIfNull(authorizations);
        ArgumentNullException.ThrowIfNull(codes);
        _authorizations = authorizations;
        _codes = codes;
    }

    /// <summary>Выполняет вход по нику и паролю и выдаёт код привязки аккаунта.</summary>
    public async Task<ConsoleLinkResult> SignInAsync(string? nickname, string? password, CancellationToken cancellationToken)
    {
        var access = await _authorizations.OpenAsync(nickname, password, cancellationToken);
        return access.Granted
            ? await IssueAsync(access, cancellationToken)
            : ConsoleLinkResult.Failure(access.Error ?? FailedMessage);
    }

    /// <summary>Регистрирует аккаунт и сразу выдаёт код привязки: пользователь только что задал пароль.</summary>
    public async Task<ConsoleLinkResult> RegisterAsync(
        string? nickname,
        string? password,
        string? passwordRepeat,
        CancellationToken cancellationToken)
    {
        var access = await _authorizations.CreateAsync(nickname, password, passwordRepeat, cancellationToken);
        return access.Granted
            ? await IssueAsync(access, cancellationToken)
            : ConsoleLinkResult.Failure(access.Error ?? FailedMessage);
    }

    private async Task<ConsoleLinkResult> IssueAsync(AccountAccessResult access, CancellationToken cancellationToken)
    {
        var code = await _codes.IssueAsync(new AccountDirectoryEntry(access.AccountId!.Value, access.Nickname!), cancellationToken);
        return ConsoleLinkResult.Success(code.Code, access.Nickname!);
    }
}

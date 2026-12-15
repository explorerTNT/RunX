using RunX.Identity.Domain;
using RunX.Identity.Ports;

namespace RunX.Identity.Adapters;

/// <summary>
/// Выдача и отзыв сессий для других модулей поверх сценариев Identity. Порт не имеет канала
/// ошибки, поэтому отказ выдачи оформляется исключением <see cref="IdentityException"/>,
/// а отзыв чужой, неизвестной или уже отозванной сессии ничего не делает.
/// </summary>
public sealed class AccountSessionIssuer : ISessionIssuer
{
    private readonly SessionIssuer _issuer;
    private readonly SessionRevocationService _revocation;

    /// <summary>Создаёт порт поверх выдачи и отзыва сессий.</summary>
    public AccountSessionIssuer(SessionIssuer issuer, SessionRevocationService revocation)
    {
        ArgumentNullException.ThrowIfNull(issuer);
        ArgumentNullException.ThrowIfNull(revocation);
        _issuer = issuer;
        _revocation = revocation;
    }

    /// <inheritdoc />
    /// <exception cref="IdentityException">Аккаунт отсутствует, отключён или удалён.</exception>
    public async ValueTask<IssuedSession> IssueAsync(AccountId accountId, SessionKind kind, CancellationToken cancellationToken)
    {
        var result = await _issuer.IssueAsync(accountId, kind, cancellationToken);
        if (result.IsError)
        {
            throw new IdentityException(result.Error!.Value);
        }

        var session = result.Value.Session;
        return new IssuedSession(session.Id, session.AccountId, session.Kind, session.ExpiresAt, result.Value.Token.Value);
    }

    /// <inheritdoc />
    public async ValueTask RevokeAllAsync(AccountId accountId, CancellationToken cancellationToken)
    {
        await _revocation.RevokeAllAsync(accountId, cancellationToken);
    }

    /// <inheritdoc />
    public async ValueTask RevokeAsync(AccountId accountId, ulong sessionId, CancellationToken cancellationToken)
    {
        // Отказ отзыва не сообщается вызывающему модуля: для него сессия просто не отзывается.
        _ = await _revocation.RevokeAsync(accountId, sessionId, cancellationToken);
    }
}

using RunX.Devices.Ports;
using RunX.Identity.Domain;
using RunX.Identity.Ports;

namespace RunX.UnitTests.Support.Devices;

/// <summary>
/// Порт выдачи сессий, который всегда бросает <see cref="IdentityException"/> с заданной
/// ошибкой: имитирует отключение аккаунта между проверкой каталога и выдачей.
/// </summary>
internal sealed class ThrowingSessionIssuer : ISessionIssuer
{
    /// <summary>Создаёт порт, отклоняющий выдачу с ошибкой <paramref name="error"/>.</summary>
    public ThrowingSessionIssuer(IdentityError error)
    {
        Error = error;
    }

    /// <summary>Ошибка, с которой отклоняется выдача.</summary>
    public IdentityError Error { get; }

    /// <summary>Число вызовов выдачи.</summary>
    public int IssueCalls { get; private set; }

    /// <inheritdoc />
    public ValueTask<IssuedSession> IssueAsync(AccountId accountId, SessionKind kind, CancellationToken cancellationToken)
    {
        IssueCalls++;
        throw new IdentityException(Error);
    }

    /// <inheritdoc />
    public ValueTask RevokeAllAsync(AccountId accountId, CancellationToken cancellationToken) => ValueTask.CompletedTask;

    /// <inheritdoc />
    public ValueTask RevokeAsync(AccountId accountId, ulong sessionId, CancellationToken cancellationToken) => ValueTask.CompletedTask;
}

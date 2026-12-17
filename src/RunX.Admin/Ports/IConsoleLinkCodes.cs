namespace RunX.Admin.Ports;

/// <summary>Выданный код привязки консоли: значение, ник аккаунта RunX и срок действия.</summary>
/// <param name="Code">Значение кода: подписанный токен сервера в компактной записи.</param>
/// <param name="Nickname">Ник аккаунта RunX, для которого выдан код.</param>
/// <param name="ExpiresAt">Срок действия в UTC. Код недействителен начиная с этого момента.</param>
public sealed record ConsoleLinkCode(string Code, string Nickname, DateTimeOffset ExpiresAt);

/// <summary>
/// Порт выдачи кодов привязки консоли. Владелец аккаунта RunX записывает код на карту памяти
/// в файл модуля консоли; модуль передаёт его консоли как результат браузера привязки,
/// а сервер обменяет его на токены аккаунта. Выдачу реализуют службы консоли: пока они
/// не подключены, работает <see cref="UnavailableConsoleLinkCodes"/>.
/// </summary>
public interface IConsoleLinkCodes
{
    /// <summary>Признак доступности выдачи: службы консоли подключены.</summary>
    bool IsAvailable { get; }

    /// <summary>Выдаёт код для активного аккаунта RunX с заданным ником или null, если аккаунта нет.</summary>
    Task<ConsoleLinkCode?> IssueAsync(string nickname, CancellationToken cancellationToken);
}

/// <summary>Выдача без служб консоли: коды не выдаются, страница панели объясняет причину.</summary>
public sealed class UnavailableConsoleLinkCodes : IConsoleLinkCodes
{
    /// <inheritdoc />
    public bool IsAvailable => false;

    /// <inheritdoc />
    public Task<ConsoleLinkCode?> IssueAsync(string nickname, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(nickname);
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<ConsoleLinkCode?>(null);
    }
}

namespace RunX.Admin.Domain;

/// <summary>
/// Собственный аккаунт RunX: внутренний случайный идентификатор и игровой ник. Других данных
/// нет: панель работает только с аккаунтами RunX и не хранит учётные данные Nintendo.
/// </summary>
/// <param name="Id">Внутренний случайный идентификатор RunX Account ID.</param>
/// <param name="Nickname">Игровой ник, который видят другие игроки.</param>
/// <param name="Role">Роль аккаунта в сервисе.</param>
/// <param name="IsBlocked">Заблокирован ли аккаунт.</param>
/// <param name="CreatedAt">Время создания аккаунта (UTC).</param>
/// <param name="UpdatedAt">Время последнего изменения (UTC).</param>
public sealed record Account(
    Guid Id,
    string Nickname,
    AccountRole Role,
    bool IsBlocked,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt)
{
    /// <summary>
    /// Состояние аккаунта в хранилище Identity или null, если хранилище знает только признак
    /// блокировки (временные данные панели). Для показа служит <see cref="EffectiveState"/>.
    /// </summary>
    public AccountState? State { get; init; }

    /// <summary>Состояние для показа: из хранилища, а для временных данных по признаку блокировки.</summary>
    public AccountState EffectiveState => State ?? (IsBlocked ? AccountState.Disabled : AccountState.Active);

    /// <summary>Копия с новым признаком блокировки и обновлённым временем изменения.</summary>
    public Account WithBlocked(bool isBlocked, DateTimeOffset updatedAt) =>
        this with { IsBlocked = isBlocked, UpdatedAt = updatedAt };

    /// <summary>Копия с другой ролью и обновлённым временем изменения.</summary>
    public Account WithRole(AccountRole role, DateTimeOffset updatedAt) =>
        this with { Role = role, UpdatedAt = updatedAt };
}

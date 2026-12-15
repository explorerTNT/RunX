namespace RunX.Admin.Domain;

/// <summary>
/// Фильтр списка аккаунтов: поиск по нику или началу идентификатора, роль и состояние.
/// </summary>
/// <param name="Search">Подстрока ника или начало идентификатора, без учёта регистра.</param>
/// <param name="Role">Роль или null для всех ролей.</param>
/// <param name="IsBlocked">Состояние блокировки или null для любого состояния.</param>
public sealed record AccountQuery(string? Search = null, AccountRole? Role = null, bool? IsBlocked = null)
{
    /// <summary>Максимальная длина строки поиска.</summary>
    public const int MaxSearchLength = 100;

    /// <summary>Приводит сырые значения фильтра к безопасным: обрезает поиск.</summary>
    public static AccountQuery Normalize(string? search, AccountRole? role, bool? isBlocked)
    {
        var trimmed = search?.Trim();
        if (trimmed is { Length: > MaxSearchLength })
        {
            trimmed = trimmed[..MaxSearchLength];
        }

        return new AccountQuery(string.IsNullOrEmpty(trimmed) ? null : trimmed, role, isBlocked);
    }
}

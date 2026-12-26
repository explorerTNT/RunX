namespace RunX.Admin.Domain;

/// <summary>
/// Фильтр списка профилей консоли: поиск по нику или началу идентификатора RunX и признак привязки.
/// </summary>
/// <param name="Search">Подстрока ника или начало идентификатора RunX, без учёта регистра.</param>
/// <param name="IsLinked">Только привязанные (true), только непривязанные (false) или все (null).</param>
public sealed record ConsoleQuery(string? Search = null, bool? IsLinked = null)
{
    /// <summary>Максимальная длина строки поиска.</summary>
    public const int MaxSearchLength = 100;

    /// <summary>Приводит сырые значения фильтра к безопасным: обрезает поиск.</summary>
    public static ConsoleQuery Normalize(string? search, bool? isLinked)
    {
        var trimmed = search?.Trim();
        if (trimmed is { Length: > MaxSearchLength })
        {
            trimmed = trimmed[..MaxSearchLength];
        }

        return new ConsoleQuery(string.IsNullOrEmpty(trimmed) ? null : trimmed, isLinked);
    }

    /// <summary>
    /// Подходит ли профиль под фильтр. Поиск без учёта регистра по нику или по началу
    /// шестнадцатеричной формы идентификатора RunX.
    /// </summary>
    public bool Matches(ConsoleProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);

        if (IsLinked is { } linked && profile.IsLinked != linked)
        {
            return false;
        }

        if (Search is not { } search)
        {
            return true;
        }

        var byNickname = profile.Nickname is { } nickname && nickname.Contains(search, StringComparison.OrdinalIgnoreCase);
        var byIdentifier = profile.AccountId is { } id
            && RunXAccountId.Format(id).StartsWith(search.Replace("-", string.Empty), StringComparison.OrdinalIgnoreCase);
        return byNickname || byIdentifier;
    }
}

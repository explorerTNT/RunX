namespace RunX.Admin.Domain;

/// <summary>
/// Фильтр журнала аудита: администратор, действие и диапазон дат (по UTC, включительно).
/// </summary>
/// <param name="AdminName">Имя администратора или null для всех.</param>
/// <param name="Action">Техническое имя действия или null для всех.</param>
/// <param name="From">Первый день диапазона или null без ограничения снизу.</param>
/// <param name="To">Последний день диапазона или null без ограничения сверху.</param>
public sealed record AuditFilter(string? AdminName = null, string? Action = null, DateOnly? From = null, DateOnly? To = null)
{
    /// <summary>Максимальная длина имени администратора в фильтре.</summary>
    public const int MaxAdminNameLength = 100;

    /// <summary>Начало диапазона в UTC или null.</summary>
    public DateTimeOffset? FromUtc => From is { } from ? from.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc) : null;

    /// <summary>Конец диапазона в UTC, не включая последнюю микросекунду, или null.</summary>
    public DateTimeOffset? ToUtcExclusive => To is { } to ? to.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc) : null;

    /// <summary>Приводит сырые значения фильтра к безопасным: обрезает имя, отбрасывает неизвестное действие.</summary>
    public static AuditFilter Normalize(string? adminName, string? action, DateOnly? from, DateOnly? to)
    {
        var trimmed = adminName?.Trim();
        if (trimmed is { Length: > MaxAdminNameLength })
        {
            trimmed = trimmed[..MaxAdminNameLength];
        }

        var knownAction = action is not null && AdminActions.IsKnown(action) ? action : null;
        if (from is { } f && to is { } t && f > t)
        {
            (from, to) = (t, f);
        }

        return new AuditFilter(string.IsNullOrEmpty(trimmed) ? null : trimmed, knownAction, from, to);
    }
}

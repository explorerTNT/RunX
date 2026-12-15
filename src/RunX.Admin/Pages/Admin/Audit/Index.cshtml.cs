using System.Globalization;
using Microsoft.AspNetCore.Mvc.RazorPages;
using RunX.Admin.Domain;
using RunX.Admin.Ports;

namespace RunX.Admin.Pages.Admin.Audit;

/// <summary>Журнал действий администраторов с фильтрами по администратору, действию и датам.</summary>
public sealed class IndexModel(IAuditLog audit) : AdminPageModel
{
    private const string DateFormat = "yyyy-MM-dd";

    /// <summary>Фильтр по администратору.</summary>
    public string? AdminName { get; private set; }

    /// <summary>Фильтр по действию: техническое имя.</summary>
    public string? Action { get; private set; }

    /// <summary>Начало диапазона дат в формате фильтра.</summary>
    public string? From { get; private set; }

    /// <summary>Конец диапазона дат в формате фильтра.</summary>
    public string? To { get; private set; }

    /// <summary>Страница записей.</summary>
    public Page<AuditEntry> Entries { get; private set; } = Page<AuditEntry>.Empty(new PageRequest());

    /// <summary>Ссылки пагинации.</summary>
    public PagerModel Pager { get; private set; } = null!;

    /// <summary>Известные действия для фильтра.</summary>
    public static IReadOnlyList<KeyValuePair<string, string>> Actions => AdminActions.Known;

    /// <summary>Отбирает записи по фильтрам; даты понимаются как дни по UTC.</summary>
    public async Task OnGetAsync(string? admin, string? action, string? from, string? to, int? p, CancellationToken cancellationToken)
    {
        var fromDate = ParseDate(from);
        var toDate = ParseDate(to);
        AdminName = admin;
        Action = action is not null && AdminActions.IsKnown(action) ? action : null;
        From = fromDate?.ToString(DateFormat, CultureInfo.InvariantCulture);
        To = toDate?.ToString(DateFormat, CultureInfo.InvariantCulture);

        var filter = AuditFilter.Normalize(admin, Action, fromDate, toDate);
        Entries = await audit.QueryAsync(filter, new PageRequest(p ?? 1), cancellationToken);
        Pager = PagerModel.Create(Entries.Info, Request);
    }

    // Даты фильтра принимаются только в строгом формате, остальное отбрасывается.
    private static DateOnly? ParseDate(string? value) =>
        DateOnly.TryParseExact(value, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;
}

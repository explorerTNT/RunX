using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using RunX.Admin.Domain;
using RunX.Admin.Ports;

namespace RunX.Admin.Pages.Admin.Consoles;

/// <summary>
/// Список профилей консоли с поиском, фильтром по привязке и пагинацией. Признак «в сети»
/// считается на момент показа по отметке последнего обращения. Внешние идентификаторы профиля
/// и аккаунты устройства в модель не попадают.
/// </summary>
public sealed class IndexModel(IConsoleProfiles consoles, IAdminClock clock) : AdminPageModel
{
    /// <summary>Строка поиска.</summary>
    public string? Search { get; private set; }

    /// <summary>Фильтр по привязке: all, linked или unlinked.</summary>
    public string LinkFilter { get; private set; } = "all";

    /// <summary>Страница профилей.</summary>
    public Page<ConsoleProfile> Profiles { get; private set; } = Page<ConsoleProfile>.Empty(new PageRequest());

    /// <summary>Ссылки пагинации.</summary>
    public PagerModel Pager { get; private set; } = null!;

    /// <summary>Момент показа, по которому проверяется присутствие.</summary>
    public DateTimeOffset Now { get; private set; }

    /// <summary>Была ли консоль в сети за две минуты до показа страницы.</summary>
    public bool IsOnline(ConsoleProfile profile) => ConsolePresence.IsOnline(profile, Now);

    /// <summary>Отбирает профили по параметрам запроса.</summary>
    public async Task OnGetAsync(string? q, string? link, int? p, CancellationToken cancellationToken)
    {
        Search = q;
        LinkFilter = link is "linked" or "unlinked" ? link : "all";
        var isLinked = LinkFilter switch
        {
            "linked" => true,
            "unlinked" => false,
            _ => (bool?)null,
        };
        Profiles = await consoles.SearchAsync(ConsoleQuery.Normalize(q, isLinked), new PageRequest(p ?? 1), cancellationToken);
        Now = clock.UtcNow;
        Pager = PagerModel.Create(Profiles.Info, Request);
    }
}

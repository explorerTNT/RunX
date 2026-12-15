using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using RunX.Admin.Domain;
using RunX.Admin.Ports;

namespace RunX.Admin.Pages.Admin.Accounts;

/// <summary>Список аккаунтов с поиском, фильтрами и пагинацией.</summary>
public sealed class IndexModel(IAccountQueries queries) : AdminPageModel
{
    /// <summary>Строка поиска.</summary>
    public string? Search { get; private set; }

    /// <summary>Фильтр по роли: техническое имя роли или пустая строка.</summary>
    public string RoleFilter { get; private set; } = string.Empty;

    /// <summary>Фильтр по состоянию: all, active или blocked.</summary>
    public string StateFilter { get; private set; } = "all";

    /// <summary>Страница списка.</summary>
    public Page<Account> Accounts { get; private set; } = Page<Account>.Empty(new PageRequest());

    /// <summary>Ссылки пагинации.</summary>
    public PagerModel Pager { get; private set; } = null!;

    /// <summary>Все роли для фильтра.</summary>
    public static IReadOnlyList<AccountRole> Roles { get; } = Enum.GetValues<AccountRole>();

    /// <summary>Отбирает аккаунты по параметрам запроса.</summary>
    public async Task OnGetAsync(string? q, string? role, string? state, int? p, CancellationToken cancellationToken)
    {
        Search = q;
        RoleFilter = Enum.TryParse<AccountRole>(role, ignoreCase: true, out var parsedRole) && Enum.IsDefined(parsedRole)
            ? parsedRole.ToString()
            : string.Empty;
        StateFilter = state is "active" or "blocked" ? state : "all";
        var blocked = StateFilter switch
        {
            "active" => false,
            "blocked" => true,
            _ => (bool?)null,
        };
        var query = AccountQuery.Normalize(q, RoleFilter.Length == 0 ? null : Enum.Parse<AccountRole>(RoleFilter), blocked);
        Accounts = await queries.SearchAsync(query, new PageRequest(p ?? 1), cancellationToken);
        Pager = PagerModel.Create(Accounts.Info, Request);
    }
}

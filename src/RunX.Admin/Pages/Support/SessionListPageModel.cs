using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using RunX.Admin.Domain;
using RunX.Admin.Ports;

namespace RunX.Admin.Pages;

/// <summary>
/// Общая основа списков сессий и билетов: страница списка, ники владельцев и отзыв.
/// Вид задаёт производная страница.
/// </summary>
public abstract class SessionListPageModel(ISessionCommands sessions, IAccountQueries accounts) : AdminPageModel
{
    /// <summary>Вид разрешений в списке.</summary>
    protected abstract SessionKind Kind { get; }

    /// <summary>Имя страницы для перенаправления после отзыва.</summary>
    protected abstract string PageName { get; }

    /// <summary>Сообщение об успехе после отзыва.</summary>
    protected abstract string SuccessMessage { get; }

    /// <summary>Страница списка.</summary>
    public Page<Session> Items { get; private set; } = Page<Session>.Empty(new PageRequest());

    /// <summary>Ники владельцев по идентификаторам аккаунтов.</summary>
    public IReadOnlyDictionary<Guid, string> Nicknames { get; private set; } = new Dictionary<Guid, string>();

    /// <summary>Ссылки пагинации.</summary>
    public PagerModel Pager { get; private set; } = null!;

    /// <summary>Отбирает страницу записей и ники их владельцев.</summary>
    public async Task OnGetAsync(int? p, CancellationToken cancellationToken)
    {
        Items = await sessions.ListAsync(Kind, new PageRequest(p ?? 1), cancellationToken);
        Nicknames = await accounts.GetNicknamesAsync(Items.Items.Select(item => item.OwnerAccountId).Distinct().ToArray(), cancellationToken);
        Pager = PagerModel.Create(Items.Info, Request);
    }

    /// <summary>Отзывает запись.</summary>
    public async Task<IActionResult> OnPostRevokeAsync(Guid id, CancellationToken cancellationToken)
    {
        var result = await sessions.RevokeAsync(id, Actor, cancellationToken);
        return Complete(result, PageName, null, SuccessMessage);
    }
}

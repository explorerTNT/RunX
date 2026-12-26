using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using RunX.Admin.Domain;
using RunX.Admin.Ports;

namespace RunX.Admin.Pages.Admin.Accounts;

/// <summary>
/// Карточка аккаунта: данные, блокировка и разблокировка, смена роли. Когда хранилище открыто
/// только для чтения (аккаунты из Identity), формы действий скрыты, а страница объясняет причину.
/// </summary>
public sealed class DetailsModel(IAccountQueries queries, IAccountCommands commands, IAccountEditing editing) : AdminPageModel
{
    /// <summary>Аккаунт карточки.</summary>
    public Account Account { get; private set; } = null!;

    /// <summary>Доступна ли запись аккаунтов.</summary>
    public bool CanEdit => editing.CanEdit;

    /// <summary>Все роли для выбора.</summary>
    public static IReadOnlyList<AccountRole> Roles { get; } = Enum.GetValues<AccountRole>();

    /// <summary>Показывает карточку или 404.</summary>
    public async Task<IActionResult> OnGetAsync(Guid id, CancellationToken cancellationToken)
    {
        var account = await queries.GetAsync(id, cancellationToken);
        if (account is null)
        {
            return NotFound();
        }

        Account = account;
        return Page();
    }

    /// <summary>Блокирует аккаунт.</summary>
    public async Task<IActionResult> OnPostBlockAsync(Guid id, CancellationToken cancellationToken)
    {
        var result = await commands.BlockAsync(id, Actor, cancellationToken);
        return Complete(result, "Details", new { id }, "Аккаунт заблокирован, его сессии и билеты отозваны.");
    }

    /// <summary>Снимает блокировку.</summary>
    public async Task<IActionResult> OnPostUnblockAsync(Guid id, CancellationToken cancellationToken)
    {
        var result = await commands.UnblockAsync(id, Actor, cancellationToken);
        return Complete(result, "Details", new { id }, "Блокировка снята.");
    }

    /// <summary>Меняет роль аккаунта.</summary>
    public async Task<IActionResult> OnPostRoleAsync(Guid id, [FromForm(Name = "role")] string? role, CancellationToken cancellationToken)
    {
        if (!Enum.TryParse<AccountRole>(role, ignoreCase: true, out var parsed) || !Enum.IsDefined(parsed))
        {
            return RedirectWithError("Details", new { id }, "Такой роли не существует.");
        }

        var result = await commands.ChangeRoleAsync(id, parsed, Actor, cancellationToken);
        return Complete(result, "Details", new { id }, $"Роль изменена на «{AdminFormat.RoleName(parsed)}».");
    }
}

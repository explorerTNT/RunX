using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using RunX.Admin.Domain;
using RunX.Admin.Ports;

namespace RunX.Admin.Pages.Admin.Rooms;

/// <summary>Список игровых комнат с закрытием.</summary>
public sealed class IndexModel(IRoomCommands rooms) : AdminPageModel
{
    /// <summary>Страница списка комнат.</summary>
    public Page<Room> Rooms { get; private set; } = Page<Room>.Empty(new PageRequest());

    /// <summary>Ссылки пагинации.</summary>
    public PagerModel Pager { get; private set; } = null!;

    /// <summary>Отбирает страницу комнат.</summary>
    public async Task OnGetAsync(int? p, CancellationToken cancellationToken)
    {
        Rooms = await rooms.ListAsync(new PageRequest(p ?? 1), cancellationToken);
        Pager = PagerModel.Create(Rooms.Info, Request);
    }

    /// <summary>Закрывает комнату.</summary>
    public async Task<IActionResult> OnPostCloseAsync(Guid id, CancellationToken cancellationToken)
    {
        var result = await rooms.CloseAsync(id, Actor, cancellationToken);
        return Complete(result, "Index", null, "Комната закрыта.");
    }
}

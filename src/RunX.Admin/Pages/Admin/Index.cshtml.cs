using Microsoft.AspNetCore.Mvc.RazorPages;
using RunX.Admin.Domain;
using RunX.Admin.Ports;

namespace RunX.Admin.Pages.Admin;

/// <summary>Обзор: здоровье, версия, время работы и счётчики.</summary>
public sealed class IndexModel(IServerStatus status) : AdminPageModel
{
    /// <summary>Текущее состояние сервера.</summary>
    public ServerStatus Status { get; private set; } = null!;

    /// <summary>Загружает состояние.</summary>
    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        Status = await status.GetStatusAsync(cancellationToken);
    }
}

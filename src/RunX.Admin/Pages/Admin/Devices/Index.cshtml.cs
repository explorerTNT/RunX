using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using RunX.Admin.Domain;
using RunX.Admin.Ports;

namespace RunX.Admin.Pages.Admin.Devices;

/// <summary>Список устройств с пагинацией и отзывом.</summary>
public sealed class IndexModel(IDeviceCommands devices, IAccountQueries accounts) : AdminPageModel
{
    /// <summary>Страница списка устройств.</summary>
    public Page<Device> Devices { get; private set; } = Page<Device>.Empty(new PageRequest());

    /// <summary>Ники владельцев по идентификаторам аккаунтов.</summary>
    public IReadOnlyDictionary<Guid, string> Nicknames { get; private set; } = new Dictionary<Guid, string>();

    /// <summary>Ссылки пагинации.</summary>
    public PagerModel Pager { get; private set; } = null!;

    /// <summary>Отбирает страницу устройств и ники их владельцев.</summary>
    public async Task OnGetAsync(int? p, CancellationToken cancellationToken)
    {
        Devices = await devices.ListAsync(new PageRequest(p ?? 1), cancellationToken);
        Nicknames = await accounts.GetNicknamesAsync(Devices.Items.Select(device => device.OwnerAccountId).Distinct().ToArray(), cancellationToken);
        Pager = PagerModel.Create(Devices.Info, Request);
    }

    /// <summary>Отзывает устройство.</summary>
    public async Task<IActionResult> OnPostRevokeAsync(Guid id, CancellationToken cancellationToken)
    {
        var result = await devices.RevokeAsync(id, Actor, cancellationToken);
        return Complete(result, "Index", null, "Устройство отозвано.");
    }
}

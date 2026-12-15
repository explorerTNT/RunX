using Microsoft.AspNetCore.Mvc.RazorPages;
using RunX.Admin.Domain;
using RunX.Admin.Ports;

namespace RunX.Admin.Pages.Admin.Settings;

/// <summary>Просмотр настроек без секретов. Изменение настроек в панель не входит.</summary>
public sealed class IndexModel(ISettingsView settings) : AdminPageModel
{
    /// <summary>Все настройки для просмотра.</summary>
    public IReadOnlyList<SettingEntry> Settings { get; private set; } = [];

    /// <summary>Загружает настройки.</summary>
    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        Settings = await settings.GetAllAsync(cancellationToken);
    }
}

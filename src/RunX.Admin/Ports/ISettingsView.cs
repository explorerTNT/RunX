using RunX.Admin.Domain;

namespace RunX.Admin.Ports;

/// <summary>
/// Порт просмотра настроек, только для чтения. Реализация обязана возвращать секретные
/// значения скрытыми: значение секрета не покидает адаптер.
/// </summary>
public interface ISettingsView
{
    /// <summary>Возвращает все настройки, доступные для просмотра.</summary>
    Task<IReadOnlyList<SettingEntry>> GetAllAsync(CancellationToken cancellationToken);
}

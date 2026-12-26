using RunX.Admin.Domain;

namespace RunX.Admin.Ports;

/// <summary>
/// Порт активности игрового сервера NPLN для обзора: открытые комнаты и заявки в работе.
/// Реализует сервер NPLN над своим состоянием сессий; без него обзор показывает нули.
/// </summary>
public interface IGameActivity
{
    /// <summary>Возвращает текущую активность.</summary>
    Task<GameActivity> GetAsync(CancellationToken cancellationToken);
}

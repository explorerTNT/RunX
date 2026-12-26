using RunX.Admin.Domain;

namespace RunX.Admin.Ports;

/// <summary>
/// Порт активности игрового сервера NPLN для обзора и публичного статуса: открытые комнаты
/// и заявки в работе, общими числами и разбиением по конфигурациям.
/// Реализует сервер NPLN над своим состоянием сессий; без него обзор показывает нули.
/// Чтение ничего не меняет и остаётся одной дешёвой операцией по состоянию сессий.
/// </summary>
public interface IGameActivity
{
    /// <summary>Возвращает текущую активность.</summary>
    Task<GameActivity> GetAsync(CancellationToken cancellationToken);
}

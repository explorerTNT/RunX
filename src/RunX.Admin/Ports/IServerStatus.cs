using RunX.Admin.Domain;

namespace RunX.Admin.Ports;

/// <summary>
/// Порт состояния сервера для обзора: здоровье, версия, время работы и счётчики.
/// </summary>
public interface IServerStatus
{
    /// <summary>Возвращает текущее состояние сервера.</summary>
    Task<ServerStatus> GetStatusAsync(CancellationToken cancellationToken);
}

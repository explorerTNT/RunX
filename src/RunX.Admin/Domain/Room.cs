namespace RunX.Admin.Domain;

/// <summary>
/// Игровая комната: идентификатор, игра и число игроков. Состав игроков и адреса в панель
/// не попадают.
/// </summary>
/// <param name="Id">Идентификатор комнаты.</param>
/// <param name="Game">Название игры, для которой создана комната.</param>
/// <param name="PlayerCount">Число игроков в комнате на момент последнего обновления.</param>
/// <param name="CreatedAt">Время создания (UTC).</param>
/// <param name="ClosedAt">Время закрытия или null, пока комната открыта.</param>
public sealed record Room(Guid Id, string Game, int PlayerCount, DateTimeOffset CreatedAt, DateTimeOffset? ClosedAt)
{
    /// <summary>Комната закрыта.</summary>
    public bool IsClosed => ClosedAt is not null;

    /// <summary>Копия с отметкой о закрытии.</summary>
    public Room WithClosed(DateTimeOffset closedAt) => this with { ClosedAt = closedAt };
}

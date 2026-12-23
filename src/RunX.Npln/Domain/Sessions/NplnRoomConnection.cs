using Nn.Npln.Common;

namespace RunX.Npln.Domain.Sessions;

/// <summary>
/// Подключение игрока к службе сессий (поток KeepUserSession). Ранг: порядок прихода в комнату,
/// по нему игра строит таблицы станций, поэтому у каждого игрока свой и младший ранг у хоста.
/// </summary>
public sealed class NplnRoomConnection(string userSessionId, string userName, int rank, DateTimeOffset now)
{
    public string UserSessionId { get; } = userSessionId;

    public string UserName { get; } = userName;

    public int Rank { get; } = rank;

    public DateTimeOffset ConnectedAt { get; } = now;

    public string Team { get; init; } = string.Empty;

    public MapValue? Attributes { get; init; }
}

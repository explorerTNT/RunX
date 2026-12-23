namespace RunX.Npln.Domain.Sessions;

/// <summary>Результат входа: комната и сессии игроков, которые вошли в ней сейчас.</summary>
public sealed record NplnJoinResult(NplnRoom Room, IReadOnlyList<NplnRoomMember> Joined);

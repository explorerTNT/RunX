using Nn.Npln.Matchmaking.V1;

namespace RunX.Npln.Domain.Sessions;

/// <summary>Группа игроков, действующая в одном запросе: вызывающий и те, кого он привёл.</summary>
/// <param name="Caller">Имя игрока, сделавшего запрос.</param>
/// <param name="Seats">Игроки с определениями, в которых стоят конкретные имена.</param>
public sealed record NplnParty(string Caller, IReadOnlyList<(string UserName, UserDefinition Definition)> Seats);

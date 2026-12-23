namespace RunX.Npln.Domain;

/// <summary>
/// Итог матча в том виде, в котором его принимают таблицы лидеров и счётчики.
/// Заполняется из решения судьи матча: идентификатор запроса, игроки и результаты режима.
/// </summary>
public sealed record RecordedVerdict(string RequestId, IReadOnlyList<string> Players)
{
    /// <summary>Золотые икринки кооперативной смены.</summary>
    public long GoldenEggs { get; init; }

    /// <summary>Режим кооператива решения судьи: BigRun, TeamContest и так далее.</summary>
    public string CoopMode { get; init; } = string.Empty;

    /// <summary>Идентификатор смены кооператива.</summary>
    public string ShiftId { get; init; } = string.Empty;

    /// <summary>Идентификатор части события Лиги.</summary>
    public string LeaguePartId { get; init; } = string.Empty;

    /// <summary>Результат команды в событии Лиги.</summary>
    public long TeamScore { get; init; }
}

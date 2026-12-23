using RunX.Npln.Domain;

namespace RunX.Npln.Ports;

/// <summary>Таблицы лидеров: лучший результат каждого игрока по каждой таблице.</summary>
public interface ILeaderboardStore
{
    /// <summary>Записывает результат игрока, если он лучше сохранённого. true, если таблица изменилась.</summary>
    bool Improve(string chart, string userName, long score, DateTimeOffset at);

    /// <summary>Записи таблицы от лучшего результата к худшему; пусто, если таблица неизвестна.</summary>
    IReadOnlyList<LeaderboardEntry> Best(string chart);
}

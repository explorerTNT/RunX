using Nn.Npln.Common;

namespace RunX.Npln.Domain.Sessions;

/// <summary>
/// Итоговый вердикт матча (status 1), который игра ждала от судьи. Поля передаются как их прислала
/// игра: результат команд, личный результат, состав команд и контекст матча.
/// </summary>
public sealed record NplnMatchResult(
    string GameSessionId,
    string ConfigName,
    string RequestId,
    IReadOnlyDictionary<string, Value> Fields);

namespace RunX.ConsoleServices.Domain;

/// <summary>Блок <c>nintendo</c> токена приложения.</summary>
/// <param name="Ai">Идентификатор приложения из запроса.</param>
/// <param name="Av">Версия приложения из запроса.</param>
/// <param name="At">Время выдачи, секунды Unix.</param>
/// <param name="Edi">Идентификатор окружения.</param>
/// <param name="Opp">Политика онлайн-игры: <c>FREE</c>, подписка не требуется.</param>
public sealed record ApplicationTokenNintendo(string Ai, string Av, long At, string Edi, string Opp);

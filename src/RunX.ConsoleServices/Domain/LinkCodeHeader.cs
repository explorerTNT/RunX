namespace RunX.ConsoleServices.Domain;

/// <summary>
/// Заголовок кода привязки: только алгоритм подписи HMAC-SHA256, как у кодов сервера
/// аккаунтов (по открытому описанию обмена заголовок состоит из одного поля <c>alg</c>).
/// </summary>
/// <param name="Alg">Алгоритм подписи, всегда <c>HS256</c>.</param>
public sealed record LinkCodeHeader(string Alg);

namespace RunX.ConsoleServices.Domain;

/// <summary>
/// Заголовок кода привязки: алгоритм подписи HMAC-SHA256 и тип токена. Состав полей
/// как у кодов сервера аккаунтов: только алгоритм и тип.
/// </summary>
/// <param name="Alg">Алгоритм подписи, всегда <c>HS256</c>.</param>
/// <param name="Typ">Тип токена, всегда <c>JWT</c>.</param>
public sealed record LinkCodeHeader(string Alg, string Typ);

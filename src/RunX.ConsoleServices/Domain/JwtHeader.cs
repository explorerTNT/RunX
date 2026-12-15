namespace RunX.ConsoleServices.Domain;

/// <summary>Заголовок токена: адрес набора ключей, идентификатор ключа, тип и алгоритм подписи.</summary>
/// <param name="Jku">Адрес набора ключей, по которому проверяется подпись.</param>
/// <param name="Kid">Идентификатор ключа подписи.</param>
/// <param name="Typ">Тип токена, всегда <c>JWT</c>.</param>
/// <param name="Alg">Алгоритм подписи, всегда <c>RS256</c>.</param>
public sealed record JwtHeader(string Jku, string Kid, string Typ, string Alg);

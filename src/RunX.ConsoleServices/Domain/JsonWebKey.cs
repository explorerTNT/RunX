namespace RunX.ConsoleServices.Domain;

/// <summary>Открытый ключ из набора ключей (JWK).</summary>
/// <param name="Kty">Тип ключа, всегда <c>RSA</c>.</param>
/// <param name="Alg">Алгоритм, всегда <c>RS256</c>.</param>
/// <param name="Kid">Идентификатор ключа, тот же что в заголовке токена.</param>
/// <param name="Use">Назначение, всегда <c>sig</c>.</param>
/// <param name="N">Модуль в base64url без дополнения.</param>
/// <param name="E">Экспонента в base64url без дополнения.</param>
public sealed record JsonWebKey(string Kty, string Alg, string Kid, string Use, string N, string E);

namespace RunX.ConsoleServices.Domain;

/// <summary>Ответ на запрос одного edge-токена (версии API v5-v7).</summary>
/// <param name="ExpiresIn">Срок действия в секундах.</param>
/// <param name="Dtoken">Edge-токен.</param>
public sealed record EdgeTokenResponse(long ExpiresIn, string Dtoken);

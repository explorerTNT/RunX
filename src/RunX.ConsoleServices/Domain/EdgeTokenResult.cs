namespace RunX.ConsoleServices.Domain;

/// <summary>Один edge-токен в ответе версии API v8.</summary>
/// <param name="ClientId">Идентификатор клиента из запроса.</param>
/// <param name="VendorId">Поставщик сети доставки из запроса.</param>
/// <param name="Dtoken">Edge-токен.</param>
/// <param name="ExpiresIn">Срок действия в секундах.</param>
public sealed record EdgeTokenResult(string ClientId, string VendorId, string Dtoken, long ExpiresIn);

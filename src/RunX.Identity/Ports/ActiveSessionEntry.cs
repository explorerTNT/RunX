using RunX.Identity.Domain;

namespace RunX.Identity.Ports;

/// <summary>
/// Сведения о сессии, доступные другим модулям: без хеша токена и других секретов.
/// </summary>
/// <param name="AccountId">Аккаунт, которому выдана сессия.</param>
/// <param name="SessionId">Идентификатор сессии.</param>
/// <param name="Kind">Вид сессии: вход по паролю или устройство.</param>
/// <param name="ExpiresAt">Момент, начиная с которого сессия считается истёкшей.</param>
public sealed record ActiveSessionEntry(AccountId AccountId, ulong SessionId, SessionKind Kind, DateTimeOffset ExpiresAt);

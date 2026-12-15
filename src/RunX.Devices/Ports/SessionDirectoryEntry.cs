using RunX.Identity.Domain;

namespace RunX.Devices.Ports;

/// <summary>
/// Сведения о сессии Identity, доступные Devices: идентификатор, аккаунт и вид.
/// </summary>
/// <param name="SessionId">Идентификатор сессии.</param>
/// <param name="AccountId">Аккаунт, которому выдана сессия.</param>
/// <param name="Kind">Вид сессии.</param>
public sealed record SessionDirectoryEntry(ulong SessionId, AccountId AccountId, SessionKind Kind);

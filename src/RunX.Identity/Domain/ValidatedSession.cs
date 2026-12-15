namespace RunX.Identity.Domain;

/// <summary>
/// Сессия и аккаунт, подтверждённые проверкой токена: сессия не отозвана, не истекла,
/// аккаунт активен.
/// </summary>
/// <param name="Account">Аккаунт, которому выдана сессия.</param>
/// <param name="Session">Сессия с актуальным временем последней активности.</param>
public sealed record ValidatedSession(Account Account, Session Session);

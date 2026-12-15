namespace RunX.Identity.Domain;

/// <summary>
/// Выданная сессия вместе с токеном доступа. Токен показывается клиенту один раз.
/// </summary>
/// <param name="Session">Запись сессии с хешем токена.</param>
/// <param name="Token">Токен доступа для клиента.</param>
public sealed record GrantedSession(Session Session, AccessToken Token);

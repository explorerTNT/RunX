namespace RunX.Identity.Domain;

/// <summary>
/// Результат успешного входа: аккаунт и выданная сессия с токеном доступа.
/// </summary>
/// <param name="Account">Аккаунт, в который выполнен вход.</param>
/// <param name="Session">Выданная сессия.</param>
public sealed record SignInResult(Account Account, GrantedSession Session);

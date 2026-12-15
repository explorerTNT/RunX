using RunX.Identity.Ports;

namespace RunX.Identity;

/// <summary>
/// Набор хранилищ Identity, которые подключаются к модулю: аккаунты, учётные данные,
/// сессии и граница транзакции. Реализации живут в инфраструктуре или в тестах.
/// </summary>
/// <param name="Accounts">Хранилище аккаунтов.</param>
/// <param name="Passwords">Хранилище учётных данных.</param>
/// <param name="Sessions">Хранилище сессий.</param>
/// <param name="UnitOfWork">Граница транзакции.</param>
public sealed record IdentityStores(
    IAccountRepository Accounts,
    IPasswordRepository Passwords,
    ISessionRepository Sessions,
    IIdentityUnitOfWork UnitOfWork);

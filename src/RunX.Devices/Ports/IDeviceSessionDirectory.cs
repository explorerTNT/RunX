using RunX.Identity.Domain;

namespace RunX.Devices.Ports;

/// <summary>
/// Каталог сессий Identity для Devices: проверяет, что сессия действующая (не отозвана,
/// не истекла, аккаунт активен) и принадлежит аккаунту. Нужен привязке, которая требует
/// сессию входа по паролю, и отделяет Devices от внутренностей Identity: модуль работает
/// с идентификатором сессии, а не с её хранилищем.
/// </summary>
/// <remarks>
/// Отзыв сессий устройства идёт не через этот порт, а через <c>ISessionIssuer.RevokeAsync</c>
/// по идентификаторам из <see cref="IDeviceSessionStore"/>: выдачу и отзыв сессий для других
/// модулей выполняет Identity, и она же пишет их в свой аудит. Реализация каталога читает
/// сессии Identity и находится в инфраструктуре или в тестах.
/// </remarks>
public interface IDeviceSessionDirectory
{
    /// <summary>
    /// Находит действующую сессию аккаунта по идентификатору или возвращает null:
    /// сессия неизвестна, чужая, отозвана, истекла или аккаунт не активен.
    /// </summary>
    ValueTask<SessionDirectoryEntry?> FindActiveAsync(AccountId accountId, ulong sessionId, CancellationToken cancellationToken);
}

using RunX.Identity.Domain;

namespace RunX.Identity.Ports;

/// <summary>Порт хранилища хеша пароля аккаунта: чтение, запись, удаление.</summary>
public interface IPasswordRepository
{
    /// <summary>Возвращает учётные данные аккаунта или null, если пароль не задан или удалён.</summary>
    Task<PasswordCredential?> FindByAccountIdAsync(AccountId accountId, CancellationToken cancellationToken);

    /// <summary>Записывает учётные данные аккаунта, заменяя прежние.</summary>
    Task SaveAsync(PasswordCredential credential, CancellationToken cancellationToken);

    /// <summary>Удаляет учётные данные аккаунта. Отсутствующие данные не считаются ошибкой.</summary>
    Task DeleteAsync(AccountId accountId, CancellationToken cancellationToken);
}

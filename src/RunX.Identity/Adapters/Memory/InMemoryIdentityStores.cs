namespace RunX.Identity.Adapters.Memory;

/// <summary>
/// Набор хранилищ Identity в памяти процесса: аккаунты, хеши паролей, сессии и граница
/// транзакции без транзакции. Один экземпляр набора на процесс, все хранилища потокобезопасны.
/// </summary>
/// <remarks>
/// Временное решение на время, пока в RunX.Infrastructure нет хранилища на PostgreSQL:
/// после остановки процесса аккаунты и сессии исчезают. Предназначено для локального
/// запуска и проверок на консоли, а не для публичного сервиса.
/// </remarks>
public static class InMemoryIdentityStores
{
    /// <summary>Создает пустой набор хранилищ в памяти.</summary>
    public static IdentityStores Create()
    {
        var unitOfWork = new InMemoryIdentityUnitOfWork();
        return new IdentityStores(
            new InMemoryAccountRepository(),
            new InMemoryPasswordRepository(),
            new InMemorySessionRepository(TimeProvider.System),
            unitOfWork);
    }
}

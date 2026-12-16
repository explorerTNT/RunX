using RunX.ConsoleServices.Domain;

namespace RunX.ConsoleServices.Ports;

/// <summary>
/// Порт хранилища кодов авторизации сервера аккаунтов. Код ищется по хешу значения,
/// которое консоль получила в адресе возврата и присылает в обмен на токены. Коды
/// действуют десять минут и расходуются за один обмен.
/// </summary>
/// <remarks>
/// Временная реализация хранит коды в памяти процесса. Боевая реализация будет
/// в RunX.Infrastructure на PostgreSQL.
/// </remarks>
public interface IAuthorizationCodeStore
{
    /// <summary>Сохраняет код, заменяя прежнюю запись с тем же хешем.</summary>
    Task SaveAsync(AuthorizationCode code, CancellationToken cancellationToken);

    /// <summary>
    /// Возвращает код по хешу значения, не расходуя его, или null, если кода нет или его срок истёк.
    /// </summary>
    Task<AuthorizationCode?> FindAsync(string codeHash, CancellationToken cancellationToken);

    /// <summary>
    /// Изымает код по хешу значения: повторный вызов с тем же хешем возвращает null.
    /// Возвращает null, если кода нет или его срок истёк.
    /// </summary>
    Task<AuthorizationCode?> TakeAsync(string codeHash, CancellationToken cancellationToken);
}

using RunX.ConsoleServices.Domain;

namespace RunX.ConsoleServices.Ports;

/// <summary>
/// Порт хранилища кодов привязки консоли. Код это случайная строка, которую консоль получает
/// из адреса возврата и присылает в обмен на токены; запись ищется по хешу значения. Коды
/// действуют сутки и обмениваются многократно, пока не истекли: консоль повторяет обмен при сбое сети.
/// </summary>
/// <remarks>
/// Временная реализация хранит коды в памяти процесса, вместе с аккаунтами RunX. Боевая реализация
/// будет в RunX.Infrastructure на PostgreSQL.
/// </remarks>
public interface ILinkCodeStore
{
    /// <summary>Сохраняет запись, заменяя прежнюю запись с тем же хешем.</summary>
    Task SaveAsync(AccountLinkCodeEntry entry, CancellationToken cancellationToken);

    /// <summary>
    /// Возвращает запись по хешу значения или null, если кода нет или его срок истёк.
    /// </summary>
    Task<AccountLinkCodeEntry?> FindActiveAsync(string codeHash, CancellationToken cancellationToken);
}

using RunX.Identity.Domain;

namespace RunX.Identity.Ports;

/// <summary>
/// Сведения об аккаунте, доступные другим модулям: идентификатор и ник для показа.
/// </summary>
/// <param name="AccountId">Идентификатор аккаунта.</param>
/// <param name="Nickname">Ник в форме для показа.</param>
public sealed record AccountDirectoryEntry(AccountId AccountId, string Nickname);

/// <summary>
/// Порт доступа других модулей к аккаунтам. Отдаёт только аккаунты в состоянии «активен».
/// </summary>
public interface IAccountDirectory
{
    /// <summary>Находит активный аккаунт по идентификатору или возвращает null.</summary>
    ValueTask<AccountDirectoryEntry?> FindActiveAsync(AccountId accountId, CancellationToken cancellationToken);
}

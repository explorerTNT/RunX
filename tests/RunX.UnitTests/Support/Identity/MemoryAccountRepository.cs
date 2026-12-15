using RunX.Identity.Domain;
using RunX.Identity.Ports;

namespace RunX.UnitTests.Support.Identity;

/// <summary>
/// Хранилище аккаунтов в памяти: поиск по идентификатору и нику, страница списка,
/// добавление с проверкой уникальности и обновление с проверкой версии.
/// Не потокобезопасно: предназначено для тестов.
/// </summary>
internal sealed class MemoryAccountRepository : IAccountRepository
{
    private readonly MemoryUnitOfWork? _log;
    private readonly List<Account> _accounts = [];

    /// <summary>Создаёт пустое хранилище. <paramref name="log"/> получает записи об операциях.</summary>
    public MemoryAccountRepository(MemoryUnitOfWork? log = null)
    {
        _log = log;
    }

    /// <summary>true, если следующий вызов <see cref="TryAddAsync"/> должен отклонить добавление (гонка регистрации).</summary>
    public bool RejectNextAdd { get; set; }

    /// <summary>Вызывается перед проверкой версии в <see cref="UpdateAsync"/>: имитирует конкурентное изменение.</summary>
    public Action? BeforeUpdate { get; set; }

    /// <summary>Имитирует конкурентное изменение: увеличивает версию сохранённого аккаунта на единицу.</summary>
    public void BumpVersion(AccountId accountId)
    {
        var index = _accounts.FindIndex(account => account.Id == accountId);
        if (index >= 0)
        {
            var current = _accounts[index];
            _accounts[index] = current.WithPasswordChanged(current.UpdatedAt);
        }
    }

    /// <summary>Сохранённые аккаунты.</summary>
    public IReadOnlyList<Account> Accounts => _accounts;

    /// <inheritdoc />
    public Task<Account?> FindByIdAsync(AccountId accountId, CancellationToken cancellationToken) =>
        Task.FromResult(_accounts.FirstOrDefault(account => account.Id == accountId));

    /// <inheritdoc />
    public Task<Account?> FindByNicknameAsync(string normalizedNickname, CancellationToken cancellationToken) =>
        Task.FromResult(_accounts.FirstOrDefault(account => account.Nickname.Normalized == normalizedNickname));

    /// <inheritdoc />
    public Task<IReadOnlyList<Account>> ListAsync(int offset, int limit, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Account>>(
            _accounts.OrderBy(account => account.Id.Value).Skip(offset).Take(limit).ToArray());

    /// <inheritdoc />
    public Task<bool> TryAddAsync(Account account, CancellationToken cancellationToken)
    {
        _log?.Record("accounts.add");
        var taken = RejectNextAdd
            || _accounts.Any(existing => existing.Id == account.Id || existing.Nickname == account.Nickname);
        if (taken)
        {
            return Task.FromResult(false);
        }

        _accounts.Add(account);
        return Task.FromResult(true);
    }

    /// <inheritdoc />
    public Task<bool> UpdateAsync(Account account, long expectedVersion, CancellationToken cancellationToken)
    {
        _log?.Record("accounts.update");
        BeforeUpdate?.Invoke();
        var index = _accounts.FindIndex(existing => existing.Id == account.Id);
        if (index < 0 || _accounts[index].Version != expectedVersion)
        {
            return Task.FromResult(false);
        }

        _accounts[index] = account;
        return Task.FromResult(true);
    }
}

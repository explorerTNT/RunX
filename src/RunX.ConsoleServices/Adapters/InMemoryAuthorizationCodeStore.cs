using RunX.ConsoleServices.Domain;
using RunX.ConsoleServices.Ports;

namespace RunX.ConsoleServices.Adapters;

/// <summary>
/// Коды авторизации в памяти процесса. Коды живут десять минут, поэтому хранятся
/// в порядке выдачи: истёкшие удаляются с головы очереди при каждом сохранении и поиске.
/// Изъятие кода выполняется под одной блокировкой с поиском: повторный обмен того же
/// кода всегда получает отказ. Число кодов ограничено, чтобы поток запросов не занял
/// всю память. Потокобезопасно.
/// </summary>
public sealed class InMemoryAuthorizationCodeStore : IAuthorizationCodeStore
{
    /// <summary>Наибольшее число кодов в памяти. При превышении самые старые вытесняются.</summary>
    public const int MaxCodes = 100_000;

    private readonly object _gate = new();
    private readonly TimeProvider _clock;
    private readonly Dictionary<string, AuthorizationCode> _codes = new(StringComparer.Ordinal);
    private readonly Queue<string> _order = new();

    /// <summary>Создаёт пустое хранилище с часами для поиска истёкших кодов.</summary>
    public InMemoryAuthorizationCodeStore(TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        _clock = clock;
    }

    /// <summary>Число кодов в памяти.</summary>
    public int Count
    {
        get
        {
            lock (_gate)
            {
                return _codes.Count;
            }
        }
    }

    /// <inheritdoc />
    public Task SaveAsync(AuthorizationCode code, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(code);
        cancellationToken.ThrowIfCancellationRequested();

        lock (_gate)
        {
            RemoveExpired(_clock.GetUtcNow());
            if (_codes.TryAdd(code.CodeHash, code))
            {
                _order.Enqueue(code.CodeHash);
            }
            else
            {
                _codes[code.CodeHash] = code;
            }

            while (_codes.Count > MaxCodes)
            {
                _codes.Remove(_order.Dequeue());
            }
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<AuthorizationCode?> FindAsync(string codeHash, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(codeHash);
        cancellationToken.ThrowIfCancellationRequested();

        lock (_gate)
        {
            var now = _clock.GetUtcNow();
            RemoveExpired(now);
            if (_codes.TryGetValue(codeHash, out var code) && !code.IsExpiredAt(now))
            {
                return Task.FromResult<AuthorizationCode?>(code);
            }
        }

        return Task.FromResult<AuthorizationCode?>(null);
    }

    /// <inheritdoc />
    public Task<AuthorizationCode?> TakeAsync(string codeHash, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(codeHash);
        cancellationToken.ThrowIfCancellationRequested();

        lock (_gate)
        {
            var now = _clock.GetUtcNow();
            RemoveExpired(now);
            if (_codes.Remove(codeHash, out var code) && !code.IsExpiredAt(now))
            {
                return Task.FromResult<AuthorizationCode?>(code);
            }
        }

        return Task.FromResult<AuthorizationCode?>(null);
    }

    // Срок у всех кодов одинаковый, поэтому очередь идёт в порядке истечения.
    private void RemoveExpired(DateTimeOffset now)
    {
        while (_order.TryPeek(out var oldest))
        {
            if (_codes.TryGetValue(oldest, out var code) && !code.IsExpiredAt(now))
            {
                break;
            }

            _order.Dequeue();
            _codes.Remove(oldest);
        }
    }
}

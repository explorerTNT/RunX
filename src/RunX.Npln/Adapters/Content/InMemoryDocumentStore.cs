using RunX.Npln.Domain;
using RunX.Npln.Domain.Content;
using RunX.Npln.Ports.Content;

namespace RunX.Npln.Adapters.Content;

/// <summary>
/// Документы в памяти процесса: на время проверки консоли, позже порт закроет PostgreSQL.
/// Каждая операция выполняется под одной блокировкой, поэтому фиксация и изменение документа атомарны:
/// читатель никогда не видит половину фиксации. Счётчики вложений поддерживаются при каждом изменении,
/// чтобы проверка пределов не перебирала хранилище.
/// </summary>
public sealed class InMemoryDocumentStore(TimeProvider clock) : INplnDocumentStore, INplnDocumentState
{
    private readonly object _gate = new();
    private readonly Dictionary<string, NplnDocumentEntry> _player = new(StringComparer.Ordinal);
    private readonly Dictionary<string, NplnStoredDocument> _saves = new(StringComparer.Ordinal);
    private readonly Dictionary<string, long> _attachmentBytesByOwner = new(StringComparer.Ordinal);
    private long _attachmentBytes;

    public Task<NplnStoredDocument?> FindAsync(NplnDocumentArea area, string path, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            return Task.FromResult(area == NplnDocumentArea.Save ? _saves.GetValueOrDefault(path) : _player.GetValueOrDefault(path)?.Document);
        }
    }

    public Task<NplnDocumentEntry> EntryAsync(string path, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            return Task.FromResult(_player.GetValueOrDefault(path) ?? NplnDocumentEntry.Absent);
        }
    }

    public Task<NplnQuery.Outcome> QueryAsync(NplnQuery query, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            return Task.FromResult(NplnQueryEngine.Run(query, _player.Values.Select(entry => entry.Document).OfType<NplnStoredDocument>().ToArray()));
        }
    }

    public Task<NplnCommitPlan> CommitAsync(string caller, IReadOnlyList<NplnDocumentWrite> writes, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            var plan = NplnDocumentCommit.Plan(this, caller, writes, clock.GetUtcNow());
            foreach (var (path, entry) in plan.Changes)
            {
                Set(path, entry);
            }

            return Task.FromResult(plan);
        }
    }

    public Task<NplnStoredDocument?> ModifyAsync(NplnDocumentArea area, string path, Func<NplnStoredDocument?, DateTimeOffset, NplnStoredDocument?> change, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            var now = clock.GetUtcNow();
            if (area == NplnDocumentArea.Save)
            {
                var save = _saves.GetValueOrDefault(path);
                var next = change(save, now) ?? save;
                if (next is not null)
                {
                    _saves[path] = next;
                }

                return Task.FromResult(next);
            }

            var entry = _player.GetValueOrDefault(path) ?? NplnDocumentEntry.Absent;
            var changed = change(entry.Document, now);
            if (changed is not null)
            {
                Set(path, entry with { Document = path == changed.Path ? changed : changed with { Path = path } });
            }

            return Task.FromResult(changed ?? entry.Document);
        }
    }

    public Task<bool> RemoveAsync(NplnDocumentArea area, string path, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            if (area == NplnDocumentArea.Save)
            {
                return Task.FromResult(_saves.Remove(path));
            }

            if (!_player.ContainsKey(path))
            {
                return Task.FromResult(false);
            }

            Set(path, NplnDocumentEntry.Absent);
            return Task.FromResult(true);
        }
    }

    NplnDocumentEntry INplnDocumentState.Find(string path) => _player.GetValueOrDefault(path) ?? NplnDocumentEntry.Absent;

    int INplnDocumentState.Count => _player.Count;

    long INplnDocumentState.AttachmentBytesTotal => _attachmentBytes;

    long INplnDocumentState.AttachmentBytesOf(string userName) => _attachmentBytesByOwner.GetValueOrDefault(userName);

    /// <summary>Заменяет запись и пересчитывает размер вложений. Вызывается под блокировкой.</summary>
    private void Set(string path, NplnDocumentEntry entry)
    {
        if (_player.TryGetValue(path, out var before))
        {
            Count(-before.AttachmentSize, NplnDocumentAccess.UserOf(path) ?? before.Owner);
        }

        if (entry.IsEmpty)
        {
            _player.Remove(path);
            return;
        }

        _player[path] = entry;
        Count(entry.AttachmentSize, NplnDocumentAccess.UserOf(path) ?? entry.Owner);
    }

    private void Count(long bytes, string? owner)
    {
        _attachmentBytes += bytes;
        if (owner is not null && bytes != 0)
        {
            _attachmentBytesByOwner[owner] = _attachmentBytesByOwner.GetValueOrDefault(owner) + bytes;
        }
    }
}

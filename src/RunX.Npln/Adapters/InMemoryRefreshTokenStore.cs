using System.Collections.Concurrent;
using RunX.Npln.Domain;
using RunX.Npln.Ports;

namespace RunX.Npln.Adapters;

/// <summary>Токены обновления в памяти процесса. Для проверки на консоли достаточно, для публикации нужен PostgreSQL.</summary>
public sealed class InMemoryRefreshTokenStore : INplnRefreshTokenStore
{
    private readonly ConcurrentDictionary<string, NplnRefreshSession> _sessions = new(StringComparer.Ordinal);

    public Task<NplnRefreshSession?> TakeAsync(string refreshToken, CancellationToken cancellationToken)
    {
        _sessions.TryRemove(refreshToken, out var session);
        return Task.FromResult(session);
    }

    public Task SaveAsync(string refreshToken, NplnRefreshSession session, CancellationToken cancellationToken)
    {
        _sessions[refreshToken] = session;
        return Task.CompletedTask;
    }
}

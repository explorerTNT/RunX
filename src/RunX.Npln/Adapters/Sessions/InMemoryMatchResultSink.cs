using System.Collections.Concurrent;
using RunX.Npln.Domain.Sessions;
using RunX.Npln.Ports.Sessions;

namespace RunX.Npln.Adapters.Sessions;

/// <summary>
/// Приёмник результатов по умолчанию: держит последние вердикты в памяти процесса. Настоящий
/// потребитель регистрирует свою реализацию порта вместо него.
/// </summary>
public sealed class InMemoryMatchResultSink : INplnMatchResultSink
{
    private const int Kept = 64;

    private readonly ConcurrentQueue<NplnMatchResult> _results = new();

    public int Accepted { get; private set; }

    public IReadOnlyList<NplnMatchResult> Recent => _results.ToArray();

    public Task AcceptAsync(NplnMatchResult result, CancellationToken cancellationToken)
    {
        _results.Enqueue(result);
        while (_results.Count > Kept && _results.TryDequeue(out _))
        {
        }

        Accepted++;
        return Task.CompletedTask;
    }
}

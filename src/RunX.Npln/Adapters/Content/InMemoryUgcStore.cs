using RunX.Npln.Domain;
using RunX.Npln.Domain.Content;
using RunX.Npln.Ports.Content;

namespace RunX.Npln.Adapters.Content;

/// <summary>
/// Пользовательский контент в памяти процесса: короткие имена документов, индекс площади, коды
/// сценариев и повторов, теги отрядов и жалобы. Операции атомарны: каждая идёт под одной блокировкой.
/// Индекс площади и список жалоб ограничены, поэтому память не растёт без предела.
/// </summary>
public sealed class InMemoryUgcStore : INplnUgcStore
{
    private readonly object _gate = new();
    private readonly Dictionary<string, NplnShortAlias> _aliases = new(StringComparer.Ordinal);
    private readonly Dictionary<string, NplnPlazaEntry> _plaza = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _scenarios = new(StringComparer.Ordinal);
    private readonly Dictionary<string, NplnReplayCode> _replays = new(StringComparer.Ordinal);
    private readonly Dictionary<string, NplnLeagueTag> _tags = new(StringComparer.Ordinal);
    private readonly List<NplnScreeningReport> _reports = [];

    public Task<NplnShortAlias?> FindShortAliasAsync(string code, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            return Task.FromResult(_aliases.GetValueOrDefault(code));
        }
    }

    public Task SaveShortAliasAsync(NplnShortAlias alias, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            _aliases[alias.Code] = alias;
            return Task.CompletedTask;
        }
    }

    public Task<IReadOnlyList<NplnPlazaEntry>> ListPlazaAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            return Task.FromResult<IReadOnlyList<NplnPlazaEntry>>(_plaza.Values.ToArray());
        }
    }

    public Task<NplnPlazaEntry?> UpdatePlazaAsync(string path, Func<NplnPlazaEntry?, NplnPlazaEntry?> change, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            var next = change(_plaza.GetValueOrDefault(path));
            if (next is null)
            {
                return Task.FromResult(_plaza.GetValueOrDefault(path));
            }

            _plaza[path] = next;
            if (_plaza.Count > NplnContentLimits.PlazaIndex)
            {
                var kept = NplnPlazaSelection.Fit(_plaza.Values, NplnContentLimits.PlazaIndex);
                _plaza.Clear();
                foreach (var entry in kept)
                {
                    _plaza[entry.Path] = entry;
                }
            }

            return Task.FromResult<NplnPlazaEntry?>(next);
        }
    }

    public Task<string?> FindScenarioAsync(string code, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            return Task.FromResult(_scenarios.GetValueOrDefault(code));
        }
    }

    public Task SaveScenarioAsync(string code, string path, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            _scenarios[code] = path;
            return Task.CompletedTask;
        }
    }

    public Task<NplnReplayCode?> FindReplayAsync(string code, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            return Task.FromResult(_replays.GetValueOrDefault(code));
        }
    }

    public Task<NplnReplayCode> ReplayOrAddAsync(NplnReplayCode candidate, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            if (_replays.TryGetValue(candidate.Code, out var existing) && existing.Path == candidate.Path)
            {
                return Task.FromResult(existing);
            }

            _replays[candidate.Code] = candidate;
            return Task.FromResult(candidate);
        }
    }

    public Task<NplnLeagueTag?> FindTagAsync(string id, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            return Task.FromResult(_tags.GetValueOrDefault(id));
        }
    }

    public Task<NplnLeagueTag> TagOrAddAsync(NplnLeagueTag candidate, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            if (_tags.TryGetValue(candidate.Id, out var existing))
            {
                return Task.FromResult(existing);
            }

            _tags[candidate.Id] = candidate;
            return Task.FromResult(candidate);
        }
    }

    public Task AddReportAsync(NplnScreeningReport report, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            _reports.Add(report);
            if (_reports.Count > NplnContentLimits.ReportsKept)
            {
                _reports.RemoveRange(0, _reports.Count - NplnContentLimits.ReportsKept);
            }

            return Task.CompletedTask;
        }
    }

    public Task<IReadOnlyList<NplnScreeningReport>> ListReportsAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            return Task.FromResult<IReadOnlyList<NplnScreeningReport>>(_reports.ToArray());
        }
    }
}

using RunX.ConsoleServices.Ports;
using RunX.Npln.Domain;
using RunX.Npln.Ports;

namespace RunX.Npln.Adapters;

/// <summary>Игроки, входившие в тенант с момента запуска сервера.</summary>
public sealed class InMemoryUserRegistry(IConsoleDigest digest) : INplnUserRegistry
{
    private readonly object _gate = new();
    private readonly Dictionary<string, NplnPlayer> _byName = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _nameByExternalId = new(StringComparer.Ordinal);
    private readonly Dictionary<long, string> _nameByShortId = new();

    public void Remember(NplnPlayer player)
    {
        lock (_gate)
        {
            _byName[player.UserName] = player;
            _nameByExternalId[player.ExternalId] = player.UserName;
            _nameByShortId[ShortId(player.UserName)] = player.UserName;
        }
    }

    public NplnPlayer? FindByUserName(string userName)
    {
        lock (_gate)
        {
            return _byName.GetValueOrDefault(userName);
        }
    }

    public NplnPlayer? FindByExternalId(string externalId)
    {
        lock (_gate)
        {
            return _nameByExternalId.TryGetValue(externalId, out var name) ? _byName.GetValueOrDefault(name) : null;
        }
    }

    public NplnPlayer? FindByShortId(long shortId)
    {
        lock (_gate)
        {
            return _nameByShortId.TryGetValue(shortId, out var name) ? _byName.GetValueOrDefault(name) : null;
        }
    }

    public long ShortId(string userName) => NplnNames.ShortId(userName, digest);
}

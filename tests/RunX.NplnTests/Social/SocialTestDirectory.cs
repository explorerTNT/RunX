using RunX.ConsoleServices.Adapters;
using RunX.Npln.Domain;
using RunX.Npln.Ports;

namespace RunX.NplnTests.Social;

/// <summary>Справочник игроков с графом друзей, который тест меняет на ходу: у настоящего RunX графа друзей пока нет.</summary>
public sealed class SocialTestDirectory : INplnPlayerDirectory
{
    private readonly object _gate = new();
    private readonly Dictionary<string, string[]> _friends = new(StringComparer.Ordinal);

    public void SetFriends(string userName, params string[] friendExternalIds)
    {
        lock (_gate)
        {
            _friends[userName] = friendExternalIds;
        }
    }

    public static string UserNameOf(string externalId) => NplnNames.UserId(externalId, new SystemConsoleDigest());

    public Task<NplnPlayer?> FindByExternalIdAsync(string externalId, CancellationToken cancellationToken)
    {
        var userName = UserNameOf(externalId);
        return Task.FromResult<NplnPlayer?>(new NplnPlayer(userName, NplnNames.AccountId(userName), externalId, "Игрок"));
    }

    public Task<NplnPlayer?> FindByUserNameAsync(string userName, CancellationToken cancellationToken) => Task.FromResult<NplnPlayer?>(null);

    public async Task<IReadOnlyList<NplnPlayer>> ListFriendsAsync(string userName, CancellationToken cancellationToken)
    {
        string[] friends;
        lock (_gate)
        {
            friends = _friends.GetValueOrDefault(userName) ?? [];
        }

        var players = new List<NplnPlayer>(friends.Length);
        foreach (var externalId in friends)
        {
            players.Add((await FindByExternalIdAsync(externalId, cancellationToken))!);
        }

        return players;
    }
}

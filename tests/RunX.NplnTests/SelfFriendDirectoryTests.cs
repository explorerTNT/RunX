using RunX.ConsoleServices.Adapters;
using RunX.Npln.Adapters;
using RunX.Npln.Domain;
using RunX.Npln.Ports;

namespace RunX.NplnTests;

/// <summary>Игрок без друзей получает единственную запись друга, самого себя; непустой список не меняется.</summary>
public sealed class SelfFriendDirectoryTests
{
    private static readonly NplnPlayer Self = new("u-self", "a-asef", "0123456789abcdef", "Игрок");
    private static readonly NplnPlayer Friend = new("u-friend", "a-ariend", "fedcba9876543210", "Друг");

    [Fact]
    public async Task NoFriends_ReturnsThePlayerItself()
    {
        var directory = new SelfFriendDirectory(new Stub([]), Registry(Self));

        var friends = await directory.ListFriendsAsync(Self.UserName, CancellationToken.None);

        Assert.Equal([Self], friends);
    }

    [Fact]
    public async Task WithFriends_ReturnsThemUnchanged()
    {
        var directory = new SelfFriendDirectory(new Stub([Friend]), Registry(Self));

        var friends = await directory.ListFriendsAsync(Self.UserName, CancellationToken.None);

        Assert.Equal([Friend], friends);
    }

    [Fact]
    public async Task UnknownPlayer_ReturnsEmptyList()
    {
        var directory = new SelfFriendDirectory(new Stub([]), Registry(Self));

        var friends = await directory.ListFriendsAsync("u-nobody", CancellationToken.None);

        Assert.Empty(friends);
    }

    private static InMemoryUserRegistry Registry(params NplnPlayer[] players)
    {
        var registry = new InMemoryUserRegistry(new SystemConsoleDigest());
        foreach (var player in players)
        {
            registry.Remember(player);
        }

        return registry;
    }

    private sealed class Stub(IReadOnlyList<NplnPlayer> friends) : INplnPlayerDirectory
    {
        public Task<NplnPlayer?> FindByExternalIdAsync(string externalId, CancellationToken cancellationToken) =>
            Task.FromResult<NplnPlayer?>(null);

        public Task<NplnPlayer?> FindByUserNameAsync(string userName, CancellationToken cancellationToken) =>
            Task.FromResult<NplnPlayer?>(null);

        public Task<IReadOnlyList<NplnPlayer>> ListFriendsAsync(string userName, CancellationToken cancellationToken) =>
            Task.FromResult(friends);
    }
}

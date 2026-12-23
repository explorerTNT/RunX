using Google.Protobuf.WellKnownTypes;
using Nn.Npln.Friends.V1;
using FriendsClient = Nn.Npln.Friends.V1.Friends.FriendsClient;

namespace RunX.NplnTests.Social;

/// <summary>
/// nn.npln.friends.v1.Friends глазами консоли: списки отвечают даже пустыми, а поток друзей не превышает
/// бюджет байт и держится до конца сессии.
/// </summary>
public sealed class FriendsServiceTests
{
    private const int Budget = 4096;

    private static readonly TimeSpan Soon = TimeSpan.FromSeconds(5);

    private static readonly TimeSpan NoTimer = TimeSpan.FromSeconds(30);

    [Fact]
    public async Task ListCalls_AnswerEvenEmpty_WithOrWithoutToken()
    {
        var context = await SocialTestServer.StartAsync();
        await using var _ = context.Server;
        var me = await context.SignInFirstAsync();
        context.Directory.SetFriends(me.UserName, SocialTestContext.SecondProfile);
        var bob = SocialTestDirectory.UserNameOf(SocialTestContext.SecondProfile);
        using var channel = context.CreateChannel();
        var client = new FriendsClient(channel);

        using var activate = client.ActivateUserAsync(new ActivateUserRequest { Name = "tenants/current/users/" + me.UserName }, me.Metadata);
        Assert.Equal("Unary", (await activate.ResponseHeadersAsync).GetValue("npln-grpc-type"));
        await activate;

        var friends = await client.ListFriendUsersAsync(new ListFriendUsersRequest { Parent = "tenants/current/users/" + me.UserName }, me.Metadata);
        var friend = Assert.Single(friends.FriendUsers);
        Assert.Equal(NplnTestServer.TenantResource + "/users/" + me.UserName + "/friendUsers/" + bob, friend.Name);
        Assert.Equal(NplnTestServer.TenantResource + "/users/" + bob, friend.FriendUser_);
        Assert.Equal(SocialTestContext.SecondProfile, friend.NsaId);
        Assert.Empty(friends.NextPageToken);
        // Присутствие в обе стороны, как между настоящими друзьями: иначе клиент считает друга без присутствия.
        Assert.True(friend.Relationship.PresenceDeliverable);
        Assert.True(friend.Relationship.PresenceReceivable);

        var blocked = await client.ListBlockingUsersAsync(new ListBlockingUsersRequest(), me.Metadata);
        Assert.Empty(blocked.BlockingUsers);

        // Без токена вызовы не отказывают: отказ читается как неготовность сессии.
        var anonymousFriends = await client.ListFriendUsersAsync(new ListFriendUsersRequest(), NplnTestServer.TenantMetadata());
        Assert.Empty(anonymousFriends.FriendUsers);
        Assert.Empty((await client.ListBlockingUsersAsync(new ListBlockingUsersRequest(), NplnTestServer.TenantMetadata())).BlockingUsers);
        await client.ActivateUserAsync(new ActivateUserRequest(), NplnTestServer.TenantMetadata());
    }

    [Fact]
    public async Task SubscribeFriendUsers_FriendlessPlayer_ContractOnlyAndStreamHeld()
    {
        var context = await SocialTestServer.StartAsync(options =>
        {
            options.FriendBeat = TimeSpan.FromMilliseconds(150);
            options.FriendSnapshotInterval = TimeSpan.FromMilliseconds(400);
            options.FriendChangePollInterval = TimeSpan.FromMilliseconds(100);
        });
        await using var _ = context.Server;
        var me = await context.SignInFirstAsync();
        using var channel = context.CreateChannel();
        using var call = new FriendsClient(channel).SubscribeFriendUsers(new SubscribeFriendUsersRequest { User = "tenants/current/users/" + me.UserName }, me.Metadata);

        Assert.Equal("ServerStreaming", (await call.ResponseHeadersAsync).GetValue("npln-grpc-type"));
        var reader = new SocialStreamReader<SubscribeFriendUsersResponse>(call.ResponseStream);

        // Игрок без друзей получает сообщение только с контрактом удержания: правдиво подставить нечего.
        var opening = await reader.NextAsync(Soon);
        Assert.Equal(TimeSpan.FromSeconds(50), opening.KeepAliveInterval.ToTimeSpan());
        Assert.Empty(opening.FriendAccounts);
        Assert.Empty(opening.BlockingAccounts);

        // Поток не закрывается: удержание и принудительный снимок идут дальше той же формы.
        var held = await reader.CollectAsync(TimeSpan.FromSeconds(2));
        Assert.True(held.Count >= 2, "поток друзей не держится");
        Assert.All(held, message =>
        {
            Assert.Equal(TimeSpan.FromSeconds(50), message.KeepAliveInterval.ToTimeSpan());
            Assert.Empty(message.FriendAccounts);
        });
    }

    [Fact]
    public async Task SubscribeFriendUsers_ManyFriends_SplitUnderByteBudget()
    {
        var context = await SocialTestServer.StartAsync(options =>
        {
            options.FriendBeat = NoTimer;
            options.FriendSnapshotInterval = TimeSpan.FromSeconds(20);
            options.FriendChangePollInterval = NoTimer;
        });
        await using var _ = context.Server;
        var me = await context.SignInFirstAsync();
        var ids = Enumerable.Range(0, 150).Select(index => "00112233445566" + index.ToString("x4", System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        context.Directory.SetFriends(me.UserName, ids);
        using var channel = context.CreateChannel();
        using var call = new FriendsClient(channel).SubscribeFriendUsers(new SubscribeFriendUsersRequest(), me.Metadata);
        var reader = new SocialStreamReader<SubscribeFriendUsersResponse>(call.ResponseStream);

        var messages = new List<SubscribeFriendUsersResponse>();
        var seen = new HashSet<string>();
        while (seen.Count < ids.Length)
        {
            var message = await reader.NextAsync(Soon);
            messages.Add(message);
            foreach (var account in message.FriendAccounts)
            {
                seen.Add(account.NsaId);
            }
        }

        // Весь список одним сообщением обрывает разборщик площадки: сообщения делятся по бюджету.
        Assert.True(messages.Count >= 2, "150 друзей ушли одним сообщением");
        foreach (var account in messages.SelectMany(message => message.FriendAccounts))
        {
            var user = Assert.Single(account.Users);
            Assert.Equal(NplnTestServer.TenantResource + "/users/" + me.UserName + "/friendUsers/" + SocialTestDirectory.UserNameOf(account.NsaId), user.Name);
            Assert.Equal(NplnTestServer.TenantResource + "/users/" + SocialTestDirectory.UserNameOf(account.NsaId), user.FriendUser_);
        }

        for (var index = 0; index < messages.Count; index++)
        {
            var accountsOnly = new SubscribeFriendUsersResponse();
            accountsOnly.FriendAccounts.AddRange(messages[index].FriendAccounts);
            Assert.True(accountsOnly.CalculateSize() <= Budget, "сообщение друзей выходит за бюджет байт");
            if (index == 0)
            {
                Assert.Equal(TimeSpan.FromSeconds(50), messages[index].KeepAliveInterval.ToTimeSpan());
            }
            else
            {
                Assert.Null(messages[index].KeepAliveInterval);
            }
        }
    }

    [Fact]
    public async Task SubscribeFriendUsers_ResendsFullSnapshotOnSchedule()
    {
        var context = await SocialTestServer.StartAsync(options =>
        {
            options.FriendBeat = NoTimer;
            options.FriendSnapshotInterval = TimeSpan.FromMilliseconds(400);
            options.FriendChangePollInterval = NoTimer;
        });
        await using var _ = context.Server;
        var me = await context.SignInFirstAsync();
        context.Directory.SetFriends(me.UserName, SocialTestContext.SecondProfile);
        using var channel = context.CreateChannel();
        using var call = new FriendsClient(channel).SubscribeFriendUsers(new SubscribeFriendUsersRequest(), me.Metadata);
        var reader = new SocialStreamReader<SubscribeFriendUsersResponse>(call.ResponseStream);

        Assert.Equal(SocialTestContext.SecondProfile, Assert.Single((await reader.NextAsync(Soon)).FriendAccounts).NsaId);
        // Принудительный снимок приходит и без изменений, с тем же контрактом удержания.
        var forced = await reader.NextAsync(Soon);
        Assert.Equal(SocialTestContext.SecondProfile, Assert.Single(forced.FriendAccounts).NsaId);
        Assert.Equal(TimeSpan.FromSeconds(50), forced.KeepAliveInterval.ToTimeSpan());
    }

    [Fact]
    public async Task SubscribeFriendUsers_FriendListChange_ArrivesBeforeTheForcedSnapshot()
    {
        var context = await SocialTestServer.StartAsync(options =>
        {
            options.FriendBeat = NoTimer;
            options.FriendSnapshotInterval = TimeSpan.FromSeconds(20);
            options.FriendChangePollInterval = TimeSpan.FromMilliseconds(100);
        });
        await using var _ = context.Server;
        var me = await context.SignInFirstAsync();
        using var channel = context.CreateChannel();
        using var call = new FriendsClient(channel).SubscribeFriendUsers(new SubscribeFriendUsersRequest(), me.Metadata);
        var reader = new SocialStreamReader<SubscribeFriendUsersResponse>(call.ResponseStream);
        Assert.Empty((await reader.NextAsync(Soon)).FriendAccounts);

        context.Directory.SetFriends(me.UserName, SocialTestContext.SecondProfile);

        var changed = await reader.NextAsync(Soon);
        Assert.Equal(SocialTestContext.SecondProfile, Assert.Single(changed.FriendAccounts).NsaId);
        Assert.Equal(TimeSpan.FromSeconds(50), changed.KeepAliveInterval.ToTimeSpan());
    }
}

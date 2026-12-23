using RunX.Npln.Domain;

namespace RunX.NplnTests.Social;

/// <summary>Чистая логика социальных служб: имена ресурсов, маркеры, деление по бюджету, метки для журнала.</summary>
public sealed class SocialDomainTests
{
    [Fact]
    public void PresenceResumeToken_EncodesEveryEnumeratedPlayerInProtobufWire()
    {
        var token = NplnPresenceResumeToken.Encode(["u-aaa", "u-bbb"]);

        // repeated Entry { string id = 1; bytes token = 2; } с пустым token: 0a <len> (0a <len> id 12 00).
        Assert.Equal("0a090a05752d61616112000a090a05752d6262621200", Convert.ToHexString(Convert.FromBase64String(token)).ToLowerInvariant());
        Assert.Equal(token, NplnPresenceResumeToken.Encode(["u-aaa", "u-bbb"]));
        Assert.NotEqual(token, NplnPresenceResumeToken.Encode(["u-bbb"]));
        Assert.Equal(string.Empty, NplnPresenceResumeToken.Encode([]));
    }

    [Fact]
    public void SocialNames_FollowTheResourceFormsTheGameParses()
    {
        Assert.Equal("tenants/t-x/users/u-me/friendUsers/u-f", SocialNames.FriendUser("tenants/t-x", "u-me", "u-f"));
        Assert.Equal("tenants/t-x/users/u-me/blockingUsers/u-b", SocialNames.BlockingUser("tenants/t-x", "u-me", "u-b"));
        Assert.Equal("tenants/t-x/users/u-me/presence", SocialNames.Presence("tenants/t-x", "u-me"));
        Assert.Equal("u-me", SocialNames.UserOfPresence("tenants/t-x/users/u-me/presence"));
        Assert.Equal("u-me", SocialNames.UserOfPresence("u-me"));
    }

    [Fact]
    public void MessageCursor_IsStrictlyIncreasing_EvenWhenTheClockStepsBack()
    {
        var cursor = NplnMessageCursor.Start.Next(1000);
        Assert.Equal("{\"v\":1,\"t\":\"1000-0\"}", cursor.Text);
        cursor = cursor.Next(1000);
        Assert.Equal("{\"v\":1,\"t\":\"1000-1\"}", cursor.Text);
        cursor = cursor.Next(1001);
        Assert.Equal("{\"v\":1,\"t\":\"1001-0\"}", cursor.Text);
        Assert.Equal("{\"v\":1,\"t\":\"1001-1\"}", cursor.Next(900).Text);
    }

    [Fact]
    public void SizeChunks_KeepPartsUnderBudget_AndNeverDropAnItem()
    {
        var items = Enumerable.Range(0, 150).Select(index => index).ToList();

        var chunks = NplnSizeChunks.Split(items, _ => 108, 4096);

        Assert.True(chunks.Count >= 2);
        Assert.Equal(150, chunks.Sum(chunk => chunk.Count));
        Assert.All(chunks, chunk => Assert.True(chunk.Count == 1 || chunk.Count * 108 <= 4096));
        Assert.Single(NplnSizeChunks.Split([1, 2], _ => 5000, 4096)[0]);
        Assert.Empty(NplnSizeChunks.Split<int>([], _ => 1, 4096));
    }

    [Fact]
    public void MessageTypeLabel_KeepsProtocolConstants_AndHidesEverythingElse()
    {
        Assert.Equal("NplnLogin", NplnMessageTypeLabel.Of("NplnLogin"));
        Assert.Equal("Invite", NplnMessageTypeLabel.Of("tenants/t/messages/Invite"));
        Assert.Equal("<12 bytes>", NplnMessageTypeLabel.Of("привет"));
        Assert.Equal("<0 bytes>", NplnMessageTypeLabel.Of(string.Empty));
        Assert.Equal("<" + 41 + " bytes>", NplnMessageTypeLabel.Of(new string('a', 41)));
    }
}

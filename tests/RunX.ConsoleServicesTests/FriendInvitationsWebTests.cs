using System.Net;
using RunX.ConsoleServicesTests.Support;

namespace RunX.ConsoleServicesTests;

/// <summary>
/// Сервер приглашений друзей: входящие приглашения отдаются пустым списком в конверте настоящего
/// сервера только для его имени, остальные имена получают 404.
/// </summary>
public sealed class FriendInvitationsWebTests
{
    private const string InvitationsHost = "app.lp1.five.nintendo.net";

    [Fact]
    public async Task Inbox_ReturnsEmptyInvitations()
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();

        using var response = await client.SendAsync(
            ConsoleTestRequests.Empty(HttpMethod.Get, "/v2/users/0123456789abcdef0123456789abcdef/invitations/inbox", InvitationsHost));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await ConsoleTestRequests.ReadJsonAsync(response);
        Assert.Equal(["invitations"], json.EnumerateObject().Select(property => property.Name));
        Assert.Equal(0, json.GetProperty("invitations").GetArrayLength());
    }

    [Theory]
    [InlineData(null)]
    [InlineData(ConsoleServicesTestApp.BaasHost)]
    public async Task Inbox_ForOtherHosts_Returns404(string? host)
    {
        await using var app = await ConsoleServicesTestApp.StartAsync();
        using var client = app.CreateClient();

        using var response = await client.SendAsync(
            ConsoleTestRequests.Empty(HttpMethod.Get, "/v2/users/0123456789abcdef0123456789abcdef/invitations/inbox", host));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}

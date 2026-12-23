using RunX.ConsoleServices.Domain;

namespace RunX.UnitTests;

/// <summary>
/// Ответ сервера проверки членства: подписка действует, срок далеко в будущем, все три
/// предполагаемые формы ответа (общее состояние, объект подписки, список записей) согласованы.
/// </summary>
public sealed class ConsoleServicesMembershipTests
{
    [Fact]
    public void Active_DescribesFarFutureMembershipInEveryShape()
    {
        var now = DateTimeOffset.UnixEpoch.AddDays(1000);

        var membership = Membership.Active(now);

        Assert.Equal(["active", "items", "membership"], membership.Keys.OrderBy(key => key, StringComparer.Ordinal));
        Assert.Equal(true, membership["active"]);
        var expiresAt = now.Add(Membership.Lifetime).ToUnixTimeSeconds();
        var entry = Assert.IsType<Dictionary<string, object>>(membership["membership"]);
        Assert.Equal(true, entry["active"]);
        Assert.Equal(expiresAt, entry["expires_at"]);
        var items = Assert.IsType<List<object>>(membership["items"]);
        var item = Assert.IsType<Dictionary<string, object>>(Assert.Single(items));
        Assert.Equal(true, item["active"]);
        Assert.Equal(expiresAt, item["expires_at"]);
    }
}

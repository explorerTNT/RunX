using RunX.Protocol.Domain;

namespace RunX.ProtocolTests;

/// <summary>
/// Проверки отправки со стороны сервера: сообщения RMC и уведомления поверх кодеков.
/// </summary>
public class NexConnectionSendTests
{
    [Fact]
    public async Task SendRmc_BeforeConnect_SendsNothing()
    {
        await using var harness = new ConnectionHarness();
        var connection = await harness.OpenAsync();

        await connection.SendRmcAsync(RmcTestData.Success(1), CancellationToken.None);

        Assert.Empty(harness.Sent);
    }

    [Fact]
    public async Task SendRmc_TooLarge_Throws()
    {
        await using var harness = new ConnectionHarness();
        var connection = await harness.OpenConnectedAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => connection.SendRmcAsync(RmcTestData.Success(1, new byte[256 * 1300 + 1]), CancellationToken.None));
    }

    [Fact]
    public async Task SendNotification_UsesNotificationProtocolAndIncreasingCallIds()
    {
        await using var harness = new ConnectionHarness();
        var connection = await harness.OpenConnectedAsync();

        await connection.SendNotificationAsync(new byte[] { 1 }, CancellationToken.None);
        await connection.SendNotificationAsync(new byte[] { 2 }, CancellationToken.None);

        var first = harness.ReadRmc(harness.Sent[2]);
        var second = harness.ReadRmc(harness.Sent[3]);
        Assert.Equal(RmcMode.Request, first.Mode);
        Assert.Equal(ProtocolIds.Notifications, first.Protocol);
        Assert.Equal(RmcMessage.NotificationMethod, first.Method);
        Assert.Equal(RmcMessage.NotificationCallIdBase + 1, first.CallId);
        Assert.Equal(RmcMessage.NotificationCallIdBase + 2, second.CallId);
        Assert.Equal(new byte[] { 2 }, second.Body.ToArray());
    }
}

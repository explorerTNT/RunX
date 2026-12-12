using RunX.Protocol.Adapters;
using RunX.Protocol.Ports;

namespace RunX.ProtocolTests;

/// <summary>
/// Проверки простых адаптеров: системных часов, журналов и проверки билета, которая принимает всё.
/// </summary>
public class SimpleAdapterTests
{
    [Fact]
    public void SystemProtocolClock_NowGrows()
    {
        var clock = new SystemProtocolClock();
        var before = clock.Now;

        var after = clock.Now;

        Assert.True(after >= before);
        Assert.True(before > TimeSpan.Zero);
    }

    [Fact]
    public async Task SystemProtocolClock_DelayCanBeCancelled()
    {
        var clock = new SystemProtocolClock();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => clock.DelayAsync(TimeSpan.FromSeconds(30), cancellation.Token));
    }

    [Fact]
    public void TextWriterProtocolLog_WritesLineWithLevel()
    {
        using var output = new StringWriter();
        var log = new TextWriterProtocolLog(output, ProtocolLogLevel.Debug);

        log.Write(ProtocolLogLevel.Information, "соединение 1: рукопожатие завершено.");

        var line = output.ToString();
        Assert.EndsWith("[Information] соединение 1: рукопожатие завершено." + Environment.NewLine, line, StringComparison.Ordinal);
    }

    [Fact]
    public void TextWriterProtocolLog_DropsEntriesBelowMinimum()
    {
        using var output = new StringWriter();
        var log = new TextWriterProtocolLog(output, ProtocolLogLevel.Warning);

        log.Write(ProtocolLogLevel.Information, "шум");
        log.Write(ProtocolLogLevel.Warning, "важно");

        var line = output.ToString();
        Assert.DoesNotContain("шум", line, StringComparison.Ordinal);
        Assert.Contains("[Warning] важно", line, StringComparison.Ordinal);
    }

    [Fact]
    public void TextWriterProtocolLog_NullWriter_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new TextWriterProtocolLog(null!));
    }

    [Fact]
    public void NullProtocolLog_SwallowsEverything()
    {
        IProtocolLog log = new NullProtocolLog();

        log.Write(ProtocolLogLevel.Error, "любая запись");
    }

    [Fact]
    public async Task InsecureTicketValidator_AcceptsAnyTicketWithEmptyResponse()
    {
        var result = await new InsecureTicketValidator().ValidateAsync(new byte[] { 1, 2, 3 }, CancellationToken.None);

        Assert.True(result.IsAccepted);
        Assert.Empty(result.Response.ToArray());
    }

    [Fact]
    public void TicketValidationResult_Reject_HasNoResponse()
    {
        var result = TicketValidationResult.Reject();

        Assert.False(result.IsAccepted);
        Assert.True(result.Response.IsEmpty);
    }
}

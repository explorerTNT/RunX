using System.Buffers.Binary;
using RunX.Protocol.Domain;

namespace RunX.ProtocolTests;

/// <summary>
/// Проверки очереди подтверждений: накопительное снятие, заворот счётчика
/// и предел повторных отправок.
/// </summary>
public class ReliableOutboxTests
{
    private static readonly TimeSpan Start = TimeSpan.FromSeconds(10);

    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(2);

    private static readonly TimeSpan Later = Start + TimeSpan.FromDays(1);

    [Fact]
    public void TryReserve_NumbersPacketsFromOne()
    {
        var outbox = new ReliableOutbox();

        var firstReserved = outbox.TryReserve(3, out var first);
        var secondReserved = outbox.TryReserve(3, out var second);

        Assert.True(firstReserved);
        Assert.True(secondReserved);
        Assert.Equal(1, first);
        Assert.Equal(2, second);
    }

    [Fact]
    public void TryReserve_ReturnsFalseWhenQueueIsFull()
    {
        var outbox = new ReliableOutbox();
        Add(outbox, 2);

        Assert.False(outbox.TryReserve(2, out var sequence));
        Assert.Equal(0, sequence);
    }

    [Fact]
    public void Acknowledge_RemovesPacketsUpToBase()
    {
        var outbox = new ReliableOutbox();
        Add(outbox, 4);

        outbox.Acknowledge(2);

        Assert.Equal(new ushort[] { 3, 4 }, Pending(outbox));
    }

    [Fact]
    public void Acknowledge_DoesNotRemoveNumbersFarAhead()
    {
        var outbox = new ReliableOutbox();
        Add(outbox, 4);

        outbox.Acknowledge(40000);

        Assert.Equal(new ushort[] { 1, 2, 3, 4 }, Pending(outbox));
    }

    [Fact]
    public void Acknowledge_AccountsForCounterWraparound()
    {
        var outbox = new ReliableOutbox();

        // Счётчик подводится к завороту: следующими идут номера 65534, 65535, 0, 1, 2, 3.
        Add(outbox, 65533);
        outbox.Clear();
        Add(outbox, 6);

        outbox.Acknowledge(1);

        Assert.Equal(new ushort[] { 2, 3 }, Pending(outbox));
    }

    [Fact]
    public void Acknowledge_ByMultiAckRemovesBaseAndExtrasOnly()
    {
        var outbox = new ReliableOutbox();
        Add(outbox, 6);

        outbox.Acknowledge(new MultiAck(2, new ushort[] { 5 }));

        Assert.Equal(new ushort[] { 3, 4, 6 }, Pending(outbox));
    }

    [Fact]
    public void TryTakeDue_ReturnsNothingBeforeInterval()
    {
        var outbox = new ReliableOutbox();
        Add(outbox, 2);

        var healthy = outbox.TryTakeDue(Start + Interval - TimeSpan.FromMilliseconds(1), Interval, 5, out var due);

        Assert.True(healthy);
        Assert.Empty(due);
    }

    [Fact]
    public void TryTakeDue_ResendsUntilRetransmissionsExhausted()
    {
        var outbox = new ReliableOutbox();
        Add(outbox, 1);

        // Первая отправка уже сделана при регистрации: разрешены две повторные.
        Assert.True(outbox.TryTakeDue(Start + Interval, Interval, 2, out var first));
        Assert.True(outbox.TryTakeDue(Start + 2 * Interval, Interval, 2, out var second));
        Assert.False(outbox.TryTakeDue(Start + 3 * Interval, Interval, 2, out var exhausted));

        Assert.Single(first);
        Assert.Single(second);
        Assert.Empty(exhausted);
    }

    [Fact]
    public void TryTakeDue_WaitsFullIntervalAfterResend()
    {
        var outbox = new ReliableOutbox();
        Add(outbox, 1);

        Assert.True(outbox.TryTakeDue(Start + Interval, Interval, 5, out var resent));
        Assert.True(outbox.TryTakeDue(Start + Interval + TimeSpan.FromSeconds(1), Interval, 5, out var early));
        Assert.True(outbox.TryTakeDue(Start + 2 * Interval, Interval, 5, out var again));

        Assert.Single(resent);
        Assert.Empty(early);
        Assert.Single(again);
    }

    [Fact]
    public void TryTakeDue_EmptyQueue_ReturnsTrueWithNothing()
    {
        var outbox = new ReliableOutbox();

        Assert.True(outbox.TryTakeDue(Later, Interval, 5, out var due));
        Assert.Empty(due);
    }

    [Fact]
    public void Clear_EmptiesQueue()
    {
        var outbox = new ReliableOutbox();
        Add(outbox, 3);

        outbox.Clear();

        Assert.Equal(0, outbox.Count);
        Assert.Empty(Pending(outbox));
    }

    // Регистрирует count пакетов; в кодированном пакете лежит его номер big-endian.
    private static void Add(ReliableOutbox outbox, int count)
    {
        for (var index = 0; index < count; index++)
        {
            Assert.True(outbox.TryReserve(int.MaxValue, out var sequence));
            outbox.Register(sequence, [(byte)(sequence >> 8), (byte)sequence], Start);
        }
    }

    // Возвращает номера пакетов, которые ещё ждут подтверждения.
    private static ushort[] Pending(ReliableOutbox outbox)
    {
        Assert.True(outbox.TryTakeDue(Later, Interval, int.MaxValue, out var due));
        return due.Select(encoded => BinaryPrimitives.ReadUInt16BigEndian(encoded)).ToArray();
    }
}

using RunX.Protocol.Domain;

namespace RunX.ProtocolTests;

/// <summary>
/// Проверки сборки входящего сообщения из фрагментов: порядок, повторы, прерванное
/// сообщение и предел размера.
/// </summary>
public class FragmentAssemblerTests
{
    private const int Limit = 1024;

    [Fact]
    public void Append_SingleFragment_CompletesImmediately()
    {
        var assembler = new FragmentAssembler();

        var result = assembler.Append(Fragment(0, 1, 2), Limit);

        Assert.Equal(FragmentStatus.Complete, result.Status);
        Assert.Equal(new byte[] { 1, 2 }, result.Message.ToArray());
    }

    [Fact]
    public void Append_FragmentsInOrder_CompleteMessage()
    {
        var assembler = new FragmentAssembler();

        var first = assembler.Append(Fragment(1, 1), Limit);
        var second = assembler.Append(Fragment(2, 2), Limit);
        var third = assembler.Append(Fragment(3, 3), Limit);
        var last = assembler.Append(Fragment(0, 4), Limit);

        Assert.Equal(FragmentStatus.Assembling, first.Status);
        Assert.Equal(FragmentStatus.Assembling, second.Status);
        Assert.Equal(FragmentStatus.Assembling, third.Status);
        Assert.Equal(FragmentStatus.Complete, last.Status);
        Assert.Equal(new byte[] { 1, 2, 3, 4 }, last.Message.ToArray());
    }

    [Fact]
    public void Append_MiddleFragmentWithoutStart_IsIgnored()
    {
        var assembler = new FragmentAssembler();

        var result = assembler.Append(Fragment(2, 1), Limit);

        Assert.Equal(FragmentStatus.Ignored, result.Status);
    }

    [Fact]
    public void Append_RepeatedFirstFragment_RestartsSameMessage()
    {
        var assembler = new FragmentAssembler();
        assembler.Append(Fragment(1, 1), Limit);

        // Повтор первого фрагмента читается как начало сообщения заново: тот же результат.
        var repeated = assembler.Append(Fragment(1, 1), Limit);
        var last = assembler.Append(Fragment(0, 2), Limit);

        Assert.Equal(FragmentStatus.Assembling, repeated.Status);
        Assert.Equal(new byte[] { 1, 2 }, last.Message.ToArray());
    }

    [Fact]
    public void Append_RepeatedMiddleFragment_IsIgnored()
    {
        var assembler = new FragmentAssembler();
        assembler.Append(Fragment(1, 1), Limit);
        assembler.Append(Fragment(2, 2), Limit);

        var repeated = assembler.Append(Fragment(2, 2), Limit);
        var last = assembler.Append(Fragment(0, 3), Limit);

        Assert.Equal(FragmentStatus.Ignored, repeated.Status);
        Assert.Equal(new byte[] { 1, 2, 3 }, last.Message.ToArray());
    }

    [Fact]
    public void Append_FirstFragmentDuringAssembly_RestartsMessage()
    {
        var assembler = new FragmentAssembler();
        assembler.Append(Fragment(1, 1), Limit);
        assembler.Append(Fragment(2, 2), Limit);

        assembler.Append(Fragment(1, 7), Limit);
        assembler.Append(Fragment(2, 8), Limit);
        var last = assembler.Append(Fragment(0, 9), Limit);

        Assert.Equal(new byte[] { 7, 8, 9 }, last.Message.ToArray());
    }

    [Fact]
    public void Append_OutOfOrderFragment_DiscardsRestOfMessage()
    {
        var assembler = new FragmentAssembler();
        assembler.Append(Fragment(1, 1), Limit);
        assembler.Append(Fragment(2, 2), Limit);

        var stray = assembler.Append(Fragment(5, 5), Limit);
        var rest = assembler.Append(Fragment(6, 6), Limit);
        var terminator = assembler.Append(Fragment(0, 9), Limit);

        Assert.Equal(FragmentStatus.Ignored, stray.Status);
        Assert.Equal(FragmentStatus.Ignored, rest.Status);
        Assert.Equal(FragmentStatus.Ignored, terminator.Status);

        assembler.Append(Fragment(1, 7), Limit);
        var restarted = assembler.Append(Fragment(0, 8), Limit);

        Assert.Equal(new byte[] { 7, 8 }, restarted.Message.ToArray());
    }

    [Fact]
    public void Append_FirstFragmentOverLimit_ReportsOverflow()
    {
        var assembler = new FragmentAssembler();

        var result = assembler.Append(Fragment(1, new byte[Limit + 1]), Limit);

        Assert.Equal(FragmentStatus.Overflow, result.Status);
    }

    [Fact]
    public void Append_SumOverLimit_ReportsOverflow()
    {
        var assembler = new FragmentAssembler();
        assembler.Append(Fragment(1, new byte[600]), Limit);

        var result = assembler.Append(Fragment(0, new byte[500]), Limit);

        Assert.Equal(FragmentStatus.Overflow, result.Status);
    }

    [Fact]
    public void Append_TwoHundredFiftySixFragments_CompleteMessage()
    {
        var assembler = new FragmentAssembler();
        for (byte fragmentId = 1; fragmentId != 0; fragmentId++)
        {
            var result = assembler.Append(Fragment(fragmentId, fragmentId), Limit);
            Assert.Equal(FragmentStatus.Assembling, result.Status);
        }

        var last = assembler.Append(Fragment(0, 0), Limit);

        Assert.Equal(FragmentStatus.Complete, last.Status);
        Assert.Equal(256, last.Message.Length);
    }

    [Fact]
    public void Append_AfterComplete_ReadyForNextMessage()
    {
        var assembler = new FragmentAssembler();
        assembler.Append(Fragment(0, 1), Limit);

        assembler.Append(Fragment(1, 2), Limit);
        var last = assembler.Append(Fragment(0, 3), Limit);

        Assert.Equal(new byte[] { 2, 3 }, last.Message.ToArray());
    }

    private static PrudpPacket Fragment(byte fragmentId, params byte[] payload) =>
        PrudpTestData.Fragment(1, fragmentId, payload);
}

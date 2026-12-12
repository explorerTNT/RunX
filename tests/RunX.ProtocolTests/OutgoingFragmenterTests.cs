using RunX.Protocol.Domain;

namespace RunX.ProtocolTests;

/// <summary>
/// Проверки разрезания исходящего сообщения на фрагменты DATA.
/// </summary>
public class OutgoingFragmenterTests
{
    [Fact]
    public void Split_ShortMessage_IsSingleFragmentWithZeroId()
    {
        var data = new byte[10];

        var fragments = OutgoingFragmenter.Split(data, 10);

        var fragment = Assert.Single(fragments);
        Assert.Equal(0, fragment.FragmentId);
        Assert.Equal(10, fragment.Chunk.Length);
    }

    [Fact]
    public void Split_LongMessage_NumbersFragmentsAndEndsWithZero()
    {
        var data = Enumerable.Range(0, 25).Select(value => (byte)value).ToArray();

        var fragments = OutgoingFragmenter.Split(data, 10);

        Assert.Equal(new byte[] { 1, 2, 0 }, fragments.Select(fragment => fragment.FragmentId).ToArray());
        Assert.Equal(new[] { 10, 10, 5 }, fragments.Select(fragment => fragment.Chunk.Length).ToArray());
        Assert.Equal(data, fragments.SelectMany(fragment => fragment.Chunk.ToArray()).ToArray());
    }

    [Fact]
    public void Split_MaximumMessage_IsAllowed()
    {
        var fragments = OutgoingFragmenter.Split(new byte[1024], 4);

        Assert.Equal(256, fragments.Count);
        Assert.Equal(0, fragments[^1].FragmentId);
    }

    [Fact]
    public void Split_MessageOverTwoHundredFiftySixFragments_Throws()
    {
        Assert.Throws<InvalidOperationException>(() => OutgoingFragmenter.Split(new byte[1028], 4));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(65536)]
    public void Split_InvalidFragmentSize_Throws(int fragmentSize)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => OutgoingFragmenter.Split(new byte[1], fragmentSize));
    }
}

using RunX.Admin.Domain;

namespace RunX.AdminTests;

/// <summary>
/// Соответствие идентификатора RunX и GUID панели: взаимно однозначное, шестнадцатеричная форма
/// читается в начале GUID без дефисов, чужой GUID не разбирается как идентификатор RunX.
/// </summary>
public sealed class RunXAccountIdTests
{
    [Theory]
    [InlineData(0UL)]
    [InlineData(1UL)]
    [InlineData(0x0123456789abcdefUL)]
    [InlineData(ulong.MaxValue)]
    public void RoundTrip_RestoresValue(ulong value)
    {
        var id = RunXAccountId.ToGuid(value);

        Assert.Equal(value, RunXAccountId.ToValue(id));
        Assert.Equal(value.ToString("x16"), RunXAccountId.Format(id));
    }

    [Fact]
    public void ToGuid_KeepsHexFormAtStartOfGuidWithoutDashes()
    {
        var id = RunXAccountId.ToGuid(0x0123456789abcdefUL);

        Assert.Equal("01234567-89ab-cdef-0000-000000000000", id.ToString("D"));
        Assert.StartsWith("0123456789abcdef", id.ToString("N"), StringComparison.Ordinal);
    }

    [Fact]
    public void ToValue_RejectsGuidsWithLowBitsSet()
    {
        var foreign = new Guid("01234567-89ab-cdef-0000-000000000001");
        var random = Guid.NewGuid();

        Assert.Null(RunXAccountId.ToValue(foreign));
        Assert.Null(RunXAccountId.ToValue(random));
        Assert.Equal(foreign.ToString("D"), RunXAccountId.Format(foreign));
    }

    [Fact]
    public void DistinctValues_GiveDistinctGuids()
    {
        var guids = Enumerable.Range(0, 1000).Select(index => RunXAccountId.ToGuid((ulong)index * 0x9E3779B97F4A7C15UL)).ToArray();

        Assert.Equal(1000, guids.Distinct().Count());
    }
}

using RunX.Devices.Domain;

namespace RunX.UnitTests;

/// <summary>
/// Метка устройства: до 32 символов (кодовые точки Юникода), без управляющих символов,
/// null и пустая строка означают отсутствие метки.
/// </summary>
public class DevicesLabelTests
{
    [Theory]
    [InlineData(null, true, true)]
    [InlineData("", true, true)]
    [InlineData("TV", true, false)]
    [InlineData("Гостиная", true, false)]
    [InlineData("12345678901234567890123456789012", true, false)]
    [InlineData("   ", true, false)]
    [InlineData("123456789012345678901234567890123", false, true)]
    [InlineData("a\nb", false, true)]
    [InlineData("a\0b", false, true)]
    [InlineData("a\u001bb", false, true)]
    public void TryCreate_AppliesRules(string? value, bool accepted, bool empty)
    {
        // Отклонённая метка возвращается пустой, как и отсутствующая.
        var result = DeviceLabel.TryCreate(value, out var label);

        Assert.Equal(accepted, result);
        Assert.Equal(empty, label.IsEmpty);
        Assert.Equal(accepted && !empty ? value : string.Empty, label.Value);
    }

    [Fact]
    public void TryCreate_EmojiCountsAsOneCharacter()
    {
        var emojis = string.Concat(Enumerable.Repeat("🙂", 32));

        Assert.True(DeviceLabel.TryCreate(emojis, out var label));
        Assert.Equal(32, label.Value.Length / 2);
        Assert.False(DeviceLabel.TryCreate(emojis + "🙂", out _));
    }

    [Fact]
    public void Create_Invalid_Throws()
    {
        Assert.Throws<FormatException>(() => DeviceLabel.Create(new string('x', DeviceLabel.MaxLength + 1)));
        Assert.Throws<FormatException>(() => DeviceLabel.Create("метка\nс переносом"));
    }

    [Fact]
    public void Equality_IsOrdinalAndCaseSensitive()
    {
        Assert.Equal(DeviceLabel.Create("TV"), DeviceLabel.Create("TV"));
        Assert.NotEqual(DeviceLabel.Create("TV"), DeviceLabel.Create("tv"));
        Assert.Equal(DeviceLabel.Create("TV").GetHashCode(), DeviceLabel.Create("TV").GetHashCode());
        Assert.True(DeviceLabel.Create(null).IsEmpty);
        Assert.True(default(DeviceLabel).IsEmpty);
        Assert.Equal(string.Empty, default(DeviceLabel).ToString());
        Assert.False(DeviceLabel.Create("TV").Equals((object?)null));
    }
}

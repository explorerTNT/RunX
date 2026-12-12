using RunX.Protocol.Ports;

namespace RunX.ProtocolTests;

/// <summary>
/// Round-trip чисел с плавающей точкой и логических значений; числа сравниваются побитово.
/// </summary>
public class StreamRoundTripFloatingPointTests
{
    [Theory]
    [InlineData(0.0f)]
    [InlineData(1.5f)]
    [InlineData(-2.75f)]
    [InlineData(100.125f)]
    public void Float_RoundTrips(float value)
    {
        var reader = TestSupport.WriteThenRead(writer => writer.WriteFloat(value));

        // Сравнение побитово: значение должно вернуться без изменения битов.
        Assert.Equal(
            BitConverter.SingleToUInt32Bits(value),
            BitConverter.SingleToUInt32Bits(reader.ReadFloat()));
        TestSupport.AssertConsumed(reader);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(1.5)]
    [InlineData(-2.75)]
    [InlineData(123456.789)]
    public void Double_RoundTrips(double value)
    {
        var reader = TestSupport.WriteThenRead(writer => writer.WriteDouble(value));

        Assert.Equal(
            BitConverter.DoubleToUInt64Bits(value),
            BitConverter.DoubleToUInt64Bits(reader.ReadDouble()));
        TestSupport.AssertConsumed(reader);
    }

    [Fact]
    public void Float_SpecialValues_RoundTripBitwise()
    {
        // Отрицательный ноль, бесконечности и предельные значения распознаются по битам.
        float[] values = [-0.0f, float.PositiveInfinity, float.NegativeInfinity, float.Epsilon, float.MinValue, float.MaxValue];

        foreach (var value in values)
        {
            var reader = TestSupport.WriteThenRead(writer => writer.WriteFloat(value));

            Assert.Equal(
                BitConverter.SingleToUInt32Bits(value),
                BitConverter.SingleToUInt32Bits(reader.ReadFloat()));
            TestSupport.AssertConsumed(reader);
        }
    }

    [Fact]
    public void Double_SpecialValues_RoundTripBitwise()
    {
        double[] values = [-0.0, double.PositiveInfinity, double.NegativeInfinity, double.Epsilon, double.MinValue, double.MaxValue];

        foreach (var value in values)
        {
            var reader = TestSupport.WriteThenRead(writer => writer.WriteDouble(value));

            Assert.Equal(
                BitConverter.DoubleToUInt64Bits(value),
                BitConverter.DoubleToUInt64Bits(reader.ReadDouble()));
            TestSupport.AssertConsumed(reader);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Bool_RoundTrips(bool value)
    {
        var reader = TestSupport.WriteThenRead(writer => writer.WriteBool(value));

        Assert.Equal(value, reader.ReadBool());
        TestSupport.AssertConsumed(reader);
    }
}

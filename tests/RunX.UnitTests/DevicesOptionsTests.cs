using RunX.Devices.Domain;
using RunX.Identity.Domain;

namespace RunX.UnitTests;

/// <summary>
/// Настройки и результат Devices: значения по документу, границы на случай неверной
/// настройки, результат с ошибкой вместо исключения.
/// </summary>
public class DevicesOptionsTests
{
    [Fact]
    public void Options_DefaultsAreSpecified()
    {
        var options = new DevicesOptions();

        Assert.Equal(8, options.MaxDevicesPerAccount);
        Assert.Equal(TimeSpan.FromMinutes(2), options.ChallengeLifetime);
        options.EnsureValid();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(9)]
    [InlineData(-1)]
    public void Options_DeviceLimitOutsideBounds_Throws(int limit)
    {
        Assert.Throws<ArgumentException>(() => new DevicesOptions { MaxDevicesPerAccount = limit }.EnsureValid());
    }

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    [InlineData(8)]
    public void Options_DeviceLimitInsideBounds_Accepted(int limit)
    {
        new DevicesOptions { MaxDevicesPerAccount = limit }.EnsureValid();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(121)]
    public void Options_ChallengeLifetimeOutsideBounds_Throws(int seconds)
    {
        Assert.Throws<ArgumentException>(
            () => new DevicesOptions { ChallengeLifetime = TimeSpan.FromSeconds(seconds) }.EnsureValid());
    }

    [Theory]
    [InlineData(1)]
    [InlineData(30)]
    [InlineData(120)]
    public void Options_ChallengeLifetimeInsideBounds_Accepted(int seconds)
    {
        new DevicesOptions { ChallengeLifetime = TimeSpan.FromSeconds(seconds) }.EnsureValid();
    }

    [Fact]
    public void Options_BoundsMatchDocument()
    {
        Assert.Equal(8, DevicesOptions.DefaultMaxDevicesPerAccount);
        Assert.Equal(DevicesOptions.DefaultMaxDevicesPerAccount, DevicesOptions.MaxDevicesPerAccountLimit);
        Assert.Equal(TimeSpan.FromMinutes(2), DevicesOptions.DefaultChallengeLifetime);
        Assert.Equal(DevicesOptions.DefaultChallengeLifetime, DevicesOptions.MaxChallengeLifetime);
        Assert.Equal(1, DevicesOptions.MinMaxDevicesPerAccount);
        Assert.Equal(TimeSpan.FromSeconds(1), DevicesOptions.MinChallengeLifetime);
    }

    [Fact]
    public void Result_FailWithUndefinedError_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => DevicesResult.Fail((DevicesError)999));
        Assert.Throws<ArgumentOutOfRangeException>(() => DevicesResult<string>.Fail((DevicesError)999));
    }

    [Fact]
    public void Result_FailedResult_HasErrorAndNoValue()
    {
        var result = DevicesResult<string>.Fail(DevicesError.DeviceUnknown);

        Assert.True(result.IsError);
        Assert.False(result.IsSuccess);
        Assert.Equal(DevicesError.DeviceUnknown, result.Error);
        Assert.Throws<InvalidOperationException>(() => result.Value);
        Assert.Equal("Error(DeviceUnknown)", result.ToString());
    }

    [Fact]
    public void Result_SuccessfulResult_HasValueAndNoError()
    {
        var result = DevicesResult<string>.Ok("value");

        Assert.True(result.IsSuccess);
        Assert.False(result.IsError);
        Assert.Null(result.Error);
        Assert.Equal("value", result.Value);
        Assert.Equal("Ok(String)", result.ToString());
        Assert.Equal("Ok", DevicesResult.Ok().ToString());
        Assert.True(DevicesResult.Ok().IsSuccess);
    }

    [Fact]
    public void Result_OkWithoutValue_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => DevicesResult<string>.Ok(null!));
    }

    [Fact]
    public void Error_AllDocumentedValuesExist()
    {
        var expected = new[]
        {
            "DeviceUnknown", "DeviceRevoked", "KeyAlreadyUsed", "DeviceLimitReached", "InvalidPublicKey",
            "ChallengeUnknown", "ChallengeExpired", "ChallengeUsed", "InvalidSignature", "LabelTooLong",
            "SessionRequired", "ConcurrencyConflict",
        };

        Assert.Equal(expected, Enum.GetNames<DevicesError>());
    }
}

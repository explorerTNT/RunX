using RunX.Protocol.Domain;

namespace RunX.ProtocolTests;

/// <summary>
/// Проверки кодов результата NEX.
/// </summary>
public class ResultCodesTests
{
    [Fact]
    public void Values_MatchSpecifiedNumbers()
    {
        // Значения заданы самим справочником кодов; тест фиксирует их, чтобы случайное изменение
        // не прошло незамеченным.
        Assert.Equal(0x00010001u, ResultCodes.CoreUnknown);
        Assert.Equal(0x00010002u, ResultCodes.CoreNotImplemented);
        Assert.Equal(0x00010006u, ResultCodes.CoreAccessDenied);
        Assert.Equal(0x0001000Au, ResultCodes.CoreInvalidArgument);
        Assert.Equal(0x0003006Bu, ResultCodes.RendezVousInvalidPID);
        Assert.Equal(0x00030073u, ResultCodes.RendezVousSessionVoid);
        Assert.Equal(0x000300C8u, ResultCodes.RendezVousSessionFull);
        Assert.Equal(0x000300D9u, ResultCodes.RendezVousPermissionDenied);
        Assert.Equal(0x00680002u, ResultCodes.AuthTokenParseError);
        Assert.Equal(0x0068000Eu, ResultCodes.AuthUnknown);
    }

    [Fact]
    public void Codes_AreStoredWithoutErrorBit()
    {
        uint[] codes =
        [
            ResultCodes.CoreUnknown,
            ResultCodes.CoreNotImplemented,
            ResultCodes.CoreAccessDenied,
            ResultCodes.CoreInvalidArgument,
            ResultCodes.RendezVousInvalidPID,
            ResultCodes.RendezVousSessionVoid,
            ResultCodes.RendezVousSessionFull,
            ResultCodes.RendezVousPermissionDenied,
            ResultCodes.AuthTokenParseError,
            ResultCodes.AuthUnknown,
        ];

        foreach (var code in codes)
        {
            // Бит ошибки в код не входит: ответ с ошибкой устанавливает его отдельно.
            Assert.Equal(0u, code & NexResult.ErrorMask);
            Assert.True(NexResult.ErrorResult(code).IsError);
        }
    }

    [Fact]
    public void Codes_AreDistinct()
    {
        uint[] codes =
        [
            ResultCodes.CoreUnknown,
            ResultCodes.CoreNotImplemented,
            ResultCodes.CoreAccessDenied,
            ResultCodes.CoreInvalidArgument,
            ResultCodes.RendezVousInvalidPID,
            ResultCodes.RendezVousSessionVoid,
            ResultCodes.RendezVousSessionFull,
            ResultCodes.RendezVousPermissionDenied,
            ResultCodes.AuthTokenParseError,
            ResultCodes.AuthUnknown,
        ];

        // Все десять кодов разные, справочник не содержит повторов.
        Assert.Equal(codes.Length, codes.Distinct().Count());
    }
}

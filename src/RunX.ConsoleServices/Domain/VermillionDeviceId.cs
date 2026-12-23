using System.Text;
using RunX.ConsoleServices.Ports;

namespace RunX.ConsoleServices.Domain;

/// <summary>
/// Идентификатор устройства Vermillion выводится из идентификатора устройства в агенте запроса:
/// одному устройству всегда отвечает один и тот же идентификатор, и серверу его не нужно хранить.
/// </summary>
public static class VermillionDeviceId
{
    private const string Prefix = "runx:vermillion:";
    private const int Attempts = 64;

    /// <summary>
    /// 16 байт в base64. Знак косой черты в значении не допускается: игра использует значение
    /// как сегмент пути. Без идентификатора устройства в запросе отвечает общий идентификатор.
    /// </summary>
    public static string Derive(string? deviceAccountId, IConsoleDigest digest)
    {
        ArgumentNullException.ThrowIfNull(digest);
        var seed = string.IsNullOrEmpty(deviceAccountId) ? "unknown" : deviceAccountId;
        for (var attempt = 0; attempt < Attempts; attempt++)
        {
            var sum = digest.Sha256(Encoding.UTF8.GetBytes(Prefix + attempt + ":" + seed));
            var value = Convert.ToBase64String(sum, 0, 16);
            if (value.IndexOf('/') < 0)
            {
                return value;
            }
        }

        throw new InvalidOperationException("Не удалось вывести идентификатор устройства Vermillion без косой черты.");
    }
}

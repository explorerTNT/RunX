using Grpc.Core;

namespace RunX.Npln.Adapters.Sessions;

/// <summary>Чтение токена из заголовка authorization. Проверка остаётся за тем, кто знает вид токена.</summary>
public static class NplnBearers
{
    private const string Bearer = "bearer ";

    /// <summary>Токен после слова bearer или пустая строка, если заголовка нет.</summary>
    public static string Read(ServerCallContext context)
    {
        var header = context.RequestHeaders.GetValue("authorization")?.Trim();
        if (string.IsNullOrEmpty(header) || !header.StartsWith(Bearer, StringComparison.OrdinalIgnoreCase))
        {
            return string.Empty;
        }

        return header[Bearer.Length..].Trim();
    }
}

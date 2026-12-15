using Microsoft.AspNetCore.Http;
using RunX.Admin.Ports;

namespace RunX.Admin;

/// <summary>
/// JSON-маршрут <c>GET /admin/api/status</c> для внешних проверок: здоровье, версия,
/// время работы и счётчики. Анонимный запрос получает 401, а не перенаправление на вход.
/// </summary>
public static class AdminStatusEndpoint
{
    /// <summary>Обрабатывает запрос состояния.</summary>
    public static async Task<IResult> HandleAsync(IServerStatus status, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(status);

        var snapshot = await status.GetStatusAsync(cancellationToken);
        return Results.Json(AdminStatusResponse.From(snapshot));
    }
}

using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http;

namespace RunX.ConsoleServices.Adapters;

/// <summary>
/// Защита формы входа от подделки межсайтовых запросов: скрытый маркер формы обязан
/// совпадать с маркером в cookie, который страница выдала тому же клиенту. Запрос без
/// маркера или с чужим маркером получает страницу с ошибкой и код 400, форма не
/// обрабатывается. В .NET 10 у минимальных API нет метаданных antiforgery, поэтому
/// проверка выполняется фильтром.
/// </summary>
public sealed class ConsoleAntiforgeryFilter(IAntiforgery antiforgery) : IEndpointFilter
{
    private const string RejectedMessage =
        "Форма отправлена без маркера защиты или с неверным маркером. Откройте страницу входа заново с консоли.";

    /// <inheritdoc />
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);
        ArgumentNullException.ThrowIfNull(antiforgery);

        try
        {
            await antiforgery.ValidateRequestAsync(context.HttpContext);
        }
        catch (AntiforgeryValidationException)
        {
            return Results.Text(AuthorizePage.RenderError(RejectedMessage), AuthorizePage.ContentType, statusCode: StatusCodes.Status400BadRequest);
        }

        return await next(context);
    }
}

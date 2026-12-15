using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Extensions;
using RunX.Admin.Domain;

namespace RunX.Admin.Pages;

/// <summary>
/// Модель ссылки пагинации: строит адреса страниц, сохраняя текущие параметры фильтра
/// из строки запроса. Номер страницы передаётся параметром <c>p</c>.
/// </summary>
public sealed class PagerModel
{
    /// <summary>Имя параметра номера страницы.</summary>
    public const string PageParameter = "p";

    /// <summary>Сколько соседних страниц показывать с каждой стороны.</summary>
    public const int WindowSize = 3;

    /// <summary>Сведения о странице.</summary>
    public required PageInfo Page { get; init; }

    /// <summary>Путь текущей страницы без запроса.</summary>
    public required string BasePath { get; init; }

    /// <summary>Параметры фильтра, которые переносятся в ссылки.</summary>
    public required IReadOnlyDictionary<string, string?> RouteValues { get; init; }

    /// <summary>Номера страниц для отображения: окно вокруг текущей плюс первая и последняя.</summary>
    public IReadOnlyList<int> Numbers
    {
        get
        {
            var numbers = new SortedSet<int> { 1, Page.TotalPages };
            var start = Math.Max(1, Page.Number - WindowSize);
            var end = Math.Min(Page.TotalPages, Page.Number + WindowSize);
            for (var number = start; number <= end; number++)
            {
                numbers.Add(number);
            }

            return numbers.ToArray();
        }
    }

    /// <summary>Адрес страницы с заданным номером.</summary>
    public string HrefFor(int number)
    {
        var values = new Dictionary<string, string?>(RouteValues) { [PageParameter] = number.ToString(System.Globalization.CultureInfo.InvariantCulture) };
        return BasePath + QueryString.Create(values).Value;
    }

    /// <summary>Собирает модель из страницы и текущего запроса, перенося все параметры кроме номера страницы.</summary>
    public static PagerModel Create(PageInfo page, HttpRequest request)
    {
        ArgumentNullException.ThrowIfNull(page);
        ArgumentNullException.ThrowIfNull(request);

        var values = new Dictionary<string, string?>();
        foreach (var (key, value) in request.Query)
        {
            if (!string.Equals(key, PageParameter, StringComparison.OrdinalIgnoreCase))
            {
                values[key] = value.ToString();
            }
        }

        return new PagerModel
        {
            Page = page,
            BasePath = request.PathBase + request.Path,
            RouteValues = values,
        };
    }
}

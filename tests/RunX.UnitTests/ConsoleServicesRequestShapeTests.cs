using Microsoft.Extensions.Primitives;
using RunX.ConsoleServices.Adapters;

namespace RunX.UnitTests;

/// <summary>
/// Описание структуры запроса для журнала отладки: имена параметров и типы полей без
/// значений; открытыми остаются только параметры запроса авторизации, которые описывают
/// поток (клиент, адрес возврата, тип ответа, права, тема). Токены, коды и прочие
/// значения в описание не попадают.
/// </summary>
public sealed class ConsoleServicesRequestShapeTests
{
    private const string Secret = "SECRET-VALUE-9c1d";

    [Fact]
    public void Query_ShowsNamesAndOnlyPublicValues()
    {
        var description = ConsoleRequestShape.DescribeQuery(
        [
            new KeyValuePair<string, StringValues>("state", Secret),
            new KeyValuePair<string, StringValues>("redirect_uri", "nintendo://lhub.nx.sys"),
            new KeyValuePair<string, StringValues>("client_id", new string('a', 100)),
            new KeyValuePair<string, StringValues>("theme", "intro"),
            new KeyValuePair<string, StringValues>("access_token", Secret),
        ]);

        Assert.Equal("параметры access_token, client_id=<скрыто>, redirect_uri=nintendo://lhub.nx.sys, state, theme=intro", description);
        Assert.DoesNotContain(Secret, description, StringComparison.Ordinal);
        Assert.Equal("параметров нет", ConsoleRequestShape.DescribeQuery([]));
    }

    [Fact]
    public void Form_ShowsFieldNamesAndPublicValuesOnly()
    {
        var description = ConsoleRequestShape.DescribeBody(
            "application/x-www-form-urlencoded; charset=utf-8",
            "client_id=48d6d1f020427ad7&state=" + Secret + "&password=" + Secret + "&scope=openid+nx");

        Assert.Equal("форма: client_id=48d6d1f020427ad7, password, scope=openid nx, state", description);
    }

    [Fact]
    public void Json_ShowsFieldTypesWithoutValues()
    {
        var description = ConsoleRequestShape.DescribeBody(
            "application/json",
            "{\"id\":\"" + Secret + "\",\"n\":5,\"list\":[{\"a\":1,\"b\":\"" + Secret + "\"},{\"a\":2}],"
            + "\"deep\":{\"a\":{\"b\":{\"c\":1}}},\"ok\":true,\"none\":null}");

        Assert.Equal(
            "JSON {id: строка(17), n: число, list: [2 x {a: число, b: строка(17)}], deep: {a: {b: {...}}}, ok: логическое, none: null}",
            description);
        Assert.DoesNotContain(Secret, description, StringComparison.Ordinal);
    }

    [Fact]
    public void BrokenAndForeignBodies_AreDescribedWithoutContent()
    {
        Assert.Equal("JSON не разобран", ConsoleRequestShape.DescribeBody("application/json", "{\"broken\":\"" + Secret));
        Assert.Equal("тело 9 байт, тип text/plain", ConsoleRequestShape.DescribeBody("text/plain", Secret[..9]));
        Assert.Equal("тела нет", ConsoleRequestShape.DescribeBody(null, string.Empty));
    }

    [Fact]
    public void Cookies_ShowNamesWithoutValues()
    {
        Assert.Equal("_lt, session_id", ConsoleRequestShape.DescribeCookies("session_id=" + Secret + "; _lt=" + Secret + "; =empty;"));
        Assert.Equal(string.Empty, ConsoleRequestShape.DescribeCookies(string.Empty));
    }

    [Fact]
    public void Description_IsSingleLine()
    {
        var description = ConsoleRequestShape.DescribeQuery(
        [
            new KeyValuePair<string, StringValues>("redirect_uri", "nintendo://a\n\r\tx"),
        ]);

        Assert.DoesNotContain('\n', description);
        Assert.DoesNotContain('\r', description);
    }
}

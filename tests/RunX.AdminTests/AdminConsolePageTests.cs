using System.Net;
using Microsoft.Extensions.DependencyInjection;
using RunX.Admin.Domain;
using RunX.Admin.Ports;
using RunX.AdminTests.Support;

namespace RunX.AdminTests;

/// <summary>
/// Проверки страницы привязки консоли: без служб консоли страница объясняет причину и не
/// показывает форму; с выдачей кодов она выдаёт код для ника, сообщает об неизвестном нике
/// и записывает выдачу в аудит без самого кода.
/// </summary>
public sealed class AdminConsolePageTests
{
    private const string PagePath = "/admin/console";
    private const string CodePrefix = "link-code-for-";

    [Fact]
    public async Task WithoutConsoleServices_PageExplainsAndShowsNoIssueForm()
    {
        await using var app = await AdminTestApp.StartAsync();
        using var client = app.CreateClient();
        await AdminTestApp.LoginAsync(client);

        var html = await client.GetStringAsync(PagePath);

        Assert.Contains("Привязка консоли", html, StringComparison.Ordinal);
        Assert.Contains("Службы консоли не подключены", html, StringComparison.Ordinal);
        Assert.Contains("link-code.txt", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Выдать код", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WithIssuer_ShowsCodeForNicknameAndAuditsIssueWithoutCode()
    {
        var issuer = new RecordingLinkCodes();
        await using var app = await AdminTestApp.StartAsync(configureServices: services => services.AddSingleton<IConsoleLinkCodes>(issuer));
        using var client = app.CreateClient();
        await AdminTestApp.LoginAsync(client);

        var page = await client.GetStringAsync(PagePath);
        using var response = await AdminTestApp.PostAsync(client, PagePath, PagePath, true, ("nickname", " Player "));
        var html = await AdminTestApp.BodyAsync(response);

        Assert.Contains("Выдать код", page, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Player", Assert.Single(issuer.Requested));
        Assert.Contains(CodePrefix + "Player", html, StringComparison.Ordinal);
        Assert.Contains("Код для ника Player", html, StringComparison.Ordinal);
        Assert.Contains("link-code.txt", html, StringComparison.Ordinal);

        var entries = await app.Services.GetRequiredService<IAuditLog>().QueryAsync(new AuditFilter(), new PageRequest(1, PageRequest.MaxSize), CancellationToken.None);
        var entry = Assert.Single(entries.Items, item => item.Action == AdminActions.IssueConsoleLinkCode);
        Assert.Equal(AuditTarget.Console, entry.TargetType);
        Assert.Equal("Player", entry.TargetId);
        Assert.DoesNotContain(CodePrefix, entry.Details, StringComparison.Ordinal);
        Assert.Equal("Выдача кода привязки консоли", AdminActions.Describe(entry.Action));
        Assert.Equal("консоль", AdminActions.DescribeTarget(entry.TargetType));
    }

    [Fact]
    public async Task WithIssuer_ReportsUnknownNicknameAndLongInput()
    {
        var issuer = new RecordingLinkCodes();
        await using var app = await AdminTestApp.StartAsync(configureServices: services => services.AddSingleton<IConsoleLinkCodes>(issuer));
        using var client = app.CreateClient();
        await AdminTestApp.LoginAsync(client);

        using var unknown = await AdminTestApp.PostAsync(client, PagePath, PagePath, true, ("nickname", "missing"));
        using var tooLong = await AdminTestApp.PostAsync(client, PagePath, PagePath, true, ("nickname", new string('x', IndexNicknameLimit + 1)));
        using var withoutToken = await AdminTestApp.PostAsync(client, PagePath, PagePath, false, ("nickname", "Player"));

        var html = await AdminTestApp.BodyAsync(unknown);
        Assert.Contains("не найден", html, StringComparison.Ordinal);
        Assert.DoesNotContain(CodePrefix, html, StringComparison.Ordinal);
        Assert.Contains("Укажите ник", await AdminTestApp.BodyAsync(tooLong), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.BadRequest, withoutToken.StatusCode);
    }

    private const int IndexNicknameLimit = 16;

    /// <summary>Выдача кодов для проверки страницы: код собирается из ника, запоминаются запросы.</summary>
    private sealed class RecordingLinkCodes : IConsoleLinkCodes
    {
        public List<string> Requested { get; } = [];

        public bool IsAvailable => true;

        public Task<ConsoleLinkCode?> IssueAsync(string nickname, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Requested.Add(nickname);
            return Task.FromResult<ConsoleLinkCode?>(
                string.Equals(nickname, "Missing", StringComparison.OrdinalIgnoreCase)
                    ? null
                    : new ConsoleLinkCode(CodePrefix + nickname, nickname, new DateTimeOffset(2031, 3, 5, 5, 6, 7, TimeSpan.Zero)));
        }
    }
}

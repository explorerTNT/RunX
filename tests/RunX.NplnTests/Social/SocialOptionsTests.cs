using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Nn.Npln.Friends.V1;
using RunX.Npln.Adapters;
using RunX.Npln.Ports;

namespace RunX.NplnTests.Social;

/// <summary>Настройки социальных служб читаются из раздела Npln:Social.</summary>
public sealed class SocialOptionsTests
{
    [Fact]
    public async Task AddSocialNpln_WithConfiguration_BindsTheSocialSection()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Npln:Social:PresenceBeat"] = "00:00:00.300" })
            .Build();
        var server = await NplnTestServer.StartAsync(
            services =>
            {
                services.AddSocialNpln(configuration);
                services.AddSingleton<INplnPlayerDirectory, SocialTestDirectory>();
            },
            app => app.MapSocialNpln(0));
        await using var _ = server;
        var (accessToken, userName) = await server.SignInAsync();
        using var channel = server.CreateChannel();
        using var call = new Nn.Npln.Friends.V1.PresenceService.PresenceServiceClient(channel).KeepAlive(NplnTestServer.CallerMetadata(accessToken, userName));
        var reader = new SocialStreamReader<KeepAliveResponse>(call.ResponseStream);
        await reader.NextAsync(TimeSpan.FromSeconds(5));

        // Второй сигнал пришёл бы только через 10 секунд по умолчанию: действует значение из настройки.
        await reader.NextAsync(TimeSpan.FromSeconds(5));
    }
}

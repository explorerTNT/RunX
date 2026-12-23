using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using RunX.Npln.Adapters;
using RunX.Npln.Ports;

namespace RunX.NplnTests.Schedule;

/// <summary>
/// Настоящий сервер NPLN с группой расписаний. Хранилища таблиц и счётчиков создаются тестом и отдаются серверу,
/// чтобы тест мог вносить итоги матча тем же портом, которым их пишет служба сессий.
/// </summary>
public sealed class ScheduleTestHost : IAsyncDisposable
{
    private ScheduleTestHost(NplnTestServer server, InMemoryLeaderboardStore boards, InMemoryGlobalCounterStore counters, InMemoryVerdictRecorder recorder)
    {
        Server = server;
        Boards = boards;
        Counters = counters;
        Recorder = recorder;
    }

    public NplnTestServer Server { get; }

    public InMemoryLeaderboardStore Boards { get; }

    public InMemoryGlobalCounterStore Counters { get; }

    public InMemoryVerdictRecorder Recorder { get; }

    public static async Task<ScheduleTestHost> StartAsync(IConfiguration? configuration = null)
    {
        var boards = new InMemoryLeaderboardStore();
        var counters = new InMemoryGlobalCounterStore();
        var recorder = new InMemoryVerdictRecorder(boards, counters, TimeProvider.System, NullLogger<InMemoryVerdictRecorder>.Instance);
        var server = await NplnTestServer.StartAsync(
            services =>
            {
                services.AddSingleton<ILeaderboardStore>(boards);
                services.AddSingleton<IGlobalCounterStore>(counters);
                services.AddSingleton<IVerdictRecorder>(recorder);
                services.AddScheduleNpln(configuration);
            },
            app => app.MapScheduleNpln(0));
        return new ScheduleTestHost(server, boards, counters, recorder);
    }

    /// <summary>Внесение решения судьи в таблицы и счётчики, как это сделала бы служба сессий.</summary>
    public Task RecordAsync(string requestId, Nn.Npln.Common.MapValue document) =>
        Recorder.RecordAsync(VerdictDocumentReader.Read(requestId, document), CancellationToken.None);

    public ValueTask DisposeAsync() => Server.DisposeAsync();
}

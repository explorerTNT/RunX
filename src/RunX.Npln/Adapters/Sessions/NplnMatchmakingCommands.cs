using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using Microsoft.Extensions.Logging;
using Nn.Npln.Matchmaking.V1;
using RunX.Npln.Domain;
using RunX.Npln.Domain.Sessions;

namespace RunX.Npln.Adapters.Sessions;

/// <summary>
/// Публичный подбор: билет, его поток и отмена. Поток держит SEARCHING, пока пул не полон,
/// затем отдаёт PLACING и SUCCEEDED. Ушедший до полного пула освобождает места своей группы.
/// </summary>
public sealed class NplnMatchmakingCommands(NplnSessionRunner runner, NplnSessionsOptions options, TimeProvider clock, ILogger<NplnMatchmakingCommands> logger)
{
    public Task<MatchmakingTicket> CreateAsync(CreateMatchmakingTicketRequest request, ServerCallContext context)
    {
        var call = NplnCalls.RequireUser(context);
        return runner.RunAsync(state => state.Matching.Create(call, request));
    }

    public async Task TrackAsync(TrackMatchmakingTicketRequest request, IServerStreamWriter<MatchmakingTicket> responses, ServerCallContext context)
    {
        var call = NplnCalls.RequireUser(context);
        var cancellationToken = context.CancellationToken;
        var ticket = await runner.RunAsync(state =>
            state.Matching.OpenTracking(request.Name, call.UserName!, request.IncludeIdTokenUsers, request.UserDelegationTokens)).ConfigureAwait(false);
        try
        {
            // Игра видит переход SEARCHING -> PLACING -> SUCCEEDED даже тогда, когда этот билет закрыл пул.
            await responses.WriteAsync(ticket.Describe(MatchmakingTicket.Types.State.Searching), cancellationToken).ConfigureAwait(false);
            if (!ticket.IsTerminal)
            {
                var completed = await WaitAsync(ticket, cancellationToken).ConfigureAwait(false);
                if (!completed)
                {
                    logger.LogInformation("TrackMatchmakingTicket: предел ожидания полного пула достигнут, билет отвечает TIMED_OUT");
                    await runner.RunAsync(state => Apply(state, () => state.Matching.TimeOut(ticket.Id))).ConfigureAwait(false);
                }

                await PauseAsync(cancellationToken).ConfigureAwait(false);
            }

            var final = await runner.RunAsync(state => state.Matching.Result(ticket.Id)).ConfigureAwait(false);
            if (final.State == MatchmakingTicket.Types.State.Succeeded)
            {
                await responses.WriteAsync(ticket.Describe(MatchmakingTicket.Types.State.Placing), cancellationToken).ConfigureAwait(false);
                await PauseAsync(cancellationToken).ConfigureAwait(false);
            }

            await responses.WriteAsync(final, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            // Поток закрылся (отмена игры, обрыв связи или остановка хоста): ждущая группа покидает пул.
            await runner.RunAsync(state => Apply(state, () => state.Matching.Release(ticket.Id))).ConfigureAwait(false);
        }
    }

    public async Task<Empty> CancelAsync(CancelMatchmakingTicketRequest request, ServerCallContext context)
    {
        var call = NplnCalls.RequireUser(context);
        await runner.RunAsync(state => state.Matching.Cancel(request.Name, call.UserName!)).ConfigureAwait(false);
        return new Empty();
    }

    public Task<Acceptance> AcceptAsync(CreateAcceptanceRequest request, ServerCallContext context)
    {
        var call = NplnCalls.RequireUser(context);
        return runner.RunAsync(state => state.Matching.Accept(call, request));
    }

    private static bool Apply(NplnSessionState state, Action action)
    {
        action();
        return true;
    }

    private async Task PauseAsync(CancellationToken cancellationToken)
    {
        if (options.TrackPause > TimeSpan.Zero)
        {
            await Task.Delay(options.TrackPause, clock, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>true, если билет получил конечное состояние; false, если истёк предел ожидания.</summary>
    private async Task<bool> WaitAsync(NplnMatchmakingTicket ticket, CancellationToken cancellationToken)
    {
        if (ticket.IsTerminal)
        {
            return true;
        }

        var limit = options.MatchmakingWaitLimit;
        if (limit <= TimeSpan.Zero)
        {
            await ticket.Completion.WaitAsync(cancellationToken).ConfigureAwait(false);
            return true;
        }

        // Отмена потока не считается истечением предела: закрывшийся поток лишь освобождает место.
        var cancelled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var registration = cancellationToken.Register(() => cancelled.TrySetResult());
        var finished = await Task.WhenAny(
            ticket.Completion,
            Task.Delay(limit, clock, CancellationToken.None),
            cancelled.Task).ConfigureAwait(false);
        if (finished == ticket.Completion)
        {
            return true;
        }

        cancellationToken.ThrowIfCancellationRequested();
        return false;
    }
}

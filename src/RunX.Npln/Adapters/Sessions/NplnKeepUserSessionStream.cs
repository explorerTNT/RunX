using System.Globalization;
using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using Microsoft.Extensions.Logging;
using Nn.Npln.Common;
using Nn.Npln.Gamesync.V1;
using RunX.Npln.Domain;
using RunX.Npln.Domain.Sessions;

namespace RunX.Npln.Adapters.Sessions;

/// <summary>
/// Один поток KeepUserSession: присутствие игрока в комнате и подписка на документы.
/// Хост после подписки ждёт свой документ сессии, поэтому документы отправляются существующими
/// (EXIST) с конкретным типом у каждого поля. Читает очередь и пишет ответы только этот поток.
/// </summary>
public sealed class NplnKeepUserSessionStream(
    IAsyncStreamReader<KeepUserSessionRequest> requests,
    IServerStreamWriter<KeepUserSessionResponse> responses,
    ServerCallContext call,
    NplnWatchHub hub,
    NplnSessionRunner runner,
    NplnSessionTokenIssuer tokens,
    NplnSessionsOptions options,
    TimeProvider clock,
    ILogger<NplnKeepUserSessionStream> logger)
{
    private readonly IAsyncStreamReader<KeepUserSessionRequest> _requests = requests;
    private readonly IServerStreamWriter<KeepUserSessionResponse> _responses = responses;
    private readonly ServerCallContext _call = call;
    private readonly Dictionary<string, MapValue> _last = new(StringComparer.Ordinal);
    private string _roomId = string.Empty;
    private string _userSessionId = string.Empty;
    private NplnRoomConnection _owned = null!;
    private int _targetCounter;

    /// <summary>Ведёт поток до закрытия запросом игры, отмены или удаления комнаты. Закрытый поток означает уход игрока.</summary>
    public async Task RunAsync()
    {
        var credential = tokens.ReadSession(NplnBearers.Read(_call), clock.GetUtcNow())
            ?? throw NplnErrors.Unauthenticated("a gamesync session token is required");
        _roomId = credential.GameSessionId;
        _userSessionId = credential.UserSessionId;
        var live = await runner.RunAsync(state => state.Documents.Connection(_roomId, _userSessionId)).ConfigureAwait(false);
        if (live is null)
        {
            throw NplnErrors.PermissionDenied("no gamesync session is open for this token: call IssueToken first");
        }

        _owned = live.Value.Connection;
        var subscription = new NplnWatchSubscription(_roomId, _userSessionId, options.WatchQueueCapacity);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(_call.CancellationToken);
        using var refresh = options.DocumentRefreshInterval > TimeSpan.Zero ? new PeriodicTimer(options.DocumentRefreshInterval, clock) : null;
        hub.Add(subscription);
        var ticking = refresh is null ? Task.CompletedTask : TickAsync(refresh, subscription, stop.Token);
        var reading = ReadRequestsAsync(subscription, stop.Token);
        try
        {
            var running = true;
            while (running && await subscription.Signals.WaitToReadAsync(stop.Token).ConfigureAwait(false))
            {
                while (running && subscription.Signals.TryRead(out var signal))
                {
                    running = await HandleAsync(subscription, signal).ConfigureAwait(false);
                }

                // Отставший читатель переподписывается: иначе он потеряет сигнальные сообщения.
                if (subscription.Overflowed)
                {
                    throw NplnErrors.Of(
                        StatusCode.Unavailable,
                        new Nn.Npln.Errdetails.NError
                        {
                            UnavailableDetailCode = Nn.Npln.Errdetails.NError.Types.UnavailableDetailCode.UnavailableGeneric,
                        },
                        "The GameSync subscriber fell behind and must subscribe again.");
                }
            }
        }
        finally
        {
            stop.Cancel();
            hub.Remove(subscription);
            try
            {
                await Task.WhenAll(ticking, reading).ConfigureAwait(false);
            }
            finally
            {
                // Уход игрока фиксируется при любом исходе потока.
                await runner.RunAsync(state => Leave(state, _roomId, _userSessionId, _owned)).ConfigureAwait(false);
            }
        }
    }

    /// <summary>Обрабатывает сигнал. false: поток завершается.</summary>
    private async Task<bool> HandleAsync(NplnWatchSubscription subscription, NplnWatchSignal signal)
    {
        switch (signal.Kind)
        {
            case NplnWatchSignal.Kinds.Completed:
                return false;
            case NplnWatchSignal.Kinds.Request:
                return await HandleRequestAsync(subscription, signal.Request!).ConfigureAwait(false);
            case NplnWatchSignal.Kinds.Document:
                var change = signal.Event!;
                await PushAsync(signal.TargetId!, change.Change, change.DocumentName!, change.Fields, IsMailbox(change.DocumentName!)).ConfigureAwait(false);
                return true;
            default:
                return await RefreshAsync(subscription).ConfigureAwait(false);
        }
    }

    private async Task<bool> HandleRequestAsync(NplnWatchSubscription subscription, KeepUserSessionRequest request)
    {
        switch (request.RequestTypeCase)
        {
            case KeepUserSessionRequest.RequestTypeOneofCase.Echo when request.Echo.Length > 0:
                await WriteAsync(new KeepUserSessionResponse { Echo = request.Echo }).ConfigureAwait(false);
                return true;
            case KeepUserSessionRequest.RequestTypeOneofCase.UpdateTarget when request.UpdateTarget?.Target is { } target:
                return await WatchAsync(subscription, target).ConfigureAwait(false);
            case KeepUserSessionRequest.RequestTypeOneofCase.DeleteTarget when request.DeleteTarget is not null:
                var deleted = NplnNames.LastSegment(request.DeleteTarget.Name);
                subscription.Forget(deleted);
                foreach (var key in _last.Keys.Where(key => key.StartsWith(deleted + "|", StringComparison.Ordinal)).ToArray())
                {
                    _last.Remove(key);
                }

                await WriteAsync(TargetNotice(deleted, TargetChange.Types.TargetChangeType.Deleted)).ConfigureAwait(false);
                return true;
            default:
                return true;
        }
    }

    /// <summary>Новая цель: подтверждение, текущие документы как EXIST, затем признак конца перечисления.</summary>
    private async Task<bool> WatchAsync(NplnWatchSubscription subscription, Target target)
    {
        var id = NplnNames.LastSegment(target.Name);
        if (id.Length == 0)
        {
            id = (++_targetCounter).ToString(CultureInfo.InvariantCulture);
        }

        var watch = new NplnWatchTarget(id, target.Collection?.Collection ?? string.Empty, target.Documents?.Documents?.ToArray() ?? []);
        await WriteAsync(TargetNotice(id, TargetChange.Types.TargetChangeType.Updated)).ConfigureAwait(false);
        subscription.Watch(watch);
        var listing = await ListingAsync([watch]).ConfigureAwait(false);
        if (listing is null)
        {
            return false;
        }

        foreach (var (targetId, name, fields) in listing)
        {
            await PushAsync(targetId, DocumentChange.Types.DocumentChangeType.Exist, name, fields, force: false).ConfigureAwait(false);
        }

        await WriteAsync(TargetNotice(id, TargetChange.Types.TargetChangeType.Listed)).ConfigureAwait(false);
        return true;
    }

    /// <summary>Повторная отправка текущих документов целей: синтезированные документы меняются без записи игры.</summary>
    private async Task<bool> RefreshAsync(NplnWatchSubscription subscription)
    {
        var targets = subscription.Targets();
        if (targets.Count == 0)
        {
            return true;
        }

        // Комната удалена или игрок переподключился новым потоком: этот поток больше не представляет его.
        var current = await runner.RunAsync(state => state.Documents.Connection(_roomId, _userSessionId)).ConfigureAwait(false);
        var listing = current is null || !ReferenceEquals(current.Value.Connection, _owned)
            ? null
            : await ListingAsync(targets).ConfigureAwait(false);
        if (listing is null)
        {
            logger.LogInformation("KeepUserSession: комната удалена или подключение заменено, поток завершается");
            return false;
        }

        foreach (var (targetId, name, fields) in listing)
        {
            await PushAsync(targetId, DocumentChange.Types.DocumentChangeType.Updated, name, fields, IsMailbox(name)).ConfigureAwait(false);
        }

        return true;
    }

    /// <summary>Не изменившийся документ повторно не отправляется, кроме почтового ящика: его повтор пишется всегда.</summary>
    private async Task PushAsync(string targetId, DocumentChange.Types.DocumentChangeType type, string name, MapValue? fields, bool force)
    {
        var key = targetId + "|" + name;
        if (type == DocumentChange.Types.DocumentChangeType.Deleted)
        {
            _last.Remove(key);
        }
        else
        {
            if (type == DocumentChange.Types.DocumentChangeType.Updated && !force && _last.TryGetValue(key, out var previous) && previous.Equals(fields))
            {
                return;
            }

            _last[key] = fields ?? new MapValue();
        }

        var now = clock.GetUtcNow();
        await WriteAsync(new KeepUserSessionResponse
        {
            DocumentChange = new DocumentChange
            {
                TargetId = targetId,
                DocumentChangeType = type,
                Document = new Document
                {
                    Name = name,
                    Fields = fields ?? new MapValue(),
                    CreateTime = Timestamp.FromDateTimeOffset(now),
                    UpdateTime = Timestamp.FromDateTimeOffset(now),
                },
            },
        }).ConfigureAwait(false);
    }

    private Task<List<(string TargetId, string Name, MapValue Fields)>?> ListingAsync(IReadOnlyList<NplnWatchTarget> targets) =>
        runner.RunAsync(state => state.Documents.Listing(
            _roomId,
            _userSessionId,
            targets.Select(target => (target.Id, target.Collection, target.Documents)).ToArray()));

    private async Task ReadRequestsAsync(NplnWatchSubscription subscription, CancellationToken cancellationToken)
    {
        try
        {
            while (await _requests.MoveNext(cancellationToken).ConfigureAwait(false))
            {
                subscription.Post(new NplnWatchSignal(NplnWatchSignal.Kinds.Request, Request: _requests.Current));
            }
        }
        catch (Exception exception)
        {
            logger.LogDebug(exception, "KeepUserSession: чтение запросов остановлено");
        }

        subscription.Post(NplnWatchSignal.Completed);
    }

    private async Task TickAsync(PeriodicTimer timer, NplnWatchSubscription subscription, CancellationToken cancellationToken)
    {
        try
        {
            while (await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false))
            {
                subscription.Post(NplnWatchSignal.Tick);
            }
        }
        catch (Exception exception)
        {
            logger.LogDebug(exception, "KeepUserSession: периодическое обновление остановлено");
        }
    }

    private Task WriteAsync(KeepUserSessionResponse response) => _responses.WriteAsync(response, _call.CancellationToken);

    private static KeepUserSessionResponse TargetNotice(string targetId, TargetChange.Types.TargetChangeType type) => new()
    {
        TargetChange = new TargetChange { TargetId = targetId, TargetChangeType = type },
    };

    private static bool IsMailbox(string name) => NplnDocumentNames.IsState(name);

    private static bool Leave(NplnSessionState state, string roomId, string userSessionId, NplnRoomConnection owned)
    {
        state.Documents.Disconnect(roomId, userSessionId, owned);
        return true;
    }

}

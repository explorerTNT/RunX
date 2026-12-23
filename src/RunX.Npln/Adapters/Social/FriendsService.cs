using Google.Protobuf;
using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using Microsoft.Extensions.Logging;
using Nn.Npln.Friends.V1;
using RunX.Npln.Domain;
using RunX.Npln.Ports;
using FriendAccount = Nn.Npln.Friends.V1.SubscribeFriendUsersResponse.Types.FriendAccount;

namespace RunX.Npln.Adapters;

/// <summary>
/// Служба nn.npln.friends.v1.Friends: списки друзей и блокировки вызывающего игрока. Список обязан быть
/// его собственным: фиксированный снимок останавливает подготовку сессии игры, и список блокировок
/// никогда не становится готовым.
/// </summary>
public sealed class FriendsService(
    SocialOptions options,
    INplnPlayerDirectory directory,
    SocialStreamLifetime lifetime,
    TimeProvider clock,
    ILogger<FriendsService> logger) : Nn.Npln.Friends.V1.Friends.FriendsBase
{
    /// <summary>Заголовок поля friend_accounts: номер 1, тип 2, один байт на проводе.</summary>
    private const int FieldTagBytes = 1;

    /// <summary>Клиент объявляет себя. Тождество доказано при входе, отвечать нечем, кроме согласия.</summary>
    public override Task<ActivateUserResponse> ActivateUser(ActivateUserRequest request, ServerCallContext context)
    {
        _ = NplnCalls.From(context);
        return Task.FromResult(new ActivateUserResponse());
    }

    public override async Task<ListFriendUsersResponse> ListFriendUsers(ListFriendUsersRequest request, ServerCallContext context)
    {
        var call = NplnCalls.From(context);
        var response = new ListFriendUsersResponse();
        foreach (var friend in await FriendsAsync(call, context.CancellationToken).ConfigureAwait(false))
        {
            response.FriendUsers.Add(ToFriendUser(call, friend));
        }

        return response;
    }

    /// <summary>Должен ответить даже пустым: клиент ждёт его для готовности сессии. У RunX списка блокировки нет.</summary>
    public override Task<ListBlockingUsersResponse> ListBlockingUsers(ListBlockingUsersRequest request, ServerCallContext context)
    {
        _ = NplnCalls.From(context);
        return Task.FromResult(new ListBlockingUsersResponse());
    }

    /// <summary>
    /// Полный снимок, затем изменения и принудительный снимок, а до конца сессии сигнал удержания: закрытый
    /// поток клиент читает как потерю друзей. Одно сообщение не превышает бюджет байт.
    /// </summary>
    public override Task SubscribeFriendUsers(SubscribeFriendUsersRequest request, IServerStreamWriter<SubscribeFriendUsersResponse> responseStream, ServerCallContext context) =>
        SocialStreams.HoldAsync(
            async token =>
            {
                var call = NplnCalls.From(context);
                var snapshot = await SnapshotAsync(call, token).ConfigureAwait(false);
                await WriteSnapshotAsync(responseStream, snapshot, token).ConfigureAwait(false);
                if (snapshot.Count == 0)
                {
                    // Ответ без друзей: известный риск, а не проверенно годный ответ. Пустой список измеренно
                    // обрывал разборщик площадки. Подставить сюда правдиво нечего, поэтому он уходит пустым и громко.
                    logger.LogWarning("NPLN Friends SubscribeFriendUsers: у игрока нет друзей. Пустой список измеренно обрывал разборщик площадки (2162-0001); выдуманный друг хуже сбоя.");
                }
                else
                {
                    logger.LogInformation("NPLN Friends SubscribeFriendUsers: друзей {Count}.", snapshot.Count);
                }

                var now = clock.GetUtcNow();
                var nextBeat = now + options.FriendBeat;
                var nextPoll = now + options.FriendChangePollInterval;
                var nextSnapshot = now + options.FriendSnapshotInterval;
                while (true)
                {
                    var nearest = nextBeat < nextPoll ? nextBeat : nextPoll;
                    if (nextSnapshot < nearest)
                    {
                        nearest = nextSnapshot;
                    }

                    var wait = nearest - clock.GetUtcNow();
                    if (wait > TimeSpan.Zero)
                    {
                        await Task.Delay(wait, clock, token).ConfigureAwait(false);
                    }

                    now = clock.GetUtcNow();
                    if (now >= nextPoll)
                    {
                        nextPoll = now + options.FriendChangePollInterval;
                        var current = await SnapshotAsync(call, token).ConfigureAwait(false);
                        if (!current.SequenceEqual(snapshot))
                        {
                            logger.LogInformation("NPLN Friends SubscribeFriendUsers: список друзей изменился, друзей {Count}.", current.Count);
                            snapshot = current;
                            await WriteSnapshotAsync(responseStream, snapshot, token).ConfigureAwait(false);
                            nextSnapshot = now + options.FriendSnapshotInterval;
                        }
                    }

                    if (now >= nextSnapshot)
                    {
                        nextSnapshot = now + options.FriendSnapshotInterval;
                        logger.LogInformation("NPLN Friends SubscribeFriendUsers: принудительный снимок, друзей {Count}.", snapshot.Count);
                        await WriteSnapshotAsync(responseStream, snapshot, token).ConfigureAwait(false);
                    }

                    if (now >= nextBeat)
                    {
                        nextBeat = now + options.FriendBeat;
                        await responseStream.WriteAsync(KeepAliveMessage(), token).ConfigureAwait(false);
                    }
                }
            },
            lifetime,
            context);

    private async Task<IReadOnlyList<FriendAccount>> SnapshotAsync(NplnCall call, CancellationToken cancellationToken)
    {
        var friends = await FriendsAsync(call, cancellationToken).ConfigureAwait(false);
        var accounts = new List<FriendAccount>(friends.Count);
        foreach (var friend in friends)
        {
            accounts.Add(new FriendAccount { NsaId = friend.ExternalId, Users = { ToFriendUser(call, friend) } });
        }

        return accounts;
    }

    private async Task<IReadOnlyList<NplnPlayer>> FriendsAsync(NplnCall call, CancellationToken cancellationToken) =>
        call.IsAuthenticated ? await directory.ListFriendsAsync(call.UserName!, cancellationToken).ConfigureAwait(false) : [];

    private static FriendUser ToFriendUser(NplnCall call, NplnPlayer friend) => new()
    {
        Name = SocialNames.FriendUser(call.TenantResourceName, call.UserName!, friend.UserName),
        FriendUser_ = SocialNames.User(call.TenantResourceName, friend.UserName),
        NsaId = friend.ExternalId,
        // Присутствие в обе стороны, как между настоящими друзьями. Без этого клиент может считать друга лишённым присутствия.
        Relationship = new FriendUser.Types.Relationship { PresenceDeliverable = true, PresenceReceivable = true },
    };

    private async Task WriteSnapshotAsync(IServerStreamWriter<SubscribeFriendUsersResponse> stream, IReadOnlyList<FriendAccount> accounts, CancellationToken token)
    {
        // Размер части считается вместе с заголовком поля и длиной каждого элемента: так само сообщение укладывается в бюджет.
        var chunks = NplnSizeChunks.Split(accounts, AccountSize, options.FriendMessageBudgetBytes);
        if (chunks.Count == 0)
        {
            // Игрок без друзей получает сообщение только с контрактом удержания.
            await stream.WriteAsync(KeepAliveMessage(), token).ConfigureAwait(false);
            return;
        }

        // Первое сообщение несёт контракт удержания, по которому клиент выдерживает свой таймер.
        for (var index = 0; index < chunks.Count; index++)
        {
            var message = new SubscribeFriendUsersResponse();
            message.FriendAccounts.AddRange(chunks[index]);
            if (index == 0)
            {
                message.KeepAliveInterval = Duration.FromTimeSpan(options.FriendKeepAliveInterval);
            }

            await stream.WriteAsync(message, token).ConfigureAwait(false);
        }
    }

    private static int AccountSize(FriendAccount account)
    {
        var size = account.CalculateSize();
        return size + FieldTagBytes + CodedOutputStream.ComputeLengthSize(size);
    }

    private SubscribeFriendUsersResponse KeepAliveMessage() => new() { KeepAliveInterval = Duration.FromTimeSpan(options.FriendKeepAliveInterval) };
}

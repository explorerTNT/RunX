using Nn.Npln.Friends.V1;
using RunX.Npln.Domain;
using RunX.Npln.Ports;

namespace RunX.Npln.Adapters;

/// <summary>
/// Один поток SubscribePresences: набор присутствия, который клиент держит после последней отправки.
/// Изменение выявляется сравнением с этим набором, а не по событию: атрибуты входят в сравнение,
/// потому что кнопка входа в комнату появляется на смене атрибута, а не только на переходе в ONLINE.
/// </summary>
internal sealed class PresenceSubscription(NplnCall call, IReadOnlySet<string> wanted, IPresenceRegistry presences, INplnPlayerDirectory directory)
{
    private readonly Dictionary<string, Presence> _known = new(StringComparer.Ordinal);

    /// <summary>Присутствие друзей вызывающего на сейчас. Подписка с именами получает только названные.</summary>
    public async Task<IReadOnlyList<Presence>> CurrentAsync(CancellationToken cancellationToken)
    {
        var friends = call.IsAuthenticated ? await directory.ListFriendsAsync(call.UserName!, cancellationToken).ConfigureAwait(false) : [];
        var current = new List<Presence>(friends.Count);
        foreach (var friend in friends)
        {
            var name = SocialNames.Presence(call.TenantResourceName, friend.UserName);
            if (wanted.Count > 0 && !wanted.Contains(name))
            {
                continue;
            }

            var attributes = presences.Lookup(friend.UserName);
            var presence = new Presence { Name = name, State = attributes is null ? State.Offline : State.Online };
            if (attributes is not null)
            {
                foreach (var (key, value) in attributes)
                {
                    presence.Attributes[key] = value;
                }
            }

            current.Add(presence);
        }

        return current;
    }

    /// <summary>Открывающий снимок: весь набор, он же становится известным клиенту.</summary>
    public SubscribePresencesResponse Opening(IReadOnlyList<Presence> current)
    {
        Remember(current);
        return Message(current, current);
    }

    /// <summary>Изменения с прошлой отправки или null, если их нет. Маркер возобновления описывает весь набор.</summary>
    public async Task<SubscribePresencesResponse?> ChangesAsync(CancellationToken cancellationToken)
    {
        var current = await CurrentAsync(cancellationToken).ConfigureAwait(false);
        var changed = current.Where(presence => !_known.TryGetValue(presence.Name, out var known) || !known.Equals(presence)).ToList();
        if (changed.Count == 0)
        {
            return null;
        }

        Remember(current);
        return Message(current, changed);
    }

    private void Remember(IEnumerable<Presence> current)
    {
        _known.Clear();
        foreach (var presence in current)
        {
            _known[presence.Name] = presence.Clone();
        }
    }

    private static SubscribePresencesResponse Message(IReadOnlyList<Presence> all, IReadOnlyList<Presence> sent)
    {
        var set = new SubscribePresencesResponse.Types.Presences
        {
            ResumeToken = NplnPresenceResumeToken.Encode(all.Select(presence => SocialNames.UserOfPresence(presence.Name))),
        };
        set.Presences_.AddRange(sent);
        return new SubscribePresencesResponse { Presences = set };
    }
}

using Microsoft.Extensions.Logging;
using Nn.Npln.Toyohr.V1;
using RunX.Npln.Domain;
using RunX.Npln.Domain.Content;
using RunX.Npln.Ports.Content;

namespace RunX.Npln.Adapters.Content;

/// <summary>
/// Теги отрядов GameRecord. Тег выводится из расписания, правила и отсортированного состава,
/// поэтому один и тот же отряд всегда получает один и тот же тег, и GetTag находит его после
/// InitializeTag. Состав именуется именами игроков, а current заменяется вызывающим.
/// </summary>
public sealed class GameRecordTags(NplnTenant tenant, INplnUgcStore ugc, NplnShortCodes codes, TimeProvider clock, ILogger<GameRecordTags> logger)
{
    public async Task<PrepareTagResponse> PrepareAsync(PrepareTagRequest request, string caller, CancellationToken cancellationToken)
    {
        var tenantName = NplnNames.ResolveTenant(request.Tenant, tenant);
        var tag = await UpsertAsync(tenantName, request.Users, string.Empty, 0, caller, cancellationToken).ConfigureAwait(false);
        logger.LogInformation("GameRecord PrepareTag: игроков {Count}", tag.Users.Count);
        var prepared = new Tag { Name = tag.Name, LeagueSchedule = tag.LeagueSchedule };
        prepared.Users.AddRange(tag.Users.Select(user => NplnContentNames.User(tenantName, user)));
        return new PrepareTagResponse { Tag = prepared };
    }

    public async Task<InitializeTagResponse> InitializeAsync(InitializeTagRequest request, string caller, CancellationToken cancellationToken)
    {
        var tag = await UpsertAsync(tenant.ResourceName, request.Users, request.LeagueSchedule, request.GameRule, caller, cancellationToken).ConfigureAwait(false);
        logger.LogInformation("GameRecord InitializeTag: игроков {Count}, правило {Rule}", tag.Users.Count, request.GameRule);
        return new InitializeTagResponse();
    }

    /// <summary>Известный тег отвечает пустым сообщением; неизвестный NotFound после заголовков.</summary>
    public async Task<GetTagResponse> GetAsync(GetTagRequest request, CancellationToken cancellationToken)
    {
        var id = NplnContentNames.LastSegment(request.Name);
        if (id.Length == 0)
        {
            throw NplnContentException.InvalidArgument("missing tag name");
        }

        if (await ugc.FindTagAsync(id, cancellationToken).ConfigureAwait(false) is null)
        {
            throw NplnContentException.NotFound("Tag", request.Name);
        }

        return new GetTagResponse();
    }

    /// <summary>
    /// Список тегов игрока. Игра не разбирает ответ (пустое сообщение), поэтому список не собирается.
    /// </summary>
    public static SelectTagsResponse Select() => new();

    private async Task<NplnLeagueTag> UpsertAsync(string tenantName, IEnumerable<string> users, string leagueSchedule, int gameRule, string caller, CancellationToken cancellationToken)
    {
        var members = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var user in users)
        {
            var member = NplnContentNames.LastSegment(user);
            if (member.Length == 0)
            {
                continue;
            }

            members.Add(member == "current" ? caller : member);
        }

        // Отряд без названных игроков это отряд вызывающего.
        if (members.Count == 0)
        {
            members.Add(caller);
        }

        var list = members.ToArray();
        var id = codes.Tag(leagueSchedule, gameRule, list);
        var candidate = new NplnLeagueTag(
            id,
            NplnContentNames.Tag(tenantName, id),
            list,
            leagueSchedule,
            gameRule,
            clock.GetUtcNow());
        return await ugc.TagOrAddAsync(candidate, cancellationToken).ConfigureAwait(false);
    }
}

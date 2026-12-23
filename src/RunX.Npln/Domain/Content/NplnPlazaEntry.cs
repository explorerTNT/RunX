namespace RunX.Npln.Domain.Content;

/// <summary>
/// Запись индекса площади: опубликованный документ, его владелец и голоса «Свежо!». Один игрок
/// считается голосом один раз, поэтому голосующие перечислены по именам.
/// </summary>
public sealed record NplnPlazaEntry(
    string Path,
    NplnPlazaKind Kind,
    string Owner,
    string? TweetId,
    long Fresh,
    IReadOnlySet<string> Voters,
    DateTimeOffset Updated);

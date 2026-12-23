namespace RunX.Npln.Domain.Sessions;

/// <summary>
/// Кандидаты измерения задержки Splatoon 3 в порядке ответа настоящей службы. Игра не проверяет
/// имена, регионы и их количество, но настоящий Switch закрывает соединение NPLN примерно через
/// шесть секунд, если серверы не отвечают на пробы, поэтому все кандидаты указывают на один
/// UDP-отвеччик сервера RunX.
/// </summary>
public static class NplnLatencyCandidates
{
    public static readonly IReadOnlyList<(string Suffix, string Region)> All =
    [
        ("eu-01-udp", "europe-central2"),
        ("eu-02-udp", "europe-west2"),
        ("us-01-udp", "northamerica-northeast1"),
        ("us-02-udp", "us-west2"),
        ("jp-01-udp", "asia-northeast1"),
        ("sg-01-udp", "asia-southeast1"),
        ("au-01-udp", "australia-southeast1"),
    ];
}

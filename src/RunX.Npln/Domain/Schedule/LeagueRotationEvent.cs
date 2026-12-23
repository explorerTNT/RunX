namespace RunX.Npln.Domain;

/// <summary>
/// Вызов (League): правило, две стадии, окно события и слоты, в которые оно идёт.
/// Игра требует EventTypeId в атрибутах, правило 0..5, две разные стадии и от 1 до 6 непересекающихся слотов.
/// </summary>
public sealed record LeagueRotationEvent(
    string Id,
    string EventTypeId,
    int Rule,
    IReadOnlyList<int> Stages,
    RotationWindow Window,
    IReadOnlyList<RotationWindow> Slots)
{
    /// <summary>Адрес страницы события, необязателен.</summary>
    public string Url { get; init; } = string.Empty;

    /// <summary>Адрес для QR-кода, необязателен.</summary>
    public string UrlForQr { get; init; } = string.Empty;
}

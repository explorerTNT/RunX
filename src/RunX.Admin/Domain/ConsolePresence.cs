namespace RunX.Admin.Domain;

/// <summary>
/// Присутствие консоли по отметке последнего обращения. Консоль считается в сети, пока
/// отметка свежая; других сведений о том, что консоль в сети, RunX не собирает. Потоки игры
/// отметку не обновляют, поэтому консоль в холле может показываться «не в сети».
/// </summary>
public static class ConsolePresence
{
    /// <summary>Окно присутствия: консоль в сети, если обращалась в пределах двух минут.</summary>
    public static readonly TimeSpan OnlineWindow = TimeSpan.FromMinutes(2);

    /// <summary>Была ли консоль в сети за <see cref="OnlineWindow"/> до момента <paramref name="now"/>.</summary>
    public static bool IsOnline(ConsoleProfile profile, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(profile);
        return profile.LastSeenAt is { } seen && now - seen <= OnlineWindow;
    }
}

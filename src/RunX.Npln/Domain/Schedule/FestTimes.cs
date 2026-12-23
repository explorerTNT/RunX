namespace RunX.Npln.Domain;

/// <summary>Пять моментов фестиваля: открытие, начало, середина, конец и закрытие.</summary>
public sealed record FestTimes(DateTimeOffset Open, DateTimeOffset Start, DateTimeOffset Mid, DateTimeOffset End, DateTimeOffset Close)
{
    /// <summary>Моменты строго возрастают.</summary>
    public bool IsStrictlyOrdered => Open < Start && Start < Mid && Mid < End && End < Close;
}

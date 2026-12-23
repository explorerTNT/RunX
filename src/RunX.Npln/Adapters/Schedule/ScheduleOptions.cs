namespace RunX.Npln.Adapters;

/// <summary>Настройки группы расписаний, раздел Npln:Schedule.</summary>
public sealed class ScheduleOptions
{
    public const string SectionName = "Npln:Schedule";

    /// <summary>На сколько вперёд построена ротация.</summary>
    public TimeSpan Horizon { get; set; } = TimeSpan.FromDays(30);

    /// <summary>За сколько до конца ротации она строится заново, чтобы не закончиться во время игры.</summary>
    public TimeSpan RenewAhead { get; set; } = TimeSpan.FromDays(7);

    /// <summary>Как часто проверяется, не пора ли продлить ротацию.</summary>
    public TimeSpan CheckInterval { get; set; } = TimeSpan.FromHours(1);

    /// <summary>Замечания в настройках; пусто, если они пригодны.</summary>
    public IReadOnlyList<string> Problems()
    {
        var problems = new List<string>();
        if (Horizon < TimeSpan.FromDays(1))
        {
            problems.Add("Npln:Schedule:Horizon должен быть не меньше суток");
        }

        if (RenewAhead < TimeSpan.Zero || RenewAhead >= Horizon)
        {
            problems.Add("Npln:Schedule:RenewAhead должен быть неотрицательным и меньше Horizon");
        }

        if (CheckInterval < TimeSpan.FromMinutes(1) || CheckInterval > RenewAhead)
        {
            problems.Add("Npln:Schedule:CheckInterval должен быть от минуты до RenewAhead");
        }

        return problems;
    }
}

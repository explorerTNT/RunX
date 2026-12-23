using Google.Protobuf.WellKnownTypes;
using Nn.Npln.Common;
using Nn.Npln.Toyohr.V1;
using RunX.Npln.Domain;
using NplnValue = Nn.Npln.Common.Value;

namespace RunX.Npln.Adapters;

/// <summary>Сборка сообщений расписания из ротации: имена ресурсов собираются одной формой, которую разбирает игра.</summary>
internal static class ScheduleMessages
{
    /// <summary>Запись versus: обычная битва, две записи Bankara, X и Лига.</summary>
    public static VsSchedule VsSlot(VsRotationSlot slot, string target, string setId)
    {
        var league = slot[VsRotationSlot.League];
        var x = slot[VsRotationSlot.XBattle];
        return new VsSchedule
        {
            Name = ScheduleResourceNames.VsSchedule(target, slot.Window),
            StartTime = Timestamp.FromDateTimeOffset(slot.Window.Start),
            EndTime = Timestamp.FromDateTimeOffset(slot.Window.End),
            RegularSettings = new RegularSettings { Stages = { slot.RegularStages } },
            BankaraSettings =
            {
                Bankara(slot[VsRotationSlot.BankaraSeries]),
                Bankara(slot[VsRotationSlot.BankaraOpen]),
            },
            XSettings = new XSettings { Rule = x.Rule, Stages = { x.Stages } },
            LeagueSettings = new LeagueSettings { Rule = league.Rule, Stages = { league.Stages } },
            ScheduleSetId = setId,
        };
    }

    /// <summary>Обычная смена кооператива: оружие случайное, награда из таблицы снаряжения.</summary>
    public static CoopSchedule CoopShift(CoopRotationShift shift, string target, string setId)
    {
        var start = Timestamp.FromDateTimeOffset(shift.Window.Start);
        return new CoopSchedule
        {
            Name = ScheduleResourceNames.CoopSchedule(target, shift.ShiftId),
            ScheduleSetId = setId,
            StartTime = start,
            EndTime = Timestamp.FromDateTimeOffset(shift.Window.End),
            ShiftId = shift.ShiftId,
            Timestamp = start,
            Normal = new CoopSchedule.Types.Normal
            {
                Stage = shift.Stage,
                Boss = shift.Boss,
                MainWeapons = { shift.MainWeapons },
                KumaWeapon = shift.KumaWeapon,
                RewardType = shift.RewardType,
                RewardGearId = shift.RewardGearId,
            },
        };
    }

    /// <summary>Вызов (League): идентификатор типа события обязателен в атрибутах, адреса необязательны.</summary>
    public static LeagueSchedule LeagueEvent(LeagueRotationEvent entry, string target, string setId)
    {
        var name = ScheduleResourceNames.LeagueSchedule(target, entry.Id);
        var attributes = new MapValue { Fields = { ["EventTypeId"] = new NplnValue { StringValue = entry.EventTypeId } } };
        if (entry.Url.Length > 0)
        {
            attributes.Fields["Url"] = new NplnValue { StringValue = entry.Url };
        }

        if (entry.UrlForQr.Length > 0)
        {
            attributes.Fields["UrlForQr"] = new NplnValue { StringValue = entry.UrlForQr };
        }

        var schedule = new LeagueSchedule
        {
            Name = name,
            Rule = entry.Rule,
            Stages = { entry.Stages },
            Attributes = attributes,
            ScheduleSetId = setId,
            Timestamp = Timestamp.FromDateTimeOffset(entry.Window.Start),
            StartTime = Timestamp.FromDateTimeOffset(entry.Window.Start),
            EndTime = Timestamp.FromDateTimeOffset(entry.Window.End),
        };
        for (var i = 0; i < entry.Slots.Count; i++)
        {
            schedule.Slots.Add(new LeagueSchedule.Types.Slot
            {
                Name = ScheduleResourceNames.LeagueSlot(name, i + 1),
                StartTime = Timestamp.FromDateTimeOffset(entry.Slots[i].Start),
                EndTime = Timestamp.FromDateTimeOffset(entry.Slots[i].End),
            });
        }

        return schedule;
    }

    private static BankaraSettings Bankara(ModeRotation mode) => new() { Rule = mode.Rule, Stages = { mode.Stages } };
}

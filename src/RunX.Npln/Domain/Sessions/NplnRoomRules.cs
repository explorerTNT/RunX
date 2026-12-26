using Nn.Npln.Common;

namespace RunX.Npln.Domain.Sessions;

/// <summary>Свойства комнаты Splatoon 3: игра видит свои свойства плюс имя конфигурации и код комнаты.</summary>
public static class NplnRoomRules
{
    /// <summary>Последний сегмент конфигурации подбора, как его добавляет настоящая служба.</summary>
    public const string BaseConfigName = "_BaseConfigName";

    /// <summary>Код комнаты в свойствах: пустый, пока хост его не выпустил.</summary>
    public const string AliasSuffix = "_AliasSuffix";

    /// <summary>
    /// Имя конфигурации комнаты: <see cref="BaseConfigName"/> из свойств комнаты, а пока его нет,
    /// конфигурация, с которой комната создана. По нему комната группируется в документах сессии
    /// и в агрегатах активности. Пусто, если комната создана без конфигурации.
    /// </summary>
    public static string ConfigName(NplnRoom room)
    {
        ArgumentNullException.ThrowIfNull(room);
        return NplnValues.TextOf(room.Properties, BaseConfigName) is { Length: > 0 } named ? named : room.ConfigName;
    }

    /// <summary>Свойства новой комнаты. Без конфигурации остаются ровно теми, что прислала игра.</summary>
    public static MapValue InitialProperties(MapValue? requested, string configName) =>
        configName.Length == 0
            ? NplnValues.Copy(requested)
            : NplnValues.Merge(requested, new MapValue
            {
                Fields =
                {
                    [BaseConfigName] = NplnValues.Text(configName),
                    [AliasSuffix] = NplnValues.Text(string.Empty),
                },
            });

    /// <summary>Новые свойства хоста; имя конфигурации и код комнаты переживают обновление, в котором их нет.</summary>
    public static MapValue PropertiesAfterSync(MapValue current, MapValue incoming)
    {
        var preserved = new MapValue();
        foreach (var key in new[] { BaseConfigName, AliasSuffix })
        {
            if (!incoming.Fields.ContainsKey(key) && current.Fields.TryGetValue(key, out var value))
            {
                preserved.Fields[key] = value;
            }
        }

        return preserved.Fields.Count == 0 ? incoming : NplnValues.Merge(incoming, preserved);
    }
}

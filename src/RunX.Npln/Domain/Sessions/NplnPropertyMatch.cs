using Nn.Npln.Common;

namespace RunX.Npln.Domain.Sessions;

/// <summary>
/// Сопоставление свойств комнаты с фильтром поиска. Каждый запрошенный ключ должен совпасть;
/// пустое значение и NullValue означают «любое», а массив в запросе против скаляра в комнате
/// означает «один из перечисленных».
/// </summary>
public static class NplnPropertyMatch
{
    public static bool Matches(MapValue? have, MapValue? want)
    {
        if (want is null)
        {
            return true;
        }

        foreach (var (key, wanted) in want.Fields)
        {
            if (wanted.ValueTypeCase is Value.ValueTypeOneofCase.None or Value.ValueTypeOneofCase.NullValue)
            {
                continue;
            }

            var stored = NplnValues.At(have, key);
            if (wanted.ValueTypeCase == Value.ValueTypeOneofCase.ArrayValue
                && wanted.ArrayValue.Values.Count > 0
                && stored is not null
                && stored.ValueTypeCase != Value.ValueTypeOneofCase.ArrayValue)
            {
                if (wanted.ArrayValue.Values.Any(item => item.Equals(stored)))
                {
                    continue;
                }

                return false;
            }

            if (!Equals(stored, wanted))
            {
                return false;
            }
        }

        return true;
    }
}

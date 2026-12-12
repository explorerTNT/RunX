using System.Globalization;
using System.Text;

namespace RunX.Protocol.Domain;

/// <summary>
/// Адрес станции NEX вида «scheme:/k=v;k=v». Порядок параметров сохраняется: ключ запоминается
/// при первом появлении, поэтому сериализованная форма воспроизводится байт в байт.
/// </summary>
public sealed class StationUrl
{
    private readonly List<string> _keys = [];
    private readonly Dictionary<string, string> _params = [];

    /// <summary>
    /// Создаёт пустой адрес станции с заданной схемой. Пустая схема заменяется на «prudp».
    /// </summary>
    public StationUrl(string scheme = "prudp")
    {
        ArgumentNullException.ThrowIfNull(scheme);

        Scheme = scheme.Length == 0 ? "prudp" : scheme;
    }

    /// <summary>Схема адреса.</summary>
    public string Scheme { get; set; }

    /// <summary>
    /// Разбирает строку вида «scheme:/k=v;k=v». Пустая строка и строка без «:/» дают адрес
    /// без схемы и без параметров: схема по умолчанию не подставляется.
    /// </summary>
    public static StationUrl Parse(string value)
    {
        var url = new StationUrl { Scheme = string.Empty };

        if (string.IsNullOrEmpty(value))
        {
            return url;
        }

        var separator = value.IndexOf(":/", StringComparison.Ordinal);
        if (separator < 0)
        {
            return url;
        }

        url.Scheme = value[..separator];

        var fields = value[(separator + 2)..];
        if (fields.Length == 0)
        {
            return url;
        }

        foreach (var field in fields.Split(';'))
        {
            // Разделитель «=» берётся первый: значение может содержать дальнейшие «=».
            var equalSign = field.IndexOf('=', StringComparison.Ordinal);
            if (equalSign >= 0)
            {
                url.Set(field[..equalSign], field[(equalSign + 1)..]);
            }
        }

        return url;
    }

    /// <summary>
    /// Задаёт параметр, сохраняя порядок первого появления ключа. Повторная запись ключа
    /// меняет значение, не перемещая ключ.
    /// </summary>
    public void Set(string key, string value)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(value);

        if (_params.TryAdd(key, value))
        {
            _keys.Add(key);
        }
        else
        {
            _params[key] = value;
        }
    }

    /// <summary>Задаёт целочисленный параметр.</summary>
    public void SetInt(string key, int value) => Set(key, value.ToString(CultureInfo.InvariantCulture));

    /// <summary>Возвращает строковый параметр или пустую строку, если параметр не задан.</summary>
    public string Get(string key) => _params.TryGetValue(key, out var value) ? value : string.Empty;

    /// <summary>
    /// Возвращает целочисленный параметр или 0, если параметр не задан или не является
    /// 32-битным десятичным числом со знаком.
    /// </summary>
    public int GetInt(string key)
    {
        return _params.TryGetValue(key, out var value)
            && int.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number)
            ? number
            : 0;
    }

    /// <summary>Проверяет, задан ли параметр.</summary>
    public bool Has(string key) => _params.ContainsKey(key);

    /// <summary>
    /// Удаляет параметр из значений и из порядка ключей. Оставлять ключ в порядке нельзя:
    /// он снова вывелся бы как «k=», а отсутствующий параметр и пустой для клиента разные вещи.
    /// </summary>
    public void Remove(string key)
    {
        if (_params.Remove(key))
        {
            _keys.Remove(key);
        }
    }

    /// <summary>Возвращает независимую копию адреса станции, с собственными порядком ключей и значениями.</summary>
    public StationUrl Copy()
    {
        var copy = new StationUrl { Scheme = Scheme };
        foreach (var key in _keys)
        {
            copy.Set(key, _params[key]);
        }

        return copy;
    }

    /// <summary>Возвращает адрес в виде «scheme:/k=v;k=v».</summary>
    public override string ToString()
    {
        var builder = new StringBuilder();

        foreach (var key in _keys)
        {
            if (builder.Length > 0)
            {
                builder.Append(';');
            }

            builder.Append(key).Append('=').Append(_params[key]);
        }

        var joined = builder.ToString();
        return Scheme.Length != 0 ? Scheme + ":/" + joined : joined;
    }
}

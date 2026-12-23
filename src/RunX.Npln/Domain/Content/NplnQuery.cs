namespace RunX.Npln.Domain.Content;

/// <summary>
/// Структурированный запрос к документам игрока в форме Firestore, которую игра посылает в RunQuery:
/// коллекции, фильтр, порядок, курсоры, смещение, предел и проекция.
/// </summary>
public sealed record NplnQuery
{
    /// <summary>Псевдополе порядка и курсора: путь документа.</summary>
    public const string Name = "__name__";

    /// <summary>Путь, под которым ищутся документы. Пустая строка означает всё хранилище.</summary>
    public required string Parent { get; init; }

    /// <summary>Коллекции, из которых берутся документы. Пустой список: любые.</summary>
    public IReadOnlyList<Collection> From { get; init; } = [];

    public Filter? Where { get; init; }

    public IReadOnlyList<Ordering> OrderBy { get; init; } = [];

    public int? Limit { get; init; }

    public int Offset { get; init; }

    public Cursor? StartAt { get; init; }

    public Cursor? EndAt { get; init; }

    /// <summary>Поля проекции: в ответе остаются только они. Пустой список: документ целиком.</summary>
    public IReadOnlyList<string> Projection { get; init; } = [];

    /// <summary>Результат запроса: документы в порядке запроса и число пропущенных смещением.</summary>
    public sealed record Outcome(IReadOnlyList<NplnStoredDocument> Documents, int Skipped);

    /// <summary>Коллекция: идентификатор и поиск ли на любой глубине под родителем.</summary>
    public sealed record Collection(string Id, bool AllDescendants);

    /// <summary>Поле порядка и направление.</summary>
    public sealed record Ordering(string Field, bool Descending);

    /// <summary>Курсор: значения полей порядка и положение до (включительно) или после самого значения.</summary>
    public sealed record Cursor(IReadOnlyList<NplnValue> Values, bool Before);

    /// <summary>Фильтр документов.</summary>
    public abstract record Filter
    {
        /// <summary>Все фильтры выполнены.</summary>
        public sealed record All(IReadOnlyList<Filter> Filters) : Filter;

        /// <summary>Поле в отношении с оператором сравнивается со значением.</summary>
        public sealed record Match(string Field, Comparison Operator, NplnValue Value) : Filter;

        /// <summary>Поле равно пустому значению (не отсутствует).</summary>
        public sealed record IsNull(string Field) : Filter;

        /// <summary>Поле равно нечислу (NaN).</summary>
        public sealed record IsNaN(string Field) : Filter;
    }

    /// <summary>Оператор сравнения поля со значением.</summary>
    public enum Comparison
    {
        LessThan = 0,
        LessOrEqual = 1,
        Greater = 2,
        GreaterOrEqual = 3,
        Equal = 4,
        NotEqual = 5,
        ArrayContains = 6,
        In = 7,
        ArrayContainsAny = 8,
        NotIn = 9,

        /// <summary>Оператор не задан: такому сравнению не отвечает ни один документ.</summary>
        None = 10,
    }
}

namespace RunX.Identity.Domain;

/// <summary>
/// Случайный внутренний идентификатор аккаунта RunX. Выдаётся генератором случайных чисел
/// и не связан с идентификаторами Nintendo.
/// </summary>
public readonly record struct AccountId(ulong Value)
{
    /// <summary>Нулевое значение: идентификатор не задан.</summary>
    public static AccountId None => new(0);

    /// <summary>Возвращает true, если идентификатор не задан.</summary>
    public bool IsNone => this.Value == 0;

    /// <summary>Возвращает шестнадцатеричное представление идентификатора.</summary>
    public override string ToString() => this.Value.ToString("x16");
}

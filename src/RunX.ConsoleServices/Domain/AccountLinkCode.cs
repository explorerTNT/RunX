namespace RunX.ConsoleServices.Domain;

/// <summary>Выданный код привязки: значение для консоли и срок его действия.</summary>
/// <param name="Code">Значение кода: подписанный токен в компактной записи.</param>
/// <param name="ExpiresAt">Срок действия в UTC. Код недействителен начиная с этого момента.</param>
public sealed record AccountLinkCode(string Code, DateTimeOffset ExpiresAt)
{
    /// <summary>Не выводит значение кода.</summary>
    public override string ToString() => $"AccountLinkCode {{ ExpiresAt = {ExpiresAt:O} }}";
}

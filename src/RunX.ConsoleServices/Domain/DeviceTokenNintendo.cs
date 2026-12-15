namespace RunX.ConsoleServices.Domain;

/// <summary>Блок <c>nintendo</c> токена устройства.</summary>
/// <param name="Sn">Синтетический серийный номер консоли.</param>
/// <param name="Pc">Код продукта консоли.</param>
/// <param name="Dt">Тип устройства.</param>
/// <param name="Ist">Признак <c>ist</c> из запроса, перенесённый в токен.</param>
public sealed record DeviceTokenNintendo(string Sn, string Pc, string Dt, bool Ist);

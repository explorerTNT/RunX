using System.Text.Json.Serialization;

namespace RunX.ConsoleServices.Domain;

/// <summary>Блок <c>nintendo</c> анонимного токена BaaS: сведения о консоли.</summary>
/// <param name="DeviceType">Тип устройства.</param>
/// <param name="ProductCode">Код продукта консоли.</param>
/// <param name="DeviceId">Синтетический идентификатор устройства консоли.</param>
/// <param name="SerialNumber">Синтетический серийный номер консоли.</param>
/// <param name="Ist">Признак <c>ist</c>.</param>
public sealed record BaasTokenDevice(
    [property: JsonPropertyName("dt")] string DeviceType,
    [property: JsonPropertyName("pc")] string ProductCode,
    [property: JsonPropertyName("di")] string DeviceId,
    [property: JsonPropertyName("sn")] string SerialNumber,
    [property: JsonPropertyName("ist")] bool Ist);

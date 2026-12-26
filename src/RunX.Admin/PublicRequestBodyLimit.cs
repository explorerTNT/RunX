using Microsoft.AspNetCore.Http.Metadata;

namespace RunX.Admin;

/// <summary>
/// Предел размера тела запроса публичного маршрута: Kestrel отвечает 413, не читая тело
/// целиком. Применяется к маршрутам, которые разбирают тело.
/// </summary>
public sealed class PublicRequestBodyLimit(long maxRequestBodySize) : IRequestSizeLimitMetadata
{
    /// <inheritdoc />
    public long? MaxRequestBodySize => maxRequestBodySize;
}

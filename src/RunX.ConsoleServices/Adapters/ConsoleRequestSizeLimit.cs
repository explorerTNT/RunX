using Microsoft.AspNetCore.Http.Metadata;

namespace RunX.ConsoleServices.Adapters;

/// <summary>
/// Предел размера тела запроса для служб, которые разбирают тело: Kestrel отвечает 413, не
/// читая тело целиком. К вызовам dragons предел не относится: их тела не читаются.
/// </summary>
public sealed class ConsoleRequestSizeLimit(long maxRequestBodySize) : IRequestSizeLimitMetadata
{
    /// <inheritdoc />
    public long? MaxRequestBodySize => maxRequestBodySize;
}

namespace Chronicles.Diagnostics;

/// <summary>
/// Tags set on change feed processing activities. <c>error.type</c> follows the OpenTelemetry
/// semantic conventions.
/// </summary>
public static class ChroniclesTags
{
    public const string StoreName = "chronicles.store.name";
    public const string SubscriptionName = "chronicles.subscription.name";
    public const string BatchSize = "chronicles.batch.size";
    public const string EventName = "chronicles.event.name";
    public const string StreamId = "chronicles.stream.id";
    public const string EventVersion = "chronicles.event.version";
    public const string CorrelationId = "chronicles.event.correlation_id";
    public const string ProcessorType = "chronicles.processor.type";
    public const string ErrorType = "error.type";
}

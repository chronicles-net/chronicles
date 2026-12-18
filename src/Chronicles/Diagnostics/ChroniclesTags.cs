namespace Chronicles.Diagnostics;

/// <summary>
/// Tags set on change feed processing activities. <c>error.type</c> follows the OpenTelemetry
/// semantic conventions.
/// </summary>
public static class ChroniclesTags
{
    /// <summary>The name of the document store.</summary>
    public const string StoreName = "chronicles.store.name";
    /// <summary>The name of the subscription.</summary>
    public const string SubscriptionName = "chronicles.subscription.name";
    /// <summary>The number of changes in the batch.</summary>
    public const string BatchSize = "chronicles.batch.size";
    /// <summary>The name of the event.</summary>
    public const string EventName = "chronicles.event.name";
    /// <summary>The id of the stream the event belongs to.</summary>
    public const string StreamId = "chronicles.stream.id";
    /// <summary>The version of the event in its stream.</summary>
    public const string EventVersion = "chronicles.event.version";
    /// <summary>The correlation id of the event, if it has one.</summary>
    public const string CorrelationId = "chronicles.event.correlation_id";
    /// <summary>The type of the event processor.</summary>
    public const string ProcessorType = "chronicles.processor.type";
    /// <summary>The type of the exception, when processing fails.</summary>
    public const string ErrorType = "error.type";
}

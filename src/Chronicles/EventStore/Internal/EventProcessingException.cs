namespace Chronicles.EventStore.Internal;

/// <summary>
/// Thrown when an event processor fails, after the failure has been passed to the
/// <see cref="IEventSubscriptionExceptionHandler"/> with the event that failed.
/// It stops processing of the batch, as the original exception did.
/// </summary>
internal sealed class EventProcessingException(Exception innerException)
    : Exception(innerException.Message, innerException);

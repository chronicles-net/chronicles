namespace Chronicles.EventStore.Internal;

/// <summary>
/// Thrown when an event processor fails, after the failure has been passed to the
/// <see cref="IEventSubscriptionExceptionHandler"/> with the event that failed.
/// It stops processing of the batch, as the original exception did.
/// </summary>
/// <param name="innerException">The exception the event processor threw.</param>
/// <param name="handlerException">The exception the exception handler threw, if it failed.</param>
internal sealed class EventProcessingException(
    Exception innerException,
    Exception? handlerException = null)
    : Exception(innerException.Message, innerException)
{
    public Exception? HandlerException { get; } = handlerException;
}

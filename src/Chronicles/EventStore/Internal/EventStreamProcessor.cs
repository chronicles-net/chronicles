using Chronicles.Diagnostics;

namespace Chronicles.EventStore.Internal;

internal class EventStreamProcessor(
    string? categoryName,
    IEnumerable<IEventProcessor> processors,
    IEventSubscriptionExceptionHandler exceptionHandler)
    : IEventStreamProcessor
{
    private readonly string categoryName = categoryName ?? string.Empty;
    private readonly IEnumerable<IEventProcessor> processors = processors;

    public async Task ProcessAsync(
      IReadOnlyCollection<StreamEvent> changes,
      CancellationToken cancellationToken)
    {
        var groups = changes
            .Where(e => e.Data is not StreamMetadataDocument)
            .Where(e => string.IsNullOrEmpty(categoryName)
                     || e.Metadata.StreamId.Category.Equals(categoryName, StringComparison.OrdinalIgnoreCase))
            .GroupBy(e => e.Metadata.StreamId);

        foreach (var processor in processors)
        {
            foreach (var group in groups)
            {
                var count = group.Count();
                var context = new StateContext();
                foreach (var evt in group)
                {
                    await ConsumeAsync(
                        processor,
                        evt,
                        context,
                        hasMore: --count > 0,
                        cancellationToken);
                }
            }
        }
    }

    private async Task ConsumeAsync(
        IEventProcessor processor,
        StreamEvent evt,
        StateContext context,
        bool hasMore,
        CancellationToken cancellationToken)
    {
        using var activity = ChroniclesActivitySource.StartEvent(evt, processor.GetType());

        try
        {
            await processor.ConsumeAsync(
                evt,
                context,
                hasMore,
                cancellationToken);
        }
        catch (Exception ex)
        {
            activity.SetFailed(ex, cancellationToken);

            // Handle the failure within the event's activity, with the event that failed.
            try
            {
                await exceptionHandler.HandleAsync(ex, evt, cancellationToken);
            }
            catch (Exception handlerException)
            {
                throw new EventProcessingException(ex, handlerException);
            }

            throw new EventProcessingException(ex);
        }
    }
}

using Chronicles.Diagnostics;
using Microsoft.Azure.Cosmos;

namespace Chronicles.Documents.Internal;

internal class DocumentSubscription<TDocument, TProcessor>
    : IDocumentSubscription
    where TProcessor : IDocumentProcessor<TDocument>
    where TDocument : class
{
    private readonly string? storeName;
    private readonly TProcessor processor;
    private readonly ChangeFeedProcessor changeFeed;

    public DocumentSubscription(
        string storeName,
        string subscriptionName,
        IChangeFeedFactory changeFeedFactory,
        TProcessor processor)
    {
        SubscriptionName = subscriptionName;
        this.storeName = storeName;
        this.processor = processor;
        this.changeFeed = changeFeedFactory
            .Create<TDocument>(
                storeName,
                subscriptionName,
                ProcessAsync,
                processor.ErrorAsync);
    }

    public string SubscriptionName { get; }

    public Task StartAsync(CancellationToken cancellationToken)
        => changeFeed.StartAsync();

    public Task StopAsync(CancellationToken cancellationToken)
        => changeFeed.StopAsync();

    private async Task ProcessAsync(
        IReadOnlyCollection<TDocument> changes,
        CancellationToken cancellationToken)
    {
        using var activity = ChroniclesActivitySource.StartBatch(
            storeName,
            SubscriptionName,
            changes.Count);

        try
        {
            await processor.ProcessAsync(changes, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            // The change feed processor passes the exception to ErrorAsync and retries the batch.
            activity.SetFailed(ex);
            throw;
        }
    }
}

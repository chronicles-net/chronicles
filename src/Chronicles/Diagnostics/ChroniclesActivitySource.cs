using System.Diagnostics;

namespace Chronicles.Diagnostics;

/// <summary>
/// Traces change feed processing, so that logs and outgoing calls made while processing a batch
/// of changes, or an event in it, share its trace, and a failure is recorded as failed.
/// Add <see cref="Name"/> as a source to OpenTelemetry tracing to record the activities.
/// </summary>
public static class ChroniclesActivitySource
{
    /// <summary>The name of the <see cref="ActivitySource"/> used for change feed processing.</summary>
    public const string Name = "Chronicles";

    private static readonly ActivitySource Source = new(
        Name,
        typeof(ChroniclesActivitySource).Assembly.GetName().Version?.ToString());

    /// <summary>
    /// Starts the activity for processing one batch of changes from a subscription. It starts a
    /// new trace, because the change feed processor runs outside any request.
    /// </summary>
    internal static Activity? StartBatch(
        string? storeName,
        string subscriptionName,
        int changeCount)
    {
        if (!Source.HasListeners())
        {
            return null;
        }

        // The change feed processor's loop can carry the activity that was current when it
        // started. A batch is not part of that, so start a new trace.
        Activity.Current = null;

        return Source.StartActivity(
            $"process {subscriptionName}",
            ActivityKind.Consumer,
            parentContext: default,
            tags:
            [
                new(ChroniclesTags.StoreName, storeName),
                new(ChroniclesTags.SubscriptionName, subscriptionName),
                new(ChroniclesTags.BatchSize, changeCount),
            ]);
    }

    /// <summary>
    /// Starts the activity for one event processor consuming one event, as a child of the batch.
    /// </summary>
    internal static Activity? StartEvent(
        EventStore.StreamEvent evt,
        Type processorType)
    {
        if (!Source.HasListeners())
        {
            return null;
        }

        return Source.StartActivity(
            $"process {evt.Metadata.Name}",
            ActivityKind.Internal,
            parentContext: default,
            tags:
            [
                new(ChroniclesTags.EventName, evt.Metadata.Name),
                new(ChroniclesTags.StreamId, (string)evt.Metadata.StreamId),
                new(ChroniclesTags.EventVersion, (long)evt.Metadata.Version),
                new(ChroniclesTags.CorrelationId, evt.Metadata.CorrelationId),
                new(ChroniclesTags.ProcessorType, processorType.Name),
            ]);
    }

    /// <summary>
    /// Returns the current activity if it is the activity of a batch, so a failure caught while
    /// processing the batch can be recorded on it.
    /// </summary>
    internal static Activity? CurrentBatch
        => Activity.Current is { Kind: ActivityKind.Consumer } current
        && current.Source == Source
            ? current
            : null;

    /// <summary>
    /// Marks the activity as failed, unless the exception is the cancellation of
    /// <paramref name="cancellationToken"/>, as when the subscription stops.
    /// </summary>
    internal static void SetFailed(
        this Activity? activity,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (exception is OperationCanceledException && cancellationToken.IsCancellationRequested)
        {
            return;
        }

        activity.SetFailed(exception);
    }

    /// <summary>
    /// Marks the activity as failed. The exception itself is left to the exception handler or
    /// log, so it is not recorded twice.
    /// </summary>
    internal static void SetFailed(
        this Activity? activity,
        Exception exception)
    {
        if (activity == null)
        {
            return;
        }

        activity.SetStatus(ActivityStatusCode.Error, exception.Message);
        activity.SetTag(ChroniclesTags.ErrorType, exception.GetType().FullName);
    }
}

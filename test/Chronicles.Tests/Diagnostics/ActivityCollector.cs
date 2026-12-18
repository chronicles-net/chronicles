using System.Collections.Concurrent;
using System.Diagnostics;
using Chronicles.Diagnostics;

namespace Chronicles.Tests.Diagnostics;

/// <summary>
/// Collects the Chronicles activities that match a filter. Tests run in parallel, so each test
/// filters on its own subscription name or stream id to see only its own activities.
/// </summary>
internal sealed class ActivityCollector : IDisposable
{
    private readonly ConcurrentQueue<Activity> activities = new();
    private readonly ActivityListener listener;

    public ActivityCollector(string tag, string value)
    {
        listener = new ActivityListener
        {
            ShouldListenTo = s => s.Name == ChroniclesActivitySource.Name,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = a =>
            {
                if (a.GetTagItem(tag) as string == value)
                {
                    activities.Enqueue(a);
                }
            },
        };
        ActivitySource.AddActivityListener(listener);
    }

    public IReadOnlyList<Activity> Activities => [.. activities];

    public void Dispose() => listener.Dispose();
}

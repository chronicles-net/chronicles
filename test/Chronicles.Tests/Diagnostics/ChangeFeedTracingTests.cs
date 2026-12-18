using System.Diagnostics;
using Chronicles.Diagnostics;
using Chronicles.Documents;
using Chronicles.Documents.Internal;
using Chronicles.EventStore;
using Chronicles.EventStore.Internal;
using Microsoft.Azure.Cosmos;
using NSubstitute;

namespace Chronicles.Tests.Diagnostics;

public class ChangeFeedTracingTests
{
    public class TestProcessor : IDocumentProcessor<TestDocument>
    {
        public virtual Task ProcessAsync(IReadOnlyCollection<TestDocument> changes, CancellationToken cancellationToken)
            => Task.CompletedTask;

        public virtual Task ErrorAsync(string leaseToken, Exception exception)
            => Task.CompletedTask;
    }

    public record TestDocument(string Id);

    private static (DocumentSubscription<TestDocument, TestProcessor> Subscription, Container.ChangesHandler<TestDocument> Handler) CreateSubscription(
        string subscriptionName,
        TestProcessor processor)
    {
        Container.ChangesHandler<TestDocument>? handler = null;
        var factory = Substitute.For<IChangeFeedFactory>();
        factory
            .Create(
                Arg.Any<string?>(),
                Arg.Any<string>(),
                Arg.Do<Container.ChangesHandler<TestDocument>>(h => handler = h),
                Arg.Any<Container.ChangeFeedMonitorErrorDelegate?>())
            .Returns(Substitute.For<ChangeFeedProcessor>());

        var subscription = new DocumentSubscription<TestDocument, TestProcessor>(
            "store",
            subscriptionName,
            factory,
            processor);

        return (subscription, handler!);
    }

    private static StreamEvent CreateEvent(string streamId, string name, long version)
        => new(
            new object(),
            new EventMetadata(
                name,
                "correlation",
                null,
                new StreamId("category", streamId),
                DateTimeOffset.UtcNow,
                version));

    [Fact]
    public async Task Should_Trace_Each_Batch_In_A_New_Trace()
    {
        var subscriptionName = Guid.NewGuid().ToString();
        using var collector = new ActivityCollector(ChroniclesTags.SubscriptionName, subscriptionName);
        var (_, handler) = CreateSubscription(subscriptionName, Substitute.For<TestProcessor>());
        using var ambient = new Activity("ambient").Start();

        await handler.Invoke(
            [new TestDocument("1"), new TestDocument("2")],
            TestContext.Current.CancellationToken);

        var activity = collector.Activities.Single();
        activity.DisplayName.Should().Be($"process {subscriptionName}");
        activity.Kind.Should().Be(ActivityKind.Consumer);
        activity.Status.Should().Be(ActivityStatusCode.Unset);
        activity.ParentId.Should().BeNull();
        activity.TraceId.Should().NotBe(ambient.TraceId);
        activity.GetTagItem(ChroniclesTags.StoreName).Should().Be("store");
        activity.GetTagItem(ChroniclesTags.BatchSize).Should().Be(2);
        Activity.Current.Should().BeSameAs(ambient);
    }

    [Fact]
    public async Task Should_Mark_Failed_Batch_And_Rethrow()
    {
        var subscriptionName = Guid.NewGuid().ToString();
        using var collector = new ActivityCollector(ChroniclesTags.SubscriptionName, subscriptionName);
        var processor = Substitute.For<TestProcessor>();
        var exception = new InvalidOperationException("Boom");
        processor
            .ProcessAsync(default!, TestContext.Current.CancellationToken)
            .ReturnsForAnyArgs(Task.FromException(exception));
        var (_, handler) = CreateSubscription(subscriptionName, processor);

        var act = () => handler.Invoke([new TestDocument("1")], TestContext.Current.CancellationToken);

        (await act.Should().ThrowAsync<InvalidOperationException>()).Which.Should().BeSameAs(exception);
        var activity = collector.Activities.Single();
        activity.Status.Should().Be(ActivityStatusCode.Error);
        activity.StatusDescription.Should().Be("Boom");
        activity.GetTagItem(ChroniclesTags.ErrorType).Should().Be(typeof(InvalidOperationException).FullName);
    }

    [Fact]
    public async Task Should_Not_Mark_Batch_Failed_When_Stopping()
    {
        var subscriptionName = Guid.NewGuid().ToString();
        using var collector = new ActivityCollector(ChroniclesTags.SubscriptionName, subscriptionName);
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        var processor = Substitute.For<TestProcessor>();
        processor
            .ProcessAsync(default!, TestContext.Current.CancellationToken)
            .ReturnsForAnyArgs(Task.FromCanceled(cts.Token));
        var (_, handler) = CreateSubscription(subscriptionName, processor);

        var act = () => handler.Invoke([new TestDocument("1")], cts.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
        collector.Activities.Single().Status.Should().Be(ActivityStatusCode.Unset);
    }

    [Fact]
    public async Task Should_Trace_Each_Event_Within_Current_Activity()
    {
        var streamId = Guid.NewGuid().ToString();
        using var collector = new ActivityCollector(ChroniclesTags.StreamId, $"category.{streamId}");
        var processor = Substitute.For<IEventProcessor>();
        var sut = new EventStreamProcessor(
            "category",
            [processor],
            Substitute.For<IEventSubscriptionExceptionHandler>());
        using var batch = new Activity("batch").Start();

        await sut.ProcessAsync(
            [CreateEvent(streamId, "Started", 1), CreateEvent(streamId, "Ended", 2)],
            TestContext.Current.CancellationToken);

        collector.Activities.Select(a => a.DisplayName).Should().Equal("process Started", "process Ended");
        collector.Activities.Should().AllSatisfy(a =>
        {
            a.Kind.Should().Be(ActivityKind.Internal);
            a.ParentSpanId.Should().Be(batch.SpanId);
            a.GetTagItem(ChroniclesTags.CorrelationId).Should().Be("correlation");
            a.GetTagItem(ChroniclesTags.ProcessorType).Should().Be(processor.GetType().Name);
        });
        collector.Activities.Select(a => a.GetTagItem(ChroniclesTags.EventVersion)).Should().Equal(1L, 2L);
    }

    [Fact]
    public async Task Should_Handle_Failed_Event_Within_Its_Activity()
    {
        var streamId = Guid.NewGuid().ToString();
        using var collector = new ActivityCollector(ChroniclesTags.StreamId, $"category.{streamId}");
        var failing = CreateEvent(streamId, "Started", 1);
        var exception = new InvalidOperationException("Boom");
        var processor = Substitute.For<IEventProcessor>();
#pragma warning disable CA2012 // NSubstitute setup consumes the ValueTask
        processor
            .ConsumeAsync(failing, Arg.Any<IStateContext>(), Arg.Any<bool>(), Arg.Any<CancellationToken>())
            .Returns(ValueTask.FromException(exception));
        var exceptionHandler = Substitute.For<IEventSubscriptionExceptionHandler>();
        Activity? handlerActivity = null;
        exceptionHandler
            .HandleAsync(default!, default, TestContext.Current.CancellationToken)
            .ReturnsForAnyArgs(_ =>
            {
                handlerActivity = Activity.Current;
                return ValueTask.CompletedTask;
            });
#pragma warning restore CA2012
        var sut = new EventStreamProcessor("category", [processor], exceptionHandler);

        var act = () => sut.ProcessAsync(
            [failing, CreateEvent(streamId, "Ended", 2)],
            TestContext.Current.CancellationToken);

        (await act.Should().ThrowAsync<EventProcessingException>()).Which.InnerException.Should().BeSameAs(exception);
        await exceptionHandler.Received(1).HandleAsync(exception, failing, Arg.Any<CancellationToken>());
        var activity = collector.Activities.Single();
        activity.Status.Should().Be(ActivityStatusCode.Error);
        handlerActivity.Should().BeSameAs(activity);
    }

    [Fact]
    public async Task Should_Not_Handle_Failed_Event_Twice_And_Mark_Batch_Failed()
    {
        var subscriptionName = Guid.NewGuid().ToString();
        using var collector = new ActivityCollector(ChroniclesTags.SubscriptionName, subscriptionName);
        var exceptionHandler = Substitute.For<IEventSubscriptionExceptionHandler>();
        var streamProcessor = Substitute.For<IEventStreamProcessor>();
        streamProcessor
            .ProcessAsync(default!, TestContext.Current.CancellationToken)
            .ReturnsForAnyArgs(Task.FromException(new EventProcessingException(new InvalidOperationException("Boom"))));
        var processor = new EventDocumentProcessor(exceptionHandler, [streamProcessor]);
        var factory = Substitute.For<IChangeFeedFactory>();
        Container.ChangesHandler<StreamEvent>? handler = null;
        factory
            .Create(
                Arg.Any<string?>(),
                Arg.Any<string>(),
                Arg.Do<Container.ChangesHandler<StreamEvent>>(h => handler = h),
                Arg.Any<Container.ChangeFeedMonitorErrorDelegate?>())
            .Returns(Substitute.For<ChangeFeedProcessor>());
        _ = new DocumentSubscription<StreamEvent, EventDocumentProcessor>("store", subscriptionName, factory, processor);

        await handler!.Invoke([CreateEvent("1", "Started", 1)], TestContext.Current.CancellationToken);

        await exceptionHandler.DidNotReceiveWithAnyArgs().HandleAsync(default!, default, default);
        var activity = collector.Activities.Single();
        activity.Status.Should().Be(ActivityStatusCode.Error);
        activity.StatusDescription.Should().Be("Boom");
    }

    private static (Container.ChangesHandler<StreamEvent> Handler, IEventSubscriptionExceptionHandler ExceptionHandler) CreateEventSubscription(
        string subscriptionName,
        IEventStreamProcessor streamProcessor,
        IEventSubscriptionExceptionHandler? exceptionHandler = null)
    {
        exceptionHandler ??= Substitute.For<IEventSubscriptionExceptionHandler>();
        var processor = new EventDocumentProcessor(exceptionHandler, [streamProcessor]);
        var factory = Substitute.For<IChangeFeedFactory>();
        Container.ChangesHandler<StreamEvent>? handler = null;
        factory
            .Create(
                Arg.Any<string?>(),
                Arg.Any<string>(),
                Arg.Do<Container.ChangesHandler<StreamEvent>>(h => handler = h),
                Arg.Any<Container.ChangeFeedMonitorErrorDelegate?>())
            .Returns(Substitute.For<ChangeFeedProcessor>());
        _ = new DocumentSubscription<StreamEvent, EventDocumentProcessor>("store", subscriptionName, factory, processor);

        return (handler!, exceptionHandler);
    }

    [Fact]
    public async Task Should_Propagate_Failing_Exception_Handler_Without_Calling_It_Again()
    {
        var subscriptionName = Guid.NewGuid().ToString();
        using var collector = new ActivityCollector(ChroniclesTags.SubscriptionName, subscriptionName);
        var failing = CreateEvent(Guid.NewGuid().ToString(), "Started", 1);
        var eventProcessor = Substitute.For<IEventProcessor>();
        var exceptionHandler = Substitute.For<IEventSubscriptionExceptionHandler>();
        var handlerException = new InvalidOperationException("Handler failed");
#pragma warning disable CA2012 // NSubstitute setup consumes the ValueTask
        eventProcessor
            .ConsumeAsync(default!, default!, default, TestContext.Current.CancellationToken)
            .ReturnsForAnyArgs(ValueTask.FromException(new InvalidOperationException("Boom")));
        exceptionHandler
            .HandleAsync(default!, default, TestContext.Current.CancellationToken)
            .ReturnsForAnyArgs(ValueTask.FromException(handlerException));
#pragma warning restore CA2012
        var (handler, _) = CreateEventSubscription(
            subscriptionName,
            new EventStreamProcessor("category", [eventProcessor], exceptionHandler),
            exceptionHandler);

        var act = () => handler.Invoke([failing], TestContext.Current.CancellationToken);

        (await act.Should().ThrowAsync<InvalidOperationException>()).Which.Should().BeSameAs(handlerException);
        await exceptionHandler.ReceivedWithAnyArgs(1).HandleAsync(default!, default, default);
        collector.Activities.Single().Status.Should().Be(ActivityStatusCode.Error);
    }

    [Fact]
    public async Task Should_Not_Mark_Batch_Failed_When_Event_Processing_Is_Cancelled()
    {
        var subscriptionName = Guid.NewGuid().ToString();
        using var collector = new ActivityCollector(ChroniclesTags.SubscriptionName, subscriptionName);
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        var streamProcessor = Substitute.For<IEventStreamProcessor>();
        streamProcessor
            .ProcessAsync(default!, TestContext.Current.CancellationToken)
            .ReturnsForAnyArgs(Task.FromException(new EventProcessingException(new OperationCanceledException(cts.Token))));
        var (handler, _) = CreateEventSubscription(subscriptionName, streamProcessor);

        await handler.Invoke([CreateEvent("1", "Started", 1)], cts.Token);

        collector.Activities.Single().Status.Should().Be(ActivityStatusCode.Unset);
    }

    [Fact]
    public async Task Should_Not_Mark_Batch_Failed_When_Stream_Processing_Is_Cancelled()
    {
        var subscriptionName = Guid.NewGuid().ToString();
        using var collector = new ActivityCollector(ChroniclesTags.SubscriptionName, subscriptionName);
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        var streamProcessor = Substitute.For<IEventStreamProcessor>();
        streamProcessor
            .ProcessAsync(default!, TestContext.Current.CancellationToken)
            .ReturnsForAnyArgs(Task.FromCanceled(cts.Token));
        var (handler, _) = CreateEventSubscription(subscriptionName, streamProcessor);

        await handler.Invoke([CreateEvent("1", "Started", 1)], cts.Token);

        collector.Activities.Single().Status.Should().Be(ActivityStatusCode.Unset);
    }
}

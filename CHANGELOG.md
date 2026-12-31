# Changelog

All notable changes to **Chronicles** will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added
- **Tracing:** Change feed subscriptions start an activity for each batch, and event subscriptions also start one for each event an event processor consumes, from the `Chronicles` activity source (`ChroniclesActivitySource.Name`). Logs and outgoing calls made while processing share the trace, and failures are marked as failed. See [Event Subscriptions](docs/event-subscriptions.md#tracing).

### Changed
- **Event subscriptions:** Change-feed lease-lost errors (lease taken over by or rebalanced to another instance, e.g. during scale-out or rollout) are no longer forwarded to `IEventSubscriptionExceptionHandler`. These are expected; the new lease owner resumes from the last checkpoint.

### Fixed
- **Testing:** The in-memory document reader now supports the Cosmos DB LINQ `IsNull()` extension in both streamed and paged queries.
- **Cosmos DB emulator:** Queries and event subscriptions work again against the classic (2.14.x) Cosmos DB emulator with Microsoft.Azure.Cosmos 3.65.0 or later. That SDK version sends a serialization-formats header the classic emulator rejects with `400 BadRequest`, which also stopped change feed processors from starting. As a temporary workaround, clients that connect to the emulator (`UseCosmosEmulator()` or an emulator connection string) now send the header value earlier SDK versions sent. Azure and the Linux-based (vNext) emulator are not affected, and other connections are unchanged.
- **Event subscriptions:** `IEventSubscriptionExceptionHandler` now receives the event that failed when an event processor throws. It was always `null`.
- Event store internal tests now use `EventDocumentBase` document writers and transactions, matching the event document pipeline.
- Document store initialization (`CreateDatabaseIfNotExistsAsync`/`CreateContainerIfNotExistsAsync` for documents and the subscription/lease container) now retries with backoff on the transient Cosmos DB "not yet available for read" error (404, substatus 1013). This commonly occurred against the Cosmos DB emulator when multiple services/processors raced to create the same database or container concurrently, e.g. in local Aspire setups.

### Removed

- **Event metadata:** Removed `EventMetadata.EventId` from the public API. This is a breaking change for consumers that accessed this property directly.

## [1.0.0] - 2026-03-06

### Added

- **Event sourcing:** Append-only event streams with optimistic concurrency (`StreamId`, `IEventStreamWriter`, `IEventStreamReader`)
- **CQRS:** Command handlers with state projections (`ICommandHandler<TCommand, TState>`, `IStatelessCommandHandler<TCommand>`, `IStateProjection<TState>`)
- **Document Store:** Read-model projections via Cosmos DB change feed (`IDocumentProjection<TDocument>`, `IDocumentReader<T>`, `IDocumentWriter<T>`)
- **Event Evolution:** Backward-compatible event schema evolution with aliases, upcasting, and fault-tolerant deserialization
- **Stream deletion safety:** `expectedVersion` parameter on `DeleteStreamAsync` for safe concurrent deletion with optimistic concurrency
- **Stream close:** `CloseAsync` on `IEventStreamWriter` to mark streams as permanently closed without deleting events
- **Change-feed subscriptions:** Cosmos DB change-feed integration for real-time event processing via `IEventProcessor`
- **Aspire integration:** Built-in support for .NET Aspire for local development and end-to-end testing
- **Testing infrastructure:** `AddFakeChronicles`, `FakeContainer`, `FakeDocumentStore`, `FakeEventStreamWriter` for fast in-memory unit testing without Cosmos DB
- **Architecture enforcement:** NetArchTest integration to prevent layer-boundary violations between Documents → EventStore → CQRS
- **Comprehensive documentation:** 9 guides covering getting started, event store patterns, CQRS handlers, projections, document store, event subscriptions, event evolution, dependency injection, and testing

### Fixed

- `StreamVersion.IsValid()` now correctly handles sentinel values (`Any`, `RequireEmpty`, `RequireNotEmpty`)
- `StreamMetadataExtensions.EnsureSuccess()` uses `IsValid()` instead of raw equality comparison to prevent false rejections
- `IEventSubscriptionExceptionHandler.HandleAsync` extended with `StreamEvent?` and `CancellationToken` for richer dead-letter diagnostics

### Changed

- **IEventSubscriptionExceptionHandler signature:** Now accepts `(Exception exception, StreamEvent? evt, CancellationToken cancellationToken)` for better event context during error handling

[1.0.0]: https://github.com/chronicles-net/chronicles/releases/tag/v1.0.0

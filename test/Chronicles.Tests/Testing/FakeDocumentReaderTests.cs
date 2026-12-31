using System.Text.Json;
using Chronicles.Documents;
using Chronicles.Testing;
using Microsoft.Azure.Cosmos.Linq;

namespace Chronicles.Tests.Testing;

public class FakeDocumentReaderTests
{
    private sealed record Session(string Id, DateTimeOffset? EndedAt, string? Note) : IDocument
    {
        public string GetDocumentId() => Id;

        public string GetPartitionKey() => "sessions";
    }

    [Fact]
    public async Task QueryAsync_Should_Filter_Null_Values_With_Cosmos_IsNull()
    {
        var store = FakeDocumentStoreProvider.FromOptions(new JsonSerializerOptions());
        var reader = new FakeDocumentReader<Session>(store);
        var active = new Session("active", null, "started");
        var ended = new Session("ended", DateTimeOffset.UnixEpoch, null);
        await store.GetStore(null)
            .GetContainer<Session>()
            .GetOrCreatePartition("sessions")
            .UpsertDocuments<Session>([active, ended]);

        var sessions = await reader.QueryAsync(
            q => q.Where(s => s.EndedAt.IsNull()),
            partitionKey: "sessions",
            cancellationToken: TestContext.Current.CancellationToken)
            .ToListAsync(TestContext.Current.CancellationToken);

        sessions.Should().Equal(active);

        var page = await reader.PagedQueryAsync(
            q => q.Where(s => s.Note.IsNull() && !s.EndedAt.IsNull()),
            partitionKey: null,
            maxItemCount: 1,
            cancellationToken: TestContext.Current.CancellationToken);

        page.Items.Should().Equal(ended);
    }
}

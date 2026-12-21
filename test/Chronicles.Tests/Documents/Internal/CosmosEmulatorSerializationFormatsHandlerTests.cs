using Chronicles.Documents;
using Chronicles.Documents.Internal;
using Microsoft.Azure.Cosmos;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Chronicles.Tests.Documents.Internal;

public class CosmosEmulatorSerializationFormatsHandlerTests
{
    private const string Header = CosmosEmulatorSerializationFormatsHandler.HeaderName;

    [Theory]
    [InlineData("JsonText,CosmosBinary+Base64Strings+NumberArrays+UInt64", "JsonText,CosmosBinary")]
    [InlineData("CosmosBinary+Base64Strings+NumberArrays+UInt64", "CosmosBinary")]
    [InlineData("JsonText, CosmosBinary+Base64Strings", "JsonText,CosmosBinary")]
    [InlineData("JsonText,CosmosBinary", "JsonText,CosmosBinary")]
    [InlineData("JsonText", "JsonText")]
    public void RemoveSerializationFeatures_Strips_Feature_Suffixes(
        string value,
        string expected)
        => CosmosEmulatorSerializationFormatsHandler
            .RemoveSerializationFeatures(value)
            .Should()
            .Be(expected);

    [Fact]
    public async Task SendAsync_Rewrites_Header_With_Serialization_Features()
    {
        var (sut, inner) = CreateHandler();
        var request = new RequestMessage(HttpMethod.Post, new Uri("dbs/db/colls/c/docs", UriKind.Relative));
        request.Headers.Set(Header, "JsonText,CosmosBinary+Base64Strings+NumberArrays+UInt64");

        await sut.SendAsync(request, CancellationToken.None);

        inner.SentHeaderValue.Should().Be("JsonText,CosmosBinary");
    }

    [Fact]
    public async Task SendAsync_Leaves_Header_Without_Serialization_Features()
    {
        var (sut, inner) = CreateHandler();
        var request = new RequestMessage(HttpMethod.Post, new Uri("dbs/db/colls/c/docs", UriKind.Relative));
        request.Headers.Set(Header, "JsonText,CosmosBinary");

        await sut.SendAsync(request, CancellationToken.None);

        inner.SentHeaderValue.Should().Be("JsonText,CosmosBinary");
    }

    [Fact]
    public async Task SendAsync_Does_Not_Add_Header_When_Missing()
    {
        var (sut, inner) = CreateHandler();
        var request = new RequestMessage(HttpMethod.Get, new Uri("dbs/db/colls/c/docs/1", UriKind.Relative));

        await sut.SendAsync(request, CancellationToken.None);

        inner.Called.Should().BeTrue();
        inner.SentHeaderValue.Should().BeNull();
    }

    [Fact]
    public void GetClient_Adds_Handler_For_Emulator()
    {
        var options = new DocumentOptions().UseCosmosEmulator();

        using var provider = new CosmosClientProvider(CreateMonitor(options));
        var client = provider.GetClient();

        client.ClientOptions.CustomHandlers
            .OfType<CosmosEmulatorSerializationFormatsHandler>()
            .Should()
            .ContainSingle();
    }

    [Fact]
    public void GetClient_Adds_Handler_For_Emulator_Connection_String()
    {
        var options = new DocumentOptions().UseConnectionString(
            $"AccountEndpoint={DocumentOptions.EmulatorEndpoint};AccountKey={DocumentOptions.EmulatorAuthKey};");

        using var provider = new CosmosClientProvider(CreateMonitor(options));
        var client = provider.GetClient();

        client.ClientOptions.CustomHandlers
            .OfType<CosmosEmulatorSerializationFormatsHandler>()
            .Should()
            .ContainSingle();
    }

    [Fact]
    public void GetClient_Adds_Handler_Once_For_Several_Stores_Sharing_Options()
    {
        var options = new DocumentOptions().UseCosmosEmulator();

        using var provider = new CosmosClientProvider(CreateMonitor(options));
        provider.GetClient("a");
        var client = provider.GetClient("b");

        client.ClientOptions.CustomHandlers
            .OfType<CosmosEmulatorSerializationFormatsHandler>()
            .Should()
            .ContainSingle();
    }

    [Fact]
    public void GetClient_Does_Not_Add_Handler_For_Other_Accounts()
    {
        var options = new DocumentOptions().UseCredentials(
            "https://account.documents.azure.com:443/",
            Convert.ToBase64String(new byte[64]));

        using var provider = new CosmosClientProvider(CreateMonitor(options));
        var client = provider.GetClient();

        client.ClientOptions.CustomHandlers
            .OfType<CosmosEmulatorSerializationFormatsHandler>()
            .Should()
            .BeEmpty();
    }

    private static (CosmosEmulatorSerializationFormatsHandler Sut, CapturingHandler Inner) CreateHandler()
    {
        var inner = new CapturingHandler();
        return (new CosmosEmulatorSerializationFormatsHandler { InnerHandler = inner }, inner);
    }

    private static IOptionsMonitor<DocumentOptions> CreateMonitor(DocumentOptions options)
    {
        var monitor = Substitute.For<IOptionsMonitor<DocumentOptions>>();
        monitor.Get(Arg.Any<string?>()).Returns(options);
        return monitor;
    }

    private sealed class CapturingHandler : RequestHandler
    {
        public bool Called { get; private set; }

        public string? SentHeaderValue { get; private set; }

        public override Task<ResponseMessage> SendAsync(
            RequestMessage request,
            CancellationToken cancellationToken)
        {
            Called = true;
            SentHeaderValue = request.Headers[Header];
            return Task.FromResult(new ResponseMessage(System.Net.HttpStatusCode.OK));
        }
    }
}

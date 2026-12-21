using Microsoft.Azure.Cosmos;

namespace Chronicles.Documents.Internal;

/// <summary>
/// WORKAROUND: Makes Microsoft.Azure.Cosmos 3.65.0 and later work with the classic
/// (2.14.x) Azure Cosmos DB emulator. Only added to clients that connect to the emulator.
/// </summary>
/// <remarks>
/// <para>
/// From 3.65.0 the SDK appends serialization features to the
/// <c>x-ms-cosmos-supported-serialization-formats</c> header it sends with every query,
/// e.g. <c>JsonText,CosmosBinary+Base64Strings+NumberArrays+UInt64</c>. Earlier versions
/// sent <c>JsonText,CosmosBinary</c>. The classic emulator cannot parse the new value and
/// rejects every query with <c>400 BadRequest</c> ("Invalid value ... passed for enum
/// SupportedSerializationFormats"), which also stops change feed processors from starting.
/// The SDK offers no public option to change the header, so this handler strips the
/// <c>+Feature</c> suffixes again, restoring the value earlier SDK versions sent.
/// The Linux-based (vNext) emulator and Azure accept the new value.
/// </para>
/// <para>
/// Safe to remove when either the classic emulator accepts the new header value, the SDK
/// lets callers opt out of sending the serialization features, or Chronicles no longer
/// supports the classic emulator. To check, remove this handler and run a query against
/// the latest classic emulator image with the SDK version Chronicles references.
/// </para>
/// </remarks>
internal sealed class CosmosEmulatorSerializationFormatsHandler : RequestHandler
{
    internal const string HeaderName = "x-ms-cosmos-supported-serialization-formats";

    public override Task<ResponseMessage> SendAsync(
        RequestMessage request,
        CancellationToken cancellationToken)
    {
        if (request.Headers[HeaderName] is { } value
            && value.Contains('+', StringComparison.Ordinal))
        {
            request.Headers.Set(HeaderName, RemoveSerializationFeatures(value));
        }

        return base.SendAsync(request, cancellationToken);
    }

    /// <summary>
    /// Removes the <c>+Feature</c> suffixes from each format in the header value,
    /// e.g. <c>JsonText,CosmosBinary+Base64Strings</c> becomes <c>JsonText,CosmosBinary</c>.
    /// </summary>
    internal static string RemoveSerializationFeatures(string value)
        => string.Join(
            ',',
            value
                .Split(',')
                .Select(format => format.Split('+')[0].Trim()));
}

using System.Data.Common;
using System.Text.Json;
using System.Text.Json.Serialization;
using Azure.Core;
using Microsoft.Azure.Cosmos;

namespace Chronicles.Documents;

/// <summary>
/// Options for configuring the connection to Cosmos.
/// </summary>
public class DocumentOptions
{
    public const string DefaultStoreName = "";
    public const string EmulatorEndpoint = "https://localhost:8081/";
    public const string EmulatorAuthKey = "C2y6yDjf5/R+ob0N8A7Cgv30VRDJIWEHLM+4QDU5DE2nQ9nDuVTqobD4b8mGGyPMbIZnqyMsEcaGQy67XIw/Jw==";
    private readonly Dictionary<Type, string> containerNames = [];

    /// <summary>
    /// Gets the Cosmos account endpoint URI.
    /// </summary>
    /// <remarks>
    /// You can get this value from the Azure portal.
    /// Navigate to your Azure Cosmos account.
    /// Open the Overview pane and copy the URI value.
    /// </remarks>
    public string? AccountEndpoint { get; private set; }

    /// <summary>
    /// Gets the Cosmos account key.
    /// </summary>
    /// <remarks>
    /// You can get this value from the Azure portal.
    /// Navigate to your Azure Cosmos account.
    /// Open the Connection Strings or Keys pane, and copy the
    /// "Password" or PRIMARY KEY value.
    /// The <see cref="AccountKey"/> is required if <see cref="Credential"/> is not specified.
    /// </remarks>
    public string? AccountKey { get; private set; }

    /// <summary>
    /// Gets the Cosmos ConnectionString
    /// </summary>
    public string? ConnectionString { get; private set; }

    /// <summary>
    /// Gets the TokenCredential to use instead of <see cref="AccountKey"/>.
    /// </summary>
    /// <remarks>
    /// When <see cref="TokenCredential"/> is provided the property <see cref="AccountKey"/> is not needed.
    /// </remarks>
    public TokenCredential? Credential { get; private set; }

    /// <summary>
    /// Gets a value indicating if any server certificate is allowed when using the CosmosEmulator.
    /// </summary>
    public bool AllowAnyServerCertificate { get; private set; }

    /// <summary>
    /// Gets or sets the options for controlling the json serializer.
    /// </summary>
    public JsonSerializerOptions SerializerOptions => CosmosClient.UseSystemTextJsonSerializerWithOptions;

    public string DatabaseName { get; set; } = "Chronicles";

    public string SubscriptionContainerName { get; set; } = "subscriptions";

    public CosmosClientOptions CosmosClient { get; } = new()
    {
        UseSystemTextJsonSerializerWithOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            Converters = { new JsonStringEnumConverter() },
        },
    };

    public InitializationOptions Initialization { get; } = new();

    public IReadOnlyDictionary<Type, string> ContainerNames => containerNames;

    /// <summary>
    /// Gets a value indicating whether the options connect to the Cosmos DB emulator,
    /// identified by the emulator's well-known account key.
    /// </summary>
    internal bool IsEmulator
        => AccountKey == EmulatorAuthKey
        || IsEmulatorConnectionString(ConnectionString);

    /// <summary>
    /// Configure event store to use <seealso cref="TokenCredential"/>.
    /// </summary>
    /// <param name="endpoint">Cosmos account endpoint.</param>
    /// <param name="credentials">Token credentials to use when connecting to cosmos.</param>
    /// <exception cref="ArgumentNullException">Throws when <paramref name="credentials"/> or <paramref name="endpoint"/> are null.</exception>
    /// <returns>The updated <see cref="DocumentOptions"/>.</returns>
    public DocumentOptions UseCredentials(
        string endpoint,
        TokenCredential credentials)
    {
        ConnectionString = null;
        Credential = credentials ?? throw new ArgumentNullException(nameof(credentials));
        AccountEndpoint = endpoint ?? throw new ArgumentNullException(nameof(endpoint));
        AccountKey = null;

        return this;
    }

    /// <summary>
    /// Configure event store to use AuthKey when connecting to cosmos db.
    /// </summary>
    /// <param name="endpoint">Cosmos account endpoint.</param>
    /// <param name="authKey">Authorization key to connect with.</param>
    /// <exception cref="ArgumentNullException">Throws when <paramref name="authKey"/> or <paramref name="endpoint"/> are null.</exception>
    /// <returns>The updated <see cref="DocumentOptions"/>.</returns>
    public DocumentOptions UseCredentials(
        string endpoint,
        string authKey)
    {
        Credential = null;
        ConnectionString = null;
        AccountEndpoint = endpoint ?? throw new ArgumentNullException(nameof(endpoint));
        AccountKey = authKey ?? throw new ArgumentNullException(nameof(authKey));

        return this;
    }

    /// <summary>
    /// Configure event store to use cosmos emulator.
    /// </summary>
    /// <param name="endpoint">Optional custom cosmos emulator endpoint.</param>
    /// <param name="allowAnyServerCertificate">Optionally configure cosmos client to accept any server certificate.</param>
    /// <returns>The updated <see cref="DocumentOptions"/>.</returns>
    public DocumentOptions UseCosmosEmulator(
        string endpoint = EmulatorEndpoint,
        bool allowAnyServerCertificate = false)
    {
        ConnectionString = null;
        Credential = null;
        AccountEndpoint = endpoint;
        AccountKey = EmulatorAuthKey;
        AllowAnyServerCertificate = allowAnyServerCertificate;
        CosmosClient.ConnectionMode = ConnectionMode.Gateway;
        CosmosClient.LimitToEndpoint = true;

        return this;
    }

    /// <summary>
    /// Configure event store to use a connections string when connecting to cosmos db.
    /// </summary>
    /// <param name="connectionString">Cosmos connection string.</param>
    /// <exception cref="ArgumentNullException">Throws when the <paramref name="connectionString"/> is null.</exception>
    /// <returns>The updated <see cref="DocumentOptions"/>.</returns>
    public DocumentOptions UseConnectionString(string connectionString)
    {
        Credential = null;
        AccountEndpoint = null;
        AccountKey = null;
        ConnectionString = connectionString ?? throw new ArgumentNullException(nameof(connectionString));
        if (IsEmulatorConnectionString(connectionString))
        {
            CosmosClient.LimitToEndpoint = true;
            CosmosClient.ConnectionMode = ConnectionMode.Gateway;
        }

        return this;
    }

    public DocumentOptions AddDocumentType<T>(string containerName)
        => AddDocumentType(typeof(T), containerName);

    public DocumentOptions AddDocumentType(Type documentType, string containerName)
    {
        containerNames[documentType] = containerName;
        return this;
    }

    public DocumentOptions AddInitialization(Action<InitializationOptions> optionsProvider)
    {
        optionsProvider(Initialization);
        return this;
    }

    public DocumentOptions UseDatabase(string databaseName)
    {
        DatabaseName = databaseName;
        return this;
    }

    public DocumentOptions UseSubscriptionContainer(string containerName)
    {
        SubscriptionContainerName = containerName;
        return this;
    }

    private static bool IsEmulatorConnectionString(string? connectionString)
    {
        if (connectionString == null)
        {
            return false;
        }

        var builder = new DbConnectionStringBuilder
        {
            ConnectionString = connectionString
        };

        if (!builder.TryGetValue("AccountKey", out var v))
        {
            return false;
        }

        var accountKeyFromConnectionString = v.ToString();
        return accountKeyFromConnectionString == EmulatorAuthKey;
    }
}

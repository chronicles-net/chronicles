using Chronicles.AppHost;

var builder = DistributedApplication.CreateBuilder(args);

var cosmos = builder
    .AddAzureCosmosDB("cosmosdb")
    //.AddCosmosDatabase("CourierDB")
    .RunAsClassicEmulator(c => c
        .WithLifetime(ContainerLifetime.Persistent)
        .WithDataVolume()
        .WithPartitionCount(5)
        .WithDefaultEndpoints());

var courier = builder
    .AddDotnetProject("courier", "../Chronicles.CourierApi/Chronicles.CourierApi.csproj")
    .WaitFor(cosmos)
    .WithReference(cosmos);

var order = builder
    .AddDotnetProject("order", "../Chronicles.OrderApi/Chronicles.OrderApi.csproj")
    .WaitFor(cosmos)
    .WithReference(cosmos);

var restaurant = builder
    .AddDotnetProject("restaurant", "../Chronicles.RestaurantApi/Chronicles.RestaurantApi.csproj")
    .WaitFor(cosmos)
    .WithReference(cosmos);

builder.Build().Run();

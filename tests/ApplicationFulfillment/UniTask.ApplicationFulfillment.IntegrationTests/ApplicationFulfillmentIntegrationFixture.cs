using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.MsSql;
using Testcontainers.Redis;
using UniTask.ApplicationFulfillment.Infrastructure;

namespace UniTask.ApplicationFulfillment.IntegrationTests;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class ApplicationFulfillmentIntegrationCollection
    : ICollectionFixture<ApplicationFulfillmentIntegrationFixture>
{
    public const string Name = "ApplicationFulfillment real infrastructure";
}

public sealed class ApplicationFulfillmentIntegrationFixture : IAsyncLifetime
{
    private readonly MsSqlContainer _sqlContainer = new MsSqlBuilder()
        .WithPassword("UniTask_Tests_!Strong123")
        .WithCleanUp(true)
        .Build();

    private readonly RedisContainer _redisContainer = new RedisBuilder()
        .WithCleanUp(true)
        .Build();

    public string RedisConnectionString { get; private set; } = string.Empty;
    public ApplicationFulfillmentApiFactory Factory { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await Task.WhenAll(
            _sqlContainer.StartAsync(),
            _redisContainer.StartAsync());

        RedisConnectionString = _redisContainer.GetConnectionString();
        Factory = new ApplicationFulfillmentApiFactory(
            _sqlContainer.GetConnectionString(),
            RedisConnectionString);

        using var client = Factory.CreateClient();
        await Factory.Services.MigrateApplicationFulfillmentDatabaseAsync();
    }

    public async Task DisposeAsync()
    {
        if (Factory is not null)
        {
            await Factory.DisposeAsync();
        }
        await Task.WhenAll(
            _sqlContainer.DisposeAsync().AsTask(),
            _redisContainer.DisposeAsync().AsTask());
    }
}

public sealed class ApplicationFulfillmentApiFactory(
    string sqlServerConnectionString,
    string redisConnectionString) : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Persistence:UseInMemoryDatabase"] = "false",
                ["ConnectionStrings:ApplicationFulfillmentDb"] = sqlServerConnectionString,
                ["ConnectionStrings:Redis"] = redisConnectionString,
                ["Jwt:Issuer"] = "https://auth.unitask.local",
                ["Jwt:Audience"] = "unitask-api",
                ["Jwt:SigningKey"] = "Integration_Test_Only_Super_Strong_256Bit_Signing_Key_2026!"
            });
        });
    }
}

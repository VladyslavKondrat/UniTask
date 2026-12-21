using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using UniTask.ApplicationFulfillment.Application.Ports;
using ApplicationAggregate = UniTask.ApplicationFulfillment.Domain.Aggregates.Application;

namespace UniTask.ApplicationFulfillment.Infrastructure.Tests;

public sealed class ApplicationsApiTests : IClassFixture<ApplicationFulfillmentApiFactory>
{
    private readonly HttpClient _client;
    private readonly ApplicationFulfillmentApiFactory _factory;

    public ApplicationsApiTests(ApplicationFulfillmentApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Check_ApplicationsApi_ReadEndpoints_ShouldReturnProjectedApplications()
    {
        var application = new ApplicationAggregate(Guid.NewGuid(), Guid.NewGuid());
        application.AddTask("Repair", "Repair a phone", 42.50m);
        application.Publish();

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var repository = scope.ServiceProvider.GetRequiredService<IApplicationRepository>();
            await repository.AddAsync(application);
            await repository.SaveChangesAsync();
        }

        var allResponse = await _client.GetAsync("/api/v1/applications");

        Assert.Equal(HttpStatusCode.OK, allResponse.StatusCode);
        using var allContent = JsonDocument.Parse(await allResponse.Content.ReadAsStringAsync());
        var listItem = Assert.Single(allContent.RootElement.EnumerateArray());
        Assert.Equal(application.Id, listItem.GetProperty("id").GetGuid());
        Assert.Equal("Open", listItem.GetProperty("status").GetString());
        Assert.Equal(42.50m, listItem.GetProperty("totalPrice").GetDecimal());
        Assert.Equal("Repair", listItem.GetProperty("tasks")[0].GetProperty("title").GetString());
        Assert.False(listItem.TryGetProperty("requesterId", out _));
        Assert.False(listItem.TryGetProperty("executorId", out _));

        var byIdResponse = await _client.GetAsync($"/api/v1/applications/{application.Id}");

        Assert.Equal(HttpStatusCode.OK, byIdResponse.StatusCode);
        using var byIdContent = JsonDocument.Parse(await byIdResponse.Content.ReadAsStringAsync());
        Assert.Equal(application.Id, byIdContent.RootElement.GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task Check_ApplicationsApi_MissingApplication_ShouldReturnProblemDetails()
    {
        var response = await _client.GetAsync($"/api/v1/applications/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var content = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(404, content.RootElement.GetProperty("status").GetInt32());
        Assert.Equal("application.not_found", content.RootElement.GetProperty("errorCode").GetString());
        Assert.True(content.RootElement.TryGetProperty("traceId", out _));
    }
}

public sealed class ApplicationFulfillmentApiFactory : WebApplicationFactory<Program>
{
    private readonly string _databaseName = Guid.NewGuid().ToString();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("Persistence:UseInMemoryDatabase", "true");
        builder.UseSetting("Persistence:InMemoryDatabaseName", _databaseName);
        builder.UseSetting("Jwt:Issuer", "https://auth.unitask.local");
        builder.UseSetting("Jwt:Audience", "unitask-api");
        builder.UseSetting("Jwt:SigningKey", "Integration_Test_Only_Super_Strong_256Bit_Signing_Key_2026!");
        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            configuration.Sources.Clear();
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Persistence:UseInMemoryDatabase"] = "true",
                ["Persistence:InMemoryDatabaseName"] = _databaseName,
                ["Jwt:Issuer"] = "https://auth.unitask.local",
                ["Jwt:Audience"] = "unitask-api",
                ["Jwt:SigningKey"] = "Integration_Test_Only_Super_Strong_256Bit_Signing_Key_2026!"
            });
        });
    }
}

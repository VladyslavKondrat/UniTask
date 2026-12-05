using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace UniTask.TaskManagement.Infrastructure.Tests;

public sealed class TaskManagementApiContractTests : IClassFixture<TaskManagementApiFactory>
{
    private readonly HttpClient _client;

    public TaskManagementApiContractTests(TaskManagementApiFactory factory)
    {
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Check_TaskManagementApi_CreatePublishAndExplore_ShouldMatchOpenApiOperations()
    {
        var createResponse = await _client.PostAsJsonAsync("/api/v1/tasks", new
        {
            title = "Contract test task",
            description = "Verify the versioned task API",
            cost = 42.50m
        });

        var createResponseBody = await createResponse.Content.ReadAsStringAsync();
        Assert.True(
            createResponse.StatusCode == HttpStatusCode.Created,
            $"Expected 201 Created, got {(int)createResponse.StatusCode}: {createResponseBody}");
        using var createdContent = JsonDocument.Parse(createResponseBody);
        var taskId = createdContent.RootElement.GetProperty("id").GetGuid();

        var publishResponse = await _client.PostAsync($"/api/v1/tasks/{taskId}/publication", content: null);
        Assert.Equal(HttpStatusCode.NoContent, publishResponse.StatusCode);

        var exploreResponse = await _client.GetAsync("/api/v1/tasks");
        Assert.Equal(HttpStatusCode.OK, exploreResponse.StatusCode);
        var tasks = await exploreResponse.Content.ReadFromJsonAsync<JsonElement[]>();
        var publishedTask = Assert.Single(tasks!, task => task.GetProperty("id").GetGuid() == taskId);
        Assert.Equal("Published", publishedTask.GetProperty("status").GetString());
    }

    [Fact]
    public async Task Check_TaskManagementApi_LegacyRoutes_ShouldRemainAvailable()
    {
        var createResponse = await _client.PostAsJsonAsync("/api/tasks", new
        {
            title = "Legacy task",
            description = "Preserve the previous route",
            cost = 15m
        });

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        using var createdContent = JsonDocument.Parse(await createResponse.Content.ReadAsStringAsync());
        var taskId = createdContent.RootElement.GetProperty("id").GetGuid();

        var publishResponse = await _client.PutAsync($"/api/tasks/{taskId}/publish", content: null);
        Assert.Equal(HttpStatusCode.OK, publishResponse.StatusCode);

        var exploreResponse = await _client.GetAsync("/api/tasks");
        Assert.Equal(HttpStatusCode.OK, exploreResponse.StatusCode);
        var tasks = await exploreResponse.Content.ReadFromJsonAsync<JsonElement[]>();
        var publishedTask = Assert.Single(tasks!, task => task.GetProperty("id").GetGuid() == taskId);
        Assert.Equal("Published", publishedTask.GetProperty("status").GetString());
    }
}

public sealed class TaskManagementApiFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        var databaseName = Guid.NewGuid().ToString();
        builder.UseEnvironment("Testing");
        builder.UseSetting("Persistence:UseInMemoryDatabase", "true");
        builder.UseSetting("Persistence:InMemoryDatabaseName", databaseName);
        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            configuration.Sources.Clear();
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Persistence:UseInMemoryDatabase"] = "true",
                ["Persistence:InMemoryDatabaseName"] = databaseName
            });
        });
    }
}

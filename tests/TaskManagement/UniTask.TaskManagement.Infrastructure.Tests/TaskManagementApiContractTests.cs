using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;

namespace UniTask.TaskManagement.Infrastructure.Tests;

public sealed class TaskManagementApiContractTests : IClassFixture<TaskManagementApiFactory>
{
    private readonly HttpClient _client;

    public TaskManagementApiContractTests(TaskManagementApiFactory factory)
    {
        _client = factory.CreateClient();
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            CreateTestJwtToken(Guid.NewGuid()));
    }

    [Fact]
    public async Task Check_TaskManagementApi_CreatePublishAndExplore_ShouldMatchOpenApiOperations()
    {
        using var createRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/tasks");
        createRequest.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        createRequest.Content = JsonContent.Create(new
        {
            title = "Contract test task",
            description = "Verify the versioned task API",
            cost = 42.50m
        });
        var createResponse = await _client.SendAsync(createRequest);

        var createResponseBody = await createResponse.Content.ReadAsStringAsync();
        Assert.True(
            createResponse.StatusCode == HttpStatusCode.Created,
            $"Expected 201 Created, got {(int)createResponse.StatusCode}: {createResponseBody}");
        using var createdContent = JsonDocument.Parse(createResponseBody);
        var taskId = createdContent.RootElement.GetProperty("id").GetGuid();

        using var publishRequest = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/tasks/{taskId}/publication");
        publishRequest.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        var publishResponse = await _client.SendAsync(publishRequest);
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
        using var createRequest = new HttpRequestMessage(HttpMethod.Post, "/api/tasks");
        createRequest.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        createRequest.Content = JsonContent.Create(new
        {
            title = "Legacy task",
            description = "Preserve the previous route",
            cost = 15m
        });
        var createResponse = await _client.SendAsync(createRequest);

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

    [Fact]
    public async Task Check_TaskManagementApi_IdenticalCreateRetry_ShouldReplayCachedResponse()
    {
        var key = Guid.NewGuid();
        using var firstRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/tasks");
        firstRequest.Headers.Add("Idempotency-Key", key.ToString());
        firstRequest.Content = JsonContent.Create(new
        {
            title = "Idempotent task",
            description = "Verify create replay",
            cost = 12.34m
        });

        var firstResponse = await _client.SendAsync(firstRequest);
        Assert.Equal(HttpStatusCode.Created, firstResponse.StatusCode);
        using var firstBody = JsonDocument.Parse(await firstResponse.Content.ReadAsStringAsync());
        var taskId = firstBody.RootElement.GetProperty("id").GetGuid();

        using var replayRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/tasks");
        replayRequest.Headers.Add("Idempotency-Key", key.ToString());
        replayRequest.Content = JsonContent.Create(new
        {
            title = "Idempotent task",
            description = "Verify create replay",
            cost = 12.34m
        });

        var replayResponse = await _client.SendAsync(replayRequest);
        Assert.Equal(HttpStatusCode.Created, replayResponse.StatusCode);
        Assert.True(replayResponse.Headers.TryGetValues("Idempotent-Replayed", out var values));
        Assert.Equal("true", Assert.Single(values));
        using var replayBody = JsonDocument.Parse(await replayResponse.Content.ReadAsStringAsync());
        Assert.Equal(taskId, replayBody.RootElement.GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task Check_TaskManagementApi_DifferentCreateRetry_ShouldReturnConflictProblem()
    {
        var key = Guid.NewGuid();
        using var firstRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/tasks");
        firstRequest.Headers.Add("Idempotency-Key", key.ToString());
        firstRequest.Content = JsonContent.Create(new
        {
            title = "Original task",
            description = "Original parameters",
            cost = 20m
        });
        Assert.Equal(HttpStatusCode.Created, (await _client.SendAsync(firstRequest)).StatusCode);

        using var conflictRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/tasks");
        conflictRequest.Headers.Add("Idempotency-Key", key.ToString());
        conflictRequest.Content = JsonContent.Create(new
        {
            title = "Changed task",
            description = "Changed parameters",
            cost = 21m
        });

        var conflictResponse = await _client.SendAsync(conflictRequest);
        Assert.Equal(HttpStatusCode.Conflict, conflictResponse.StatusCode);
        Assert.Equal("application/problem+json", conflictResponse.Content.Headers.ContentType?.MediaType);
        using var conflictBody = JsonDocument.Parse(await conflictResponse.Content.ReadAsStringAsync());
        Assert.Equal("idempotency.key_conflict", conflictBody.RootElement.GetProperty("errorCode").GetString());
    }

    [Fact]
    public async Task Check_TaskManagementApi_PublishRetry_ShouldReplayCachedResponse()
    {
        using var createRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/tasks");
        createRequest.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        createRequest.Content = JsonContent.Create(new
        {
            title = "Publish replay task",
            description = "Verify publish replay",
            cost = 33m
        });
        var createResponse = await _client.SendAsync(createRequest);
        using var createBody = JsonDocument.Parse(await createResponse.Content.ReadAsStringAsync());
        var taskId = createBody.RootElement.GetProperty("id").GetGuid();

        var key = Guid.NewGuid();
        using var firstPublish = new HttpRequestMessage(
            HttpMethod.Post,
            $"/api/v1/tasks/{taskId}/publication");
        firstPublish.Headers.Add("Idempotency-Key", key.ToString());
        Assert.Equal(HttpStatusCode.NoContent, (await _client.SendAsync(firstPublish)).StatusCode);

        using var replayPublish = new HttpRequestMessage(
            HttpMethod.Post,
            $"/api/v1/tasks/{taskId}/publication");
        replayPublish.Headers.Add("Idempotency-Key", key.ToString());
        var replayResponse = await _client.SendAsync(replayPublish);

        Assert.Equal(HttpStatusCode.NoContent, replayResponse.StatusCode);
        Assert.True(replayResponse.Headers.TryGetValues("Idempotent-Replayed", out var values));
        Assert.Equal("true", Assert.Single(values));
    }

    [Fact]
    public async Task Check_TaskManagementApi_OpenApiAndScalarUi_ShouldBeAvailable()
    {
        var openApiResponse = await _client.GetAsync("/openapi/v1.json");
        Assert.Equal(HttpStatusCode.OK, openApiResponse.StatusCode);
        Assert.Equal("application/json", openApiResponse.Content.Headers.ContentType?.MediaType);

        var scalarResponse = await _client.GetAsync("/scalar/v1");
        Assert.Equal(HttpStatusCode.OK, scalarResponse.StatusCode);
        Assert.Contains("Scalar", await scalarResponse.Content.ReadAsStringAsync());
    }

    private static string CreateTestJwtToken(Guid userId)
    {
        var now = DateTime.UtcNow;
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, userId.ToString()),
            new Claim(JwtRegisteredClaimNames.Email, "student@unitask.local"),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new Claim("role", "Student")
        };

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(TaskManagementApiFactory.JwtSigningKey));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            issuer: TaskManagementApiFactory.JwtIssuer,
            audience: TaskManagementApiFactory.JwtAudience,
            claims: claims,
            notBefore: now.AddMinutes(-1),
            expires: now.AddMinutes(15),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}

public sealed class TaskManagementApiFactory : WebApplicationFactory<Program>
{
    public const string JwtIssuer = "https://auth.unitask.local";
    public const string JwtAudience = "unitask-api";
    public const string JwtSigningKey = "Integration_Test_Only_Super_Strong_256Bit_Signing_Key_2026!";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        var databaseName = Guid.NewGuid().ToString();
        builder.UseEnvironment("Development");
        builder.UseSetting("Persistence:UseInMemoryDatabase", "true");
        builder.UseSetting("Persistence:InMemoryDatabaseName", databaseName);
        builder.UseSetting("Jwt:Issuer", JwtIssuer);
        builder.UseSetting("Jwt:Audience", JwtAudience);
        builder.UseSetting("Jwt:SigningKey", JwtSigningKey);
        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            configuration.Sources.Clear();
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Persistence:UseInMemoryDatabase"] = "true",
                ["Persistence:InMemoryDatabaseName"] = databaseName,
                ["Jwt:Issuer"] = JwtIssuer,
                ["Jwt:Audience"] = JwtAudience,
                ["Jwt:SigningKey"] = JwtSigningKey
            });
        });
    }
}

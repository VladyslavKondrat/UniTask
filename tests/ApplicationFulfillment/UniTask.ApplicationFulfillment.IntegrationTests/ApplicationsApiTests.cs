using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;
using UniTask.ApplicationFulfillment.Application.Ports;
using UniTask.ApplicationFulfillment.IntegrationTests.Security;
using ApplicationAggregate = UniTask.ApplicationFulfillment.Domain.Aggregates.Application;

namespace UniTask.ApplicationFulfillment.IntegrationTests;

[Collection(ApplicationFulfillmentIntegrationCollection.Name)]
public sealed class ApplicationsApiTests
{
    private readonly HttpClient _client;
    private readonly ApplicationFulfillmentApiFactory _factory;
    private readonly string _redisConnectionString;

    public ApplicationsApiTests(ApplicationFulfillmentIntegrationFixture fixture)
    {
        _factory = fixture.Factory;
        _client = fixture.Factory.CreateClient();
        _redisConnectionString = fixture.RedisConnectionString;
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

    [Fact]
    public async Task Check_CreateApplication_WithValidJwt_ShouldReturnRawJsonAndPersistForGet()
    {
        var requesterId = Guid.NewGuid();
        var idempotencyKey = Guid.NewGuid();
        using var authenticatedClient = _factory.CreateClient();
        authenticatedClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue(
                "Bearer",
                TestJwtTokenFactory.CreateToken(
                    requesterId,
                    "requester@unitask.local",
                    roles: ["Customer"]));

        using var firstBody = new StringContent("{}", Encoding.UTF8, "application/json");
        firstBody.Headers.ContentLength = 2;
        using var firstRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/applications")
        {
            Content = firstBody
        };
        firstRequest.Headers.Add("Idempotency-Key", idempotencyKey.ToString());
        var createResponse = await authenticatedClient.SendAsync(firstRequest);

        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        Assert.Equal("application/json", createResponse.Content.Headers.ContentType?.MediaType);

        var createRawJson = await createResponse.Content.ReadAsStringAsync();
        using var createJson = JsonDocument.Parse(createRawJson);
        Assert.Equal(JsonValueKind.Object, createJson.RootElement.ValueKind);
        Assert.Single(createJson.RootElement.EnumerateObject());
        var applicationId = createJson.RootElement.GetProperty("id").GetGuid();
        Assert.NotEqual(Guid.Empty, applicationId);
        Assert.Equal(
            $"/api/v1/applications/{applicationId}",
            createResponse.Headers.Location?.OriginalString);

        var getResponse = await authenticatedClient.GetAsync(
            $"/api/v1/applications/{applicationId}");

        Assert.Equal(HttpStatusCode.OK, getResponse.StatusCode);
        Assert.Equal("application/json", getResponse.Content.Headers.ContentType?.MediaType);

        var getRawJson = await getResponse.Content.ReadAsStringAsync();
        using var getJson = JsonDocument.Parse(getRawJson);
        Assert.Equal(JsonValueKind.Object, getJson.RootElement.ValueKind);
        Assert.Equal(applicationId, getJson.RootElement.GetProperty("id").GetGuid());

        var status = getJson.RootElement.GetProperty("status");
        Assert.Equal(JsonValueKind.String, status.ValueKind);
        Assert.Equal("Draft", status.GetString());

        Assert.Equal(0m, getJson.RootElement.GetProperty("totalPrice").GetDecimal());
        Assert.Equal(
            JsonValueKind.Array,
            getJson.RootElement.GetProperty("tasks").ValueKind);
        Assert.Empty(getJson.RootElement.GetProperty("tasks").EnumerateArray());
    }

    [Fact]
    public async Task Check_CreateApplication_RepeatedKey_ShouldReplayAndDifferentBodyShouldConflict()
    {
        var requesterId = Guid.NewGuid();
        var idempotencyKey = Guid.NewGuid();
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            TestJwtTokenFactory.CreateToken(
                requesterId,
                "requester@unitask.local",
                roles: ["Customer"]));

        var firstResponse = await SendCreateAsync(client, idempotencyKey, "{}");
        Assert.Equal(HttpStatusCode.Created, firstResponse.StatusCode);
        using var firstJson = JsonDocument.Parse(await firstResponse.Content.ReadAsStringAsync());
        var applicationId = firstJson.RootElement.GetProperty("id").GetGuid();

        var replayResponse = await SendCreateAsync(client, idempotencyKey, "{}");
        Assert.Equal(HttpStatusCode.Created, replayResponse.StatusCode);
        Assert.True(replayResponse.Headers.TryGetValues("Idempotent-Replayed", out var replayValues));
        Assert.Equal("true", Assert.Single(replayValues));
        using var replayJson = JsonDocument.Parse(await replayResponse.Content.ReadAsStringAsync());
        Assert.Equal(applicationId, replayJson.RootElement.GetProperty("id").GetGuid());

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var repository = scope.ServiceProvider.GetRequiredService<IApplicationRepository>();
            Assert.NotNull(await repository.GetByIdAsync(applicationId));
        }

        var conflictResponse = await SendCreateAsync(
            client,
            idempotencyKey,
            """{"unexpected":"modified body"}""");

        Assert.True(
            conflictResponse.StatusCode is HttpStatusCode.Conflict
                or HttpStatusCode.UnprocessableEntity);
        Assert.Equal("application/problem+json", conflictResponse.Content.Headers.ContentType?.MediaType);
        using var conflictJson = JsonDocument.Parse(await conflictResponse.Content.ReadAsStringAsync());
        Assert.False(string.IsNullOrWhiteSpace(
            conflictJson.RootElement.GetProperty("errorCode").GetString()));
        Assert.Equal("idempotency.key_conflict",
            conflictJson.RootElement.GetProperty("errorCode").GetString());
    }

    [Fact]
    public async Task Check_ApplicationDistributedCache_ShouldWriteAndReadOverTcpOnRedisContainer()
    {
        var cacheKey = $"integration:distributed-cache:{Guid.NewGuid():N}";
        var cacheValue = $"redis-value-{Guid.NewGuid():N}";

        var separatorIndex = _redisConnectionString.LastIndexOf(':');
        Assert.True(separatorIndex > 0);
        var redisHost = _redisConnectionString[..separatorIndex];
        var redisPort = int.Parse(_redisConnectionString[(separatorIndex + 1)..]);

        using var tcpClient = new TcpClient();
        await tcpClient.ConnectAsync(redisHost, redisPort);
        Assert.True(tcpClient.Connected);

        await using var scope = _factory.Services.CreateAsyncScope();
        var cache = scope.ServiceProvider.GetRequiredService<IDistributedCache>();

        await cache.SetStringAsync(
            cacheKey,
            cacheValue,
            new DistributedCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5)
            });

        var cachedValue = await cache.GetStringAsync(cacheKey);

        Assert.Equal(cacheValue, cachedValue);
    }

    private async Task<HttpResponseMessage> SendCreateAsync(
        HttpClient client,
        Guid idempotencyKey,
        string body)
    {
        using var content = new StringContent(body, Encoding.UTF8, "application/json");
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/applications")
        {
            Content = content
        };
        request.Headers.Add("Idempotency-Key", idempotencyKey.ToString());
        return await client.SendAsync(request);
    }
}

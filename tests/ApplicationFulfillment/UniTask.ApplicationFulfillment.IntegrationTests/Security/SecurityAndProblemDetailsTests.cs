using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using UniTask.ApplicationFulfillment.Application.Ports;
using DomainApplication = UniTask.ApplicationFulfillment.Domain.Aggregates.Application;

namespace UniTask.ApplicationFulfillment.IntegrationTests.Security;

[Collection(ApplicationFulfillmentIntegrationCollection.Name)]
public sealed class SecurityAndProblemDetailsTests(ApplicationFulfillmentIntegrationFixture fixture)
{
    private readonly ApplicationFulfillmentApiFactory _factory = fixture.Factory;

    [Fact]
    public async Task Check_ProtectedEndpoint_WithoutToken_ShouldReturn401ProblemDetails()
    {
        using var anonymousClient = _factory.CreateClient();

        var response = await CreateApplicationAsync(anonymousClient);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(401, json.RootElement.GetProperty("status").GetInt32());
        Assert.Equal("security.unauthorized", json.RootElement.GetProperty("errorCode").GetString());
        Assert.False(string.IsNullOrWhiteSpace(json.RootElement.GetProperty("traceId").GetString()));
    }

    [Fact]
    public async Task Check_ProtectedEndpoint_WithExpiredOrForgedToken_ShouldReturn401Unauthorized()
    {
        var userId = Guid.NewGuid();
        using var expiredClient = CreateAuthenticatedClient(TestJwtTokenFactory.CreateExpiredToken(userId));
        using var forgedClient = CreateAuthenticatedClient(TestJwtTokenFactory.CreateTokenWithInvalidSignature(userId));

        var expiredResponse = await CreateApplicationAsync(expiredClient);
        var forgedResponse = await CreateApplicationAsync(forgedClient);

        Assert.Equal(HttpStatusCode.Unauthorized, expiredResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, forgedResponse.StatusCode);
    }

    [Fact]
    public async Task Check_CancelAndDeleteApplication_WhenUserAAttacksUserBApplication_ShouldReturn403AndPreserveState()
    {
        var victimUserId = Guid.NewGuid();
        var attackerUserId = Guid.NewGuid();

        using var victimClient = CreateAuthenticatedClient(
            TestJwtTokenFactory.CreateToken(victimUserId, "victim@unitask.local", roles: ["Customer"]));
        using var attackerClient = CreateAuthenticatedClient(
            TestJwtTokenFactory.CreateToken(attackerUserId, "attacker@unitask.local", roles: ["Customer"]));

        var createResponse = await CreateApplicationAsync(victimClient);
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);

        using var createdJson = JsonDocument.Parse(await createResponse.Content.ReadAsStringAsync());
        var victimApplicationId = createdJson.RootElement.GetProperty("id").GetGuid();

        var cancelResponse = await attackerClient.PostAsync(
            $"/api/v1/applications/{victimApplicationId}/cancellation",
            content: null);

        Assert.Equal(HttpStatusCode.Forbidden, cancelResponse.StatusCode);
        Assert.Equal("application/problem+json", cancelResponse.Content.Headers.ContentType?.MediaType);
        using (var problemJson = JsonDocument.Parse(await cancelResponse.Content.ReadAsStringAsync()))
        {
            Assert.Equal(403, problemJson.RootElement.GetProperty("status").GetInt32());
            Assert.Equal("security.forbidden_access", problemJson.RootElement.GetProperty("errorCode").GetString());
            Assert.Equal("https://unitask.local/errors/security.forbidden_access", problemJson.RootElement.GetProperty("type").GetString());
            Assert.False(string.IsNullOrWhiteSpace(problemJson.RootElement.GetProperty("traceId").GetString()));
        }

        var deleteResponse = await attackerClient.DeleteAsync($"/api/v1/applications/{victimApplicationId}");
        Assert.Equal(HttpStatusCode.Forbidden, deleteResponse.StatusCode);

        await using var scope = _factory.Services.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<IApplicationRepository>();
        var persisted = await repository.GetByIdAsync(victimApplicationId);
        Assert.NotNull(persisted);
        Assert.Equal(DomainApplication.ApplicationStatus.Draft, persisted.Status);
        Assert.Equal(victimUserId, persisted.RequesterId);
    }

    [Fact]
    public async Task Check_DeletePublishedApplication_ShouldReturn409Rfc9457ProblemDetails()
    {
        var ownerId = Guid.NewGuid();
        var application = new DomainApplication(Guid.NewGuid(), ownerId);
        application.AddTask("Repair", "Repair laptop", 120m);
        application.Publish();

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var repository = scope.ServiceProvider.GetRequiredService<IApplicationRepository>();
            await repository.AddAsync(application);
            await repository.SaveChangesAsync();
        }

        using var ownerClient = CreateAuthenticatedClient(
            TestJwtTokenFactory.CreateToken(ownerId, "owner@unitask.local", roles: ["Customer"]));

        var response = await ownerClient.DeleteAsync($"/api/v1/applications/{application.Id}");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        using var problemJson = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(409, problemJson.RootElement.GetProperty("status").GetInt32());
        var errorCode = problemJson.RootElement.GetProperty("errorCode").GetString();
        Assert.False(string.IsNullOrWhiteSpace(errorCode));
        Assert.Equal($"https://unitask.local/errors/{errorCode}", problemJson.RootElement.GetProperty("type").GetString());
        Assert.False(string.IsNullOrWhiteSpace(problemJson.RootElement.GetProperty("traceId").GetString()));
    }

    [Fact]
    public async Task Check_UnhandledException_ShouldReturnMasked500WithoutStackTrace()
    {
        using var failingFactory = _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IApplicationRepository>();
                services.AddScoped<IApplicationRepository, ThrowingApplicationRepository>();
            });
        });

        using var client = failingFactory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            TestJwtTokenFactory.CreateToken(Guid.NewGuid(), roles: ["Customer"]));

        var response = await CreateApplicationAsync(client);
        var rawBody = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.DoesNotContain("Server=10.0.0.5", rawBody, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("StackTrace", rawBody, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("at UniTask.", rawBody, StringComparison.Ordinal);

        using var problemJson = JsonDocument.Parse(rawBody);
        Assert.Equal(500, problemJson.RootElement.GetProperty("status").GetInt32());
        Assert.Equal("server.unexpected_error", problemJson.RootElement.GetProperty("errorCode").GetString());
        Assert.Equal("https://unitask.local/errors/server.unexpected_error", problemJson.RootElement.GetProperty("type").GetString());
        Assert.False(string.IsNullOrWhiteSpace(problemJson.RootElement.GetProperty("traceId").GetString()));
    }

    private HttpClient CreateAuthenticatedClient(string jwtToken)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", jwtToken);
        return client;
    }

    private static async Task<HttpResponseMessage> CreateApplicationAsync(HttpClient client)
    {
        using var content = new StringContent("{}", Encoding.UTF8, "application/json");
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/applications")
        {
            Content = content
        };
        request.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString());
        return await client.SendAsync(request);
    }

    private sealed class ThrowingApplicationRepository : IApplicationRepository
    {
        public Task<DomainApplication?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("SQL Server connection string failed: Server=10.0.0.5;User Id=sa");

        public Task AddAsync(DomainApplication application, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("SQL Server connection string failed: Server=10.0.0.5;User Id=sa");

        public Task DeleteAsync(DomainApplication application, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("SQL Server connection string failed: Server=10.0.0.5;User Id=sa");

        public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("SQL Server connection string failed: Server=10.0.0.5;User Id=sa");
    }
}

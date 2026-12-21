using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using UniTask.ApplicationFulfillment.Application.Ports;
using UniTask.ApplicationFulfillment.Infrastructure.Persistence;
using UniTask.ApplicationFulfillment.Infrastructure.Persistence.Repositories;

namespace UniTask.ApplicationFulfillment.Infrastructure;

public static class DependencyInjection
{
    public static async Task MigrateApplicationFulfillmentDatabaseAsync(
        this IServiceProvider services,
        CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationFulfillmentDbContext>();
        await dbContext.Database.MigrateAsync(cancellationToken);
    }

    public static IServiceCollection AddApplicationFulfillmentInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var redisConnectionString = configuration.GetConnectionString("Redis") ?? "localhost:6379";

        services.AddStackExchangeRedisCache(options =>
        {
            options.Configuration = redisConnectionString;
            options.InstanceName = "unitask:application-fulfillment:";
        });

        var useInMemory = configuration.GetValue<bool>("Persistence:UseInMemoryDatabase");

        services.AddDbContext<ApplicationFulfillmentDbContext>(options =>
        {
            if (useInMemory)
            {
                var databaseName = configuration["Persistence:InMemoryDatabaseName"]
                    ?? "UniTaskApplicationFulfillmentDb";
                options.UseInMemoryDatabase(databaseName);
            }
            else
            {
                var connectionString = configuration.GetConnectionString("ApplicationFulfillmentDb")
                    ?? throw new InvalidOperationException(
                        "Connection string 'ApplicationFulfillmentDb' not found.");

                options.UseSqlServer(connectionString, sqlOptions =>
                {
                    sqlOptions.MigrationsHistoryTable(
                        "__EFMigrationsHistory",
                        "applicationfulfillment");
                });
            }
        });

        services.AddScoped<IApplicationRepository, SqlApplicationRepository>();
        services.AddScoped<IApplicationReadRepository, SqlApplicationReadRepository>();
        services.AddScoped<IIdempotencyStore, SqlIdempotencyStore>();
        return services;
    }
}

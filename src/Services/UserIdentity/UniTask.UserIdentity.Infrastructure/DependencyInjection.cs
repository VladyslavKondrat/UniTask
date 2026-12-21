using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using UniTask.UserIdentity.Application.Ports;
using UniTask.UserIdentity.Infrastructure.Persistence;
using UniTask.UserIdentity.Infrastructure.Security;

namespace UniTask.UserIdentity.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddUserIdentityInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var redisConnectionString = configuration.GetConnectionString("Redis") ?? "localhost:6379";

        services.AddStackExchangeRedisCache(options =>
        {
            options.Configuration = redisConnectionString;
            options.InstanceName = "unitask:user-identity:";
        });

        services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();
        services.AddSingleton<IUserAccountStore, InMemoryUserAccountStore>();
        services.AddSingleton<IRefreshTokenStore, InMemoryRefreshTokenStore>();
        return services;
    }
}

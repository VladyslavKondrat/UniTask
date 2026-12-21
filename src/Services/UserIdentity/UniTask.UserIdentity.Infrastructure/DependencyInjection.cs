using Microsoft.Extensions.DependencyInjection;
using UniTask.UserIdentity.Application.Ports;
using UniTask.UserIdentity.Infrastructure.Persistence;
using UniTask.UserIdentity.Infrastructure.Security;

namespace UniTask.UserIdentity.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddUserIdentityInfrastructure(this IServiceCollection services)
    {
        services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();
        services.AddSingleton<IUserAccountStore, InMemoryUserAccountStore>();
        services.AddSingleton<IRefreshTokenStore, InMemoryRefreshTokenStore>();
        return services;
    }
}

using System.Collections.Concurrent;
using UniTask.UserIdentity.Application.Ports;
using UniTask.UserIdentity.Domain.Aggregates;

namespace UniTask.UserIdentity.Infrastructure.Persistence;

internal sealed class InMemoryUserAccountStore : IUserAccountStore
{
    private readonly ConcurrentDictionary<Guid, User> _usersById = new();
    private readonly ConcurrentDictionary<string, User> _usersByEmail = new(StringComparer.OrdinalIgnoreCase);

    public InMemoryUserAccountStore(IPasswordHasher passwordHasher)
    {
        // Demo accounts hashed at startup with salted PBKDF2-SHA256 (for local lab testing only).
        Seed(new User(
            Guid.Parse("11111111-1111-1111-1111-111111111111"),
            "student@unitask.local",
            passwordHasher.Hash("Student_Dev_Only_2026!"),
            roles: ["Customer", "Student"]));

        Seed(new User(
            Guid.Parse("22222222-2222-2222-2222-222222222222"),
            "admin@unitask.local",
            passwordHasher.Hash("Admin_Dev_Only_2026!"),
            roles: ["Admin", "Support"],
            scopes: ["applications.manage", "tasks.manage"]));
    }

    public Task<User?> FindByEmailAsync(string email, CancellationToken cancellationToken = default)
    {
        _usersByEmail.TryGetValue(email.Trim(), out var user);
        return Task.FromResult(user);
    }

    public Task<User?> FindByIdAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        _usersById.TryGetValue(userId, out var user);
        return Task.FromResult(user);
    }

    private void Seed(User user)
    {
        _usersById[user.Id] = user;
        _usersByEmail[user.Email] = user;
    }
}

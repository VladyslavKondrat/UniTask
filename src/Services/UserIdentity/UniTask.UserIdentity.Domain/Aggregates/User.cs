namespace UniTask.UserIdentity.Domain.Aggregates;

public sealed class User
{
    private readonly List<string> _roles = [];
    private readonly List<string> _scopes = [];

    public Guid Id { get; private set; }
    public string Email { get; private set; } = string.Empty;
    public string PasswordHash { get; private set; } = string.Empty;
    public IReadOnlyCollection<string> Roles => _roles.AsReadOnly();
    public IReadOnlyCollection<string> Scopes => _scopes.AsReadOnly();

    private User()
    {
    }

    public User(
        Guid id,
        string email,
        string passwordHash,
        IEnumerable<string> roles,
        IEnumerable<string>? scopes = null)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("User ID cannot be empty.", nameof(id));
        }

        if (string.IsNullOrWhiteSpace(email))
        {
            throw new ArgumentException("Email cannot be empty.", nameof(email));
        }

        if (string.IsNullOrWhiteSpace(passwordHash))
        {
            throw new ArgumentException("Password hash cannot be empty.", nameof(passwordHash));
        }

        Id = id;
        Email = email.Trim().ToLowerInvariant();
        PasswordHash = passwordHash;
        _roles.AddRange(roles);

        if (scopes is not null)
        {
            _scopes.AddRange(scopes);
        }
    }
}

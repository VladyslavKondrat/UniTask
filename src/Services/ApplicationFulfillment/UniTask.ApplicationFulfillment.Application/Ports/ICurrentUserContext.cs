namespace UniTask.ApplicationFulfillment.Application.Ports;

public interface ICurrentUserContext
{
    bool IsAuthenticated { get; }
    Guid? UserId { get; }
    string? Email { get; }

    Guid GetRequiredUserId();
    bool IsInRole(string role);
    bool HasScope(string scope);
}

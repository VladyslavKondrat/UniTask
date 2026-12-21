namespace UniTask.ApplicationFulfillment.Application.Ports;

public sealed record IdempotencyResult(
    string RequestHash,
    int StatusCode,
    string? ResponseBody);

public interface IIdempotencyStore
{
    Task<IdempotencyResult?> GetAsync(
        string key,
        CancellationToken cancellationToken = default);

    Task SaveAsync(
        string key,
        string requestHash,
        int statusCode,
        string? responseBody,
        CancellationToken cancellationToken = default);
}

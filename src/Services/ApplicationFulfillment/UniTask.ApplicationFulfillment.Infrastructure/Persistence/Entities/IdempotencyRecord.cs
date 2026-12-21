namespace UniTask.ApplicationFulfillment.Infrastructure.Persistence.Entities;

internal sealed class IdempotencyRecord
{
    private IdempotencyRecord()
    {
    }

    public IdempotencyRecord(string key, string requestHash, int statusCode, string? responseBody)
    {
        Key = key;
        RequestHash = requestHash;
        StatusCode = statusCode;
        ResponseBody = responseBody;
    }

    public string Key { get; private set; } = string.Empty;
    public string RequestHash { get; private set; } = string.Empty;
    public int StatusCode { get; private set; }
    public string? ResponseBody { get; private set; }
}

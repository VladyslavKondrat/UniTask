using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace UniTask.ApplicationFulfillment.Presentation.Controllers;

internal static class IdempotencyHelper
{
    public static string Hash(JsonElement value)
    {
        var json = JsonSerializer.Serialize(
            value,
            new JsonSerializerOptions(JsonSerializerDefaults.Web));
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(json));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    public static bool TryGetKey(
        IHeaderDictionary headers,
        out Guid key,
        out string? error)
    {
        if (!headers.TryGetValue("Idempotency-Key", out var values) ||
            values.Count != 1 ||
            !Guid.TryParse(values[0], out key))
        {
            key = Guid.Empty;
            error = "The Idempotency-Key header is mandatory and must be a UUID.";
            return false;
        }

        error = null;
        return true;
    }
}

using Microsoft.EntityFrameworkCore;
using UniTask.ApplicationFulfillment.Application.Ports;
using UniTask.ApplicationFulfillment.Infrastructure.Persistence.Entities;

namespace UniTask.ApplicationFulfillment.Infrastructure.Persistence.Repositories;

internal sealed class SqlIdempotencyStore(ApplicationFulfillmentDbContext dbContext)
    : IIdempotencyStore
{
    public async Task<IdempotencyResult?> GetAsync(
        string key,
        CancellationToken cancellationToken = default)
    {
        var record = await dbContext.IdempotencyRecords
            .AsNoTracking()
            .FirstOrDefaultAsync(item => item.Key == key, cancellationToken);

        return record is null
            ? null
            : new IdempotencyResult(record.RequestHash, record.StatusCode, record.ResponseBody);
    }

    public async Task SaveAsync(
        string key,
        string requestHash,
        int statusCode,
        string? responseBody,
        CancellationToken cancellationToken = default)
    {
        dbContext.IdempotencyRecords.Add(
            new IdempotencyRecord(key, requestHash, statusCode, responseBody));
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

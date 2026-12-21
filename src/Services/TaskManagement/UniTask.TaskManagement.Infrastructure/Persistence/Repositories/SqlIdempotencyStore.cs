using Microsoft.EntityFrameworkCore;
using UniTask.TaskManagement.Application.Ports;
using UniTask.TaskManagement.Infrastructure.Persistence.Entities;

namespace UniTask.TaskManagement.Infrastructure.Persistence.Repositories;

internal sealed class SqlIdempotencyStore(TaskManagementDbContext dbContext) : IIdempotencyStore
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

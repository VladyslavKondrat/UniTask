using Microsoft.EntityFrameworkCore;
using UniTask.ApplicationFulfillment.Infrastructure.Persistence.Entities;
using ApplicationAggregate = UniTask.ApplicationFulfillment.Domain.Aggregates.Application;

namespace UniTask.ApplicationFulfillment.Infrastructure.Persistence;

internal sealed class ApplicationFulfillmentDbContext(
    DbContextOptions<ApplicationFulfillmentDbContext> options) : DbContext(options)
{
    public DbSet<ApplicationAggregate> Applications => Set<ApplicationAggregate>();
    public DbSet<IdempotencyRecord> IdempotencyRecords => Set<IdempotencyRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ApplicationFulfillmentDbContext).Assembly);
    }
}

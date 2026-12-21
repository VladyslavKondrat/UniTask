using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using UniTask.TaskManagement.Infrastructure.Persistence.Entities;

namespace UniTask.TaskManagement.Infrastructure.Persistence.Configurations;

internal sealed class IdempotencyRecordConfiguration : IEntityTypeConfiguration<IdempotencyRecord>
{
    public void Configure(EntityTypeBuilder<IdempotencyRecord> builder)
    {
        builder.ToTable("IdempotencyRecords", "taskmanagement");
        builder.HasKey(record => record.Key);
        builder.Property(record => record.Key).HasMaxLength(36).IsRequired();
        builder.Property(record => record.RequestHash).HasMaxLength(64).IsRequired();
        builder.Property(record => record.StatusCode).IsRequired();
        builder.Property(record => record.ResponseBody);
    }
}

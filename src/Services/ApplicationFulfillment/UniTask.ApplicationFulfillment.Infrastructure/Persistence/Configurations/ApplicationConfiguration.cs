using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ApplicationAggregate = UniTask.ApplicationFulfillment.Domain.Aggregates.Application;
using ApplicationTask = UniTask.ApplicationFulfillment.Domain.Entities.Task;
using ApplicationPayment = UniTask.ApplicationFulfillment.Domain.Entities.Payment;

namespace UniTask.ApplicationFulfillment.Infrastructure.Persistence.Configurations;

internal sealed class ApplicationConfiguration : IEntityTypeConfiguration<ApplicationAggregate>
{
    public void Configure(EntityTypeBuilder<ApplicationAggregate> builder)
    {
        builder.ToTable("Applications", "applicationfulfillment");
        builder.HasKey(application => application.Id);

        builder.Property(application => application.Id)
            .ValueGeneratedNever();
        builder.Property(application => application.RequesterId)
            .IsRequired();
        builder.Property(application => application.ExecutorId);
        builder.Property(application => application.Status)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();
        builder.Ignore(application => application.TotalPrice);

        builder.OwnsMany(application => application.Tasks, taskBuilder =>
        {
            taskBuilder.ToTable("ApplicationTasks", "applicationfulfillment");
            taskBuilder.WithOwner().HasForeignKey("ApplicationId");
            taskBuilder.HasKey("ApplicationId", nameof(ApplicationTask.Id));
            taskBuilder.Property(task => task.Id)
                .ValueGeneratedNever();
            taskBuilder.Property(task => task.Title)
                .HasMaxLength(200)
                .IsRequired();
            taskBuilder.Property(task => task.Description)
                .HasMaxLength(2000)
                .IsRequired();
            taskBuilder.Property(task => task.Price)
                .HasPrecision(18, 2)
                .IsRequired();
            taskBuilder.Property(task => task.Status)
                .HasConversion<string>()
                .HasMaxLength(32)
                .IsRequired();
        });
        builder.Navigation(application => application.Tasks)
            .HasField("_tasks")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.OwnsMany(application => application.Payments, paymentBuilder =>
        {
            paymentBuilder.ToTable("ApplicationPayments", "applicationfulfillment");
            paymentBuilder.WithOwner().HasForeignKey("ApplicationId");
            paymentBuilder.HasKey("ApplicationId", nameof(ApplicationPayment.Id));
            paymentBuilder.Property(payment => payment.Id)
                .ValueGeneratedNever();
            paymentBuilder.Property(payment => payment.PayerId)
                .IsRequired();
            paymentBuilder.Property(payment => payment.Amount)
                .HasPrecision(18, 2)
                .IsRequired();
            paymentBuilder.Property(payment => payment.CardType)
                .HasMaxLength(32)
                .IsRequired();
            paymentBuilder.Property(payment => payment.RecordedAt)
                .IsRequired();
            paymentBuilder.Property(payment => payment.IsProcessed)
                .IsRequired();
        });
        builder.Navigation(application => application.Payments)
            .HasField("_payments")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.OwnsOne(application => application.ServiceFeeAmount, feeBuilder =>
        {
            feeBuilder.Property(fee => fee.Amount)
                .HasColumnName("ServiceFeeAmount")
                .HasPrecision(18, 2);
            feeBuilder.Property(fee => fee.Currency)
                .HasConversion(currency => currency.Code, code => new UniTask.SharedKernel.Currency(code))
                .HasColumnName("ServiceFeeCurrency")
                .HasMaxLength(3)
                .IsRequired();
        });
    }
}

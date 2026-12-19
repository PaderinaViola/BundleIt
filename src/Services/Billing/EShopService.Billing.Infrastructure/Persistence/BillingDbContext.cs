using Microsoft.EntityFrameworkCore;
using EShopService.Billing.Infrastructure.Persistence.Entities;

namespace EShopService.Billing.Infrastructure.Persistence;

internal sealed class BillingDbContext : DbContext
{
    public DbSet<IdempotentRequest> IdempotentRequests => Set<IdempotentRequest>();
    public DbSet<IdempotentRequestRecord> IdempotentRequestRecords => Set<IdempotentRequestRecord>();
    public DbSet<PaymentRecordEntity> Payments => Set<PaymentRecordEntity>();
    public DbSet<RefundRecordEntity> Refunds => Set<RefundRecordEntity>();
    public DbSet<PayoutRecordEntity> Payouts => Set<PayoutRecordEntity>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    public BillingDbContext(DbContextOptions<BillingDbContext> options) : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.HasDefaultSchema("billing");

        modelBuilder.Entity<IdempotentRequest>(entity =>
        {
            entity.ToTable("IdempotentRequests", "billing");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.IdempotencyKey).IsRequired();
            entity.Property(e => e.Endpoint).IsRequired().HasMaxLength(256);
            entity.Property(e => e.PayloadHash).IsRequired().HasMaxLength(64);
            entity.Property(e => e.ResponseStatusCode).IsRequired();
            entity.Property(e => e.ResponseBodyJson).IsRequired();
            entity.Property(e => e.CreatedAtUtc).IsRequired();
            entity.HasIndex(e => new { e.IdempotencyKey, e.Endpoint }).IsUnique();
        });

        modelBuilder.Entity<IdempotentRequestRecord>(entity =>
        {
            entity.ToTable("IdempotentRequestRecords", "billing");
            entity.HasKey(record => new { record.IdempotencyKey, record.RequestPath });
            entity.Property(record => record.RequestPath).HasMaxLength(256).IsRequired();
            entity.Property(record => record.RequestPayloadHash).HasColumnType("char(64)").IsRequired();
            entity.Property(record => record.ResponseStatusCode).HasColumnType("int").IsRequired();
            entity.Property(record => record.ResponseBodyJson).IsRequired();
            entity.Property(record => record.CreatedAtUtc).IsRequired();
            entity.Property(record => record.ExpiresAtUtc).IsRequired();
        });

        modelBuilder.Entity<PaymentRecordEntity>(entity =>
        {
            entity.ToTable("Payments", "billing");
            entity.HasKey(payment => payment.PaymentId);
            entity.HasIndex(payment => payment.PurchaseId);
            entity.Property(payment => payment.Amount).HasPrecision(18, 2).IsRequired();
            entity.Property(payment => payment.Currency).HasMaxLength(3).IsRequired();
            entity.Property(payment => payment.Status).HasMaxLength(32).IsRequired();
            entity.Property(payment => payment.ProviderReference).HasMaxLength(256);
            entity.Property(payment => payment.FailureReasonCode).HasMaxLength(128);
            entity.Property(payment => payment.CreatedAtUtc).IsRequired();
        });

        modelBuilder.Entity<RefundRecordEntity>(entity =>
        {
            entity.ToTable("Refunds", "billing");
            entity.HasKey(refund => refund.RefundId);
            entity.Property(refund => refund.Amount).HasPrecision(18, 2).IsRequired();
            entity.Property(refund => refund.Currency).HasMaxLength(3).IsRequired();
            entity.Property(refund => refund.Status).HasMaxLength(32).IsRequired();
            entity.Property(refund => refund.RefundedAtUtc).IsRequired();
            entity.HasIndex(refund => refund.PaymentId);
        });

        modelBuilder.Entity<PayoutRecordEntity>(entity =>
        {
            entity.ToTable("Payouts", "billing");
            entity.HasKey(payout => payout.PayoutId);
            entity.Property(payout => payout.Amount).HasPrecision(18, 2).IsRequired();
            entity.Property(payout => payout.Currency).HasMaxLength(3).IsRequired();
            entity.Property(payout => payout.Status).HasMaxLength(32).IsRequired();
            entity.Property(payout => payout.RequestedAtUtc).IsRequired();
        });

        modelBuilder.Entity<OutboxMessage>(entity =>
        {
            entity.ToTable("OutboxMessages", "billing");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.EventType).IsRequired().HasMaxLength(256);
            entity.Property(e => e.PayloadJson).IsRequired();
            entity.Property(e => e.CreatedAtUtc).IsRequired();
            entity.Property(e => e.PublishedAtUtc);
            entity.HasIndex(e => e.PublishedAtUtc);
        });
    }
}

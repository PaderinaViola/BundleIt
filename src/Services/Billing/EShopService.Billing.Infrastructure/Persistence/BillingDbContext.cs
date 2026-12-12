using Microsoft.EntityFrameworkCore;
using EShopService.Billing.Infrastructure.Persistence.Entities;

namespace EShopService.Billing.Infrastructure.Persistence;

internal sealed class BillingDbContext : DbContext
{
    public DbSet<IdempotentRequest> IdempotentRequests => Set<IdempotentRequest>();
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

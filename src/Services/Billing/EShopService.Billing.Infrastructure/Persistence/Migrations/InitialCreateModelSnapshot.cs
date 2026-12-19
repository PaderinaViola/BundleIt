using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

#nullable disable

namespace EShopService.Billing.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreateModelSnapshot : ModelSnapshot
    {
        protected override void BuildModel(ModelBuilder modelBuilder)
        {
#pragma warning disable 612, 618
            modelBuilder
                .HasDefaultSchema("billing")
                .HasAnnotation("ProductVersion", "10.0.0")
                .HasAnnotation("Relational:MaxIdentifierLength", 128);

            SqlServerModelBuilderExtensions.UseIdentityColumns(modelBuilder);

            modelBuilder.Entity("EShopService.Billing.Infrastructure.Persistence.Entities.IdempotentRequest", b =>
            {
                b.Property<Guid>("Id")
                    .ValueGeneratedOnAdd()
                    .HasColumnType("uniqueidentifier");

                b.Property<DateTimeOffset>("CreatedAtUtc")
                    .HasColumnType("datetimeoffset");

                b.Property<Guid>("IdempotencyKey")
                    .HasColumnType("uniqueidentifier");

                b.Property<string>("Endpoint")
                    .IsRequired()
                    .HasMaxLength(256)
                    .HasColumnType("nvarchar(256)");

                b.Property<string>("PayloadHash")
                    .IsRequired()
                    .HasMaxLength(64)
                    .HasColumnType("nvarchar(64)");

                b.Property<int>("ResponseStatusCode")
                    .HasColumnType("int");

                b.Property<string>("ResponseBodyJson")
                    .IsRequired()
                    .HasColumnType("nvarchar(max)");

                b.HasKey("Id");

                b.HasIndex(new[] { "IdempotencyKey", "Endpoint" })
                    .IsUnique()
                    .HasDatabaseName("IX_IdempotentRequests_IdempotencyKey_Endpoint");

                b.ToTable("IdempotentRequests", "billing");
            });

            modelBuilder.Entity("EShopService.Billing.Infrastructure.Persistence.Entities.IdempotentRequestRecord", b =>
            {
                b.Property<Guid>("IdempotencyKey")
                    .HasColumnType("uniqueidentifier");

                b.Property<string>("RequestPath")
                    .IsRequired()
                    .HasMaxLength(256)
                    .HasColumnType("nvarchar(256)");

                b.Property<string>("RequestPayloadHash")
                    .IsRequired()
                    .HasColumnType("char(64)");

                b.Property<int>("ResponseStatusCode")
                    .HasColumnType("int");

                b.Property<string>("ResponseBodyJson")
                    .IsRequired()
                    .HasColumnType("nvarchar(max)");

                b.Property<DateTimeOffset>("CreatedAtUtc")
                    .HasColumnType("datetimeoffset");

                b.Property<DateTimeOffset>("ExpiresAtUtc")
                    .HasColumnType("datetimeoffset");

                b.HasKey("IdempotencyKey", "RequestPath");
                b.ToTable("IdempotentRequestRecords", "billing");
            });

            modelBuilder.Entity("EShopService.Billing.Infrastructure.Persistence.Entities.PaymentRecordEntity", b =>
            {
                b.Property<Guid>("PaymentId").HasColumnType("uniqueidentifier");
                b.Property<Guid>("BuyerId").HasColumnType("uniqueidentifier");
                b.Property<Guid>("PurchaseId").HasColumnType("uniqueidentifier");
                b.Property<decimal>("Amount").HasPrecision(18, 2).HasColumnType("decimal(18,2)");
                b.Property<string>("Currency").IsRequired().HasMaxLength(3).HasColumnType("nvarchar(3)");
                b.Property<string>("Status").IsRequired().HasMaxLength(32).HasColumnType("nvarchar(32)");
                b.Property<Guid?>("InvoiceId").HasColumnType("uniqueidentifier");
                b.Property<DateTimeOffset>("CreatedAtUtc").HasColumnType("datetimeoffset");
                b.Property<string>("ProviderReference").HasMaxLength(256).HasColumnType("nvarchar(256)");
                b.Property<string>("FailureReasonCode").HasMaxLength(128).HasColumnType("nvarchar(128)");
                b.HasKey("PaymentId");
                b.HasIndex("PurchaseId");
                b.ToTable("Payments", "billing");
            });

            modelBuilder.Entity("EShopService.Billing.Infrastructure.Persistence.Entities.RefundRecordEntity", b =>
            {
                b.Property<Guid>("RefundId").HasColumnType("uniqueidentifier");
                b.Property<Guid>("PaymentId").HasColumnType("uniqueidentifier");
                b.Property<Guid>("PurchaseId").HasColumnType("uniqueidentifier");
                b.Property<decimal>("Amount").HasPrecision(18, 2).HasColumnType("decimal(18,2)");
                b.Property<string>("Currency").IsRequired().HasMaxLength(3).HasColumnType("nvarchar(3)");
                b.Property<string>("Status").IsRequired().HasMaxLength(32).HasColumnType("nvarchar(32)");
                b.Property<DateTimeOffset>("RefundedAtUtc").HasColumnType("datetimeoffset");
                b.HasKey("RefundId");
                b.HasIndex("PaymentId");
                b.ToTable("Refunds", "billing");
            });

            modelBuilder.Entity("EShopService.Billing.Infrastructure.Persistence.Entities.PayoutRecordEntity", b =>
            {
                b.Property<Guid>("PayoutId").HasColumnType("uniqueidentifier");
                b.Property<Guid>("ArtistId").HasColumnType("uniqueidentifier");
                b.Property<decimal>("Amount").HasPrecision(18, 2).HasColumnType("decimal(18,2)");
                b.Property<string>("Currency").IsRequired().HasMaxLength(3).HasColumnType("nvarchar(3)");
                b.Property<string>("Status").IsRequired().HasMaxLength(32).HasColumnType("nvarchar(32)");
                b.Property<DateTimeOffset>("RequestedAtUtc").HasColumnType("datetimeoffset");
                b.HasKey("PayoutId");
                b.ToTable("Payouts", "billing");
            });

            modelBuilder.Entity("EShopService.Billing.Infrastructure.Persistence.Entities.OutboxMessage", b =>
            {
                b.Property<Guid>("Id")
                    .ValueGeneratedOnAdd()
                    .HasColumnType("uniqueidentifier");

                b.Property<DateTimeOffset>("CreatedAtUtc")
                    .HasColumnType("datetimeoffset");

                b.Property<string>("EventType")
                    .IsRequired()
                    .HasMaxLength(256)
                    .HasColumnType("nvarchar(256)");

                b.Property<string>("PayloadJson")
                    .IsRequired()
                    .HasColumnType("nvarchar(max)");

                b.Property<DateTimeOffset?>("PublishedAtUtc")
                    .HasColumnType("datetimeoffset");

                b.HasKey("Id");

                b.HasIndex(new[] { "PublishedAtUtc" })
                    .HasDatabaseName("IX_OutboxMessages_PublishedAtUtc");

                b.ToTable("OutboxMessages", "billing");
            });
#pragma warning restore 612, 618
        }
    }
}

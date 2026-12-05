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

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

namespace Ags.Finance.Modules.Notifications.Infrastructure.Migrations;

[DbContext(typeof(NotificationsDbContext))]
internal sealed class NotificationsDbContextModelSnapshot : ModelSnapshot
{
    protected override void BuildModel(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("notifications");
        modelBuilder.HasAnnotation("ProductVersion", "10.0.14");
        modelBuilder.HasAnnotation("Relational:MaxIdentifierLength", 63);
        NpgsqlModelBuilderExtensions.UseIdentityByDefaultColumns(modelBuilder);
        modelBuilder.Entity("Ags.Finance.Modules.Notifications.Domain.Notification", b =>
        {
            b.Property<long>("Id").ValueGeneratedOnAdd().HasColumnType("bigint").HasAnnotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn);
            b.Property<Guid>("ExternalId").HasColumnType("uuid");
            b.Property<DateTimeOffset>("CreatedAt").HasColumnType("timestamp with time zone");
            b.Property<DateTimeOffset>("UpdatedAt").HasColumnType("timestamp with time zone");
            b.Property<string>("Kind").IsRequired().HasMaxLength(40).HasColumnType("character varying(40)");
            b.Property<string>("Severity").IsRequired().HasMaxLength(20).HasColumnType("character varying(20)");
            b.Property<DateOnly>("ReferenceDate").HasColumnType("date");
            b.Property<string>("Title").IsRequired().HasMaxLength(200).HasColumnType("character varying(200)");
            b.Property<string>("Content").IsRequired().HasColumnType("jsonb");
            b.Property<DateTimeOffset?>("ReadAt").HasColumnType("timestamp with time zone");
            b.HasKey("Id");
            b.HasIndex("ExternalId").IsUnique();
            b.HasIndex("ReferenceDate");
            b.HasIndex("Kind", "ReferenceDate").IsUnique();
            b.ToTable("notifications", "notifications");
        });
    }
}

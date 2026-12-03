using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

namespace Ags.Finance.Modules.Notifications.Infrastructure.Migrations;

[DbContext(typeof(NotificationsDbContext))]
[Migration("20261203030000_Initial")]
internal sealed class Initial : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(name: "notifications");
        migrationBuilder.CreateTable(name: "notifications", schema: "notifications", columns: table => new
        {
            Id = table.Column<long>(type: "bigint", nullable: false).Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
            ExternalId = table.Column<Guid>(type: "uuid", nullable: false),
            CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
            UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
            Kind = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
            Severity = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
            ReferenceDate = table.Column<DateOnly>(type: "date", nullable: false),
            Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
            Content = table.Column<string>(type: "jsonb", nullable: false),
            ReadAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
        }, constraints: table => table.PrimaryKey("PK_notifications", x => x.Id));
        migrationBuilder.CreateIndex("IX_notifications_ExternalId", "notifications", "ExternalId", "notifications", unique: true);
        migrationBuilder.CreateIndex("IX_notifications_Kind_ReferenceDate", "notifications", ["Kind", "ReferenceDate"], "notifications", unique: true);
        migrationBuilder.CreateIndex("IX_notifications_ReferenceDate", "notifications", "ReferenceDate", "notifications");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable("notifications", "notifications");
    }
}

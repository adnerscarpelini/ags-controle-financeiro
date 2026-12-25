using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

namespace Ags.Finance.Modules.Identity.Infrastructure.Migrations;

/// <summary>Cria as tabelas de configuração global e autorizações individuais de conexões MCP.</summary>
[DbContext(typeof(IdentityDbContext))]
[Migration("20261225120000_McpConnections")]
internal sealed class McpConnections : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "mcp_settings",
            schema: "identity",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false).Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                IsEnabled = table.Column<bool>(type: "boolean", nullable: false),
                InstallationGeneration = table.Column<Guid>(type: "uuid", nullable: false),
                ExternalId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
            },
            constraints: table => table.PrimaryKey("PK_mcp_settings", x => x.Id));
        migrationBuilder.CreateIndex(name: "IX_mcp_settings_ExternalId", schema: "identity", table: "mcp_settings", column: "ExternalId", unique: true);

        migrationBuilder.CreateTable(
            name: "mcp_connections",
            schema: "identity",
            columns: table => new
            {
                Id = table.Column<long>(type: "bigint", nullable: false).Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                TokenPrefix = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                SecretHash = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                RevokedAt = table.Column<DateTimeOffset?>(type: "timestamp with time zone", nullable: true),
                LastUsedAt = table.Column<DateTimeOffset?>(type: "timestamp with time zone", nullable: true),
                Version = table.Column<int>(type: "integer", nullable: false),
                UserSecurityStamp = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                InstallationGeneration = table.Column<Guid>(type: "uuid", nullable: false),
                PermissionsSerialized = table.Column<string>(type: "text", nullable: false),
                ExternalId = table.Column<Guid>(type: "uuid", nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
            },
            constraints: table => table.PrimaryKey("PK_mcp_connections", x => x.Id));
        migrationBuilder.CreateIndex(name: "IX_mcp_connections_ExternalId", schema: "identity", table: "mcp_connections", column: "ExternalId", unique: true);
        migrationBuilder.CreateIndex(name: "IX_mcp_connections_TokenPrefix", schema: "identity", table: "mcp_connections", column: "TokenPrefix", unique: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "mcp_connections", schema: "identity");
        migrationBuilder.DropTable(name: "mcp_settings", schema: "identity");
    }
}

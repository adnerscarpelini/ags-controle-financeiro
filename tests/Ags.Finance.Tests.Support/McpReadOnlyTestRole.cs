using Npgsql;

namespace Ags.Finance.Tests.Support;

/// <summary>Provisiona um papel PostgreSQL real somente leitura num banco de teste isolado para validar o MCP (#185).</summary>
public sealed class McpReadOnlyTestRole : IAsyncDisposable
{
    private static readonly string[] s_financialSchemas =
    [
        "accounts",
        "transactions",
        "invoices",
        "reimbursements",
        "preferences",
    ];

    private static readonly string[] s_blockedSchemas =
    [
        "identity",
        "diagnostics",
        "attachments",
        "notifications",
    ];

    private readonly string _adminConnectionString;
    private readonly string _roleName;

    private McpReadOnlyTestRole(string adminConnectionString, string roleName, string connectionString)
    {
        _adminConnectionString = adminConnectionString;
        _roleName = roleName;
        ConnectionString = connectionString;
    }

    public string ConnectionString { get; }

    public static async Task<McpReadOnlyTestRole> CreateAsync(string databaseAdminConnectionString)
    {
        var roleName = "ags_mcp_ro_" + Guid.NewGuid().ToString("N")[..12];
        var password = "ro_" + Guid.NewGuid().ToString("N");
        var builder = new NpgsqlConnectionStringBuilder(databaseAdminConnectionString);

        await using (var connection = new NpgsqlConnection(databaseAdminConnectionString))
        {
            await connection.OpenAsync();
            await ExecuteAsync(connection, $"CREATE ROLE \"{roleName}\" LOGIN PASSWORD '{password}' NOSUPERUSER NOCREATEDB NOCREATEROLE NOINHERIT");
            await ExecuteAsync(connection, $"ALTER ROLE \"{roleName}\" SET default_transaction_read_only = on");
            await ExecuteAsync(connection, $"GRANT CONNECT ON DATABASE \"{builder.Database}\" TO \"{roleName}\"");

            foreach (var schema in s_financialSchemas)
            {
                await ExecuteAsync(connection, $"""
                    DO $$
                    BEGIN
                        IF EXISTS (SELECT 1 FROM information_schema.schemata WHERE schema_name = '{schema}') THEN
                            EXECUTE 'GRANT USAGE ON SCHEMA "{schema}" TO "{roleName}"';
                            EXECUTE 'GRANT SELECT ON ALL TABLES IN SCHEMA "{schema}" TO "{roleName}"';
                        END IF;
                    END
                    $$;
                    """);
            }

            foreach (var schema in s_blockedSchemas)
            {
                await ExecuteAsync(connection, $"""
                    DO $$
                    BEGIN
                        IF EXISTS (SELECT 1 FROM information_schema.schemata WHERE schema_name = '{schema}') THEN
                            EXECUTE 'REVOKE ALL ON SCHEMA "{schema}" FROM "{roleName}"';
                            EXECUTE 'REVOKE ALL ON ALL TABLES IN SCHEMA "{schema}" FROM "{roleName}"';
                        END IF;
                    END
                    $$;
                    """);
            }
        }

        var readOnlyBuilder = new NpgsqlConnectionStringBuilder(databaseAdminConnectionString)
        {
            Username = roleName,
            Password = password,
        };

        return new McpReadOnlyTestRole(databaseAdminConnectionString, roleName, readOnlyBuilder.ToString());
    }

    public async ValueTask DisposeAsync()
    {
        NpgsqlConnection.ClearAllPools();
        try
        {
            await using var connection = new NpgsqlConnection(_adminConnectionString);
            await connection.OpenAsync();
            await ExecuteAsync(connection, $"DROP OWNED BY \"{_roleName}\"");
            await ExecuteAsync(connection, $"DROP ROLE IF EXISTS \"{_roleName}\"");
        }
        catch (PostgresException)
        {
            // Banco já foi removido no teardown do teste.
        }
    }

    private static async Task ExecuteAsync(NpgsqlConnection connection, string sql)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync();
    }
}

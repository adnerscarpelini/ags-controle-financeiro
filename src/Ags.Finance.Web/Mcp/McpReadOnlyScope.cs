using Ags.Finance.Modules.Accounts;
using Ags.Finance.Modules.Invoices;
using Ags.Finance.Modules.Preferences;
using Ags.Finance.Modules.Reimbursements;
using Ags.Finance.Modules.Reports;
using Ags.Finance.Modules.Transactions;
using Npgsql;

namespace Ags.Finance.Web.Mcp;

internal sealed class McpReadOnlyUnavailableException(string message) : InvalidOperationException(message);

/// <summary>Cria escopos isolados de leitura financeira usando exclusivamente a conexão PostgreSQL somente leitura.</summary>
internal interface IMcpReadOnlyScopeFactory
{
    bool IsConfigured { get; }

    AsyncServiceScope CreateScope();

    void ClearPools();
}

internal sealed class McpReadOnlyScopeFactory : IMcpReadOnlyScopeFactory, IAsyncDisposable, IDisposable
{
    private readonly ServiceProvider? _provider;
    private readonly string? _effectiveConnectionString;

    public McpReadOnlyScopeFactory(McpOptions options, TimeProvider clock)
    {
        if (string.IsNullOrWhiteSpace(options.ReadOnlyConnectionString))
        {
            return;
        }

        var builder = new NpgsqlConnectionStringBuilder(options.ReadOnlyConnectionString);
        var existingOptions = builder.Options ?? string.Empty;
        if (!existingOptions.Contains("default_transaction_read_only", StringComparison.OrdinalIgnoreCase))
        {
            builder.Options = string.IsNullOrWhiteSpace(existingOptions)
                ? "-c default_transaction_read_only=on"
                : $"{existingOptions} -c default_transaction_read_only=on";
        }

        _effectiveConnectionString = builder.ConnectionString;

        var services = new ServiceCollection();
        services.AddSingleton(clock);
        services.AddLogging();
        services
            .AddAccountsModule(_effectiveConnectionString)
            .AddTransactionsModule(_effectiveConnectionString)
            .AddInvoicesModule(_effectiveConnectionString)
            .AddReimbursementsModule(_effectiveConnectionString)
            .AddPreferencesModule(_effectiveConnectionString)
            .AddReportsModule();

        _provider = services.BuildServiceProvider();
    }

    public bool IsConfigured => _provider is not null;

    public AsyncServiceScope CreateScope()
    {
        if (_provider is null)
        {
            throw new McpReadOnlyUnavailableException(
                "A conexão PostgreSQL somente leitura do MCP não está configurada. Defina ConnectionStrings:FinanceReadOnly ou Mcp:ReadOnlyConnectionString.");
        }

        return _provider.CreateAsyncScope();
    }

    public void ClearPools()
    {
        NpgsqlConnection.ClearAllPools();
    }

    public ValueTask DisposeAsync()
    {
        ClearPools();
        return _provider?.DisposeAsync() ?? ValueTask.CompletedTask;
    }

    public void Dispose()
    {
        ClearPools();
        _provider?.Dispose();
    }
}

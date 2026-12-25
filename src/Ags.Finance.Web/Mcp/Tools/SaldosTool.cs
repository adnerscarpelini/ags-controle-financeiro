using System.Text.Json;
using Ags.Finance.Modules.Accounts.Contracts;
using Ags.Finance.Modules.Identity.Contracts;
using Ags.Finance.Modules.Transactions.Contracts;
using Ags.Finance.Web.Mcp.Protocol;
using ModelContextProtocol.Protocol;

namespace Ags.Finance.Web.Mcp.Tools;

/// <summary>Ferramenta MCP `saldos` (#209): saldo efetivo de cada conta na data de corte.</summary>
internal sealed class SaldosTool(
    IMcpReadOnlyScopeFactory readOnlyScopeFactory,
    McpOptions options,
    TimeProvider clock) : IMcpTool
{
    private static readonly HashSet<string> s_allowedKeys = new(StringComparer.Ordinal)
    {
        "cutoffDate", "accountId", "includeArchived",
    };

    private static readonly JsonElement s_inputSchema = McpJson.ParseSchema("""
        {
          "type": "object",
          "additionalProperties": false,
          "properties": {
            "cutoffDate": { "type": "string", "description": "Data de corte (YYYY-MM-DD); padrão hoje. Datas futuras são recusadas." },
            "accountId": { "type": "string", "format": "uuid" },
            "includeArchived": { "type": "boolean" }
          }
        }
        """);

    public string Name => McpPermissions.Saldos;
    public string PermissionKey => McpPermissions.Saldos;
    public string Title => "Saldos efetivos das contas";
    public string Description => "Consulta o saldo efetivo registrado no AGS por conta na data de corte (incluindo receitas e baixas já efetivadas e descontando pagamentos de fatura confirmados).";
    public JsonElement InputSchema => s_inputSchema;
    public JsonElement? OutputSchema => null;

    public async Task<CallToolResult> ExecuteAsync(McpToolExecutionContext context, CancellationToken cancellationToken)
    {
        var unknown = McpInputValidator.RejectUnknownParameters(context.Arguments, s_allowedKeys);
        if (unknown is not null) { return McpToolDispatcher.CreateErrorResult("invalid_parameters", unknown); }

        var (requestedDate, e1) = McpInputValidator.ReadOptionalDate(context.Arguments, "cutoffDate");
        if (e1 is not null) { return McpToolDispatcher.CreateErrorResult("invalid_parameters", e1); }
        var (accountId, e2) = McpInputValidator.ReadOptionalGuid(context.Arguments, "accountId");
        if (e2 is not null) { return McpToolDispatcher.CreateErrorResult("invalid_parameters", e2); }
        var (includeArchived, e3) = McpInputValidator.ReadOptionalBool(context.Arguments, "includeArchived");
        if (e3 is not null) { return McpToolDispatcher.CreateErrorResult("invalid_parameters", e3); }

        var today = DateOnly.FromDateTime(clock.GetLocalNow().DateTime);
        var cutoffDate = requestedDate ?? today;
        if (cutoffDate > today)
        {
            return McpToolDispatcher.CreateErrorResult(
                "future_date_not_allowed",
                "Não é possível consultar saldo efetivo em data futura.",
                "Use 'projetar_caixa' ou 'extrato_caixa' para projeções após hoje.");
        }

        await using var scope = readOnlyScopeFactory.CreateScope();
        var accountsApi = scope.ServiceProvider.GetRequiredService<IAccountsReadQueries>();
        var transactions = scope.ServiceProvider.GetRequiredService<ITransactionsReadQueries>();

        var banksById = (await accountsApi.GetBanksAsync(cancellationToken)).ToDictionary(b => b.ExternalId, b => b.Name);
        var allAccounts = await accountsApi.GetAccountsAsync(activeOnly: false, cancellationToken);

        List<AccountDetails> selected;
        if (accountId is { } targetId)
        {
            var found = allAccounts.FirstOrDefault(a => a.ExternalId == targetId);
            if (found is null)
            {
                return McpToolDispatcher.CreateErrorResult("account_not_found", "Conta não encontrada.");
            }

            selected = [found];
        }
        else
        {
            selected = allAccounts
                .Where(a => includeArchived == true || a.IsActive)
                .OrderBy(a => a.Kind)
                .ThenBy(a => a.Name, StringComparer.CurrentCulture)
                .ToList();
        }

        var rows = new List<object>(selected.Count);
        var totalsByKind = new Dictionary<string, long>(StringComparer.Ordinal);
        long grandTotal = 0;

        foreach (var account in selected)
        {
            var balance = await transactions.GetEffectiveAccountBalanceAsync(account.ExternalId, cutoffDate, cancellationToken);
            var effectiveCents = balance is not null ? McpInputValidator.ToCents(balance.EffectiveBalance) : 0;
            var openingCents = balance is not null ? McpInputValidator.ToCents(balance.OpeningBalance) : 0;
            var kindKey = account.Kind.ToString().ToLowerInvariant();

            totalsByKind[kindKey] = totalsByKind.GetValueOrDefault(kindKey) + effectiveCents;
            grandTotal += effectiveCents;

            rows.Add(new
            {
                accountId = account.ExternalId,
                name = account.Name,
                bankName = banksById.GetValueOrDefault(account.BankExternalId),
                kind = kindKey,
                isActive = account.IsActive,
                openingDate = account.OpeningDate?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
                openingBalanceCents = openingCents,
                effectiveBalanceCents = effectiveCents,
                purposeBreakdownNote = account.Kind is AccountKind.Savings or AccountKind.Investment
                    ? "Conta agregada: o AGS não divide automaticamente o saldo interno por metas individuais."
                    : null,
            });
        }

        var envelope = new McpResponseEnvelope<object>(
            McpJson.DefaultSchemaVersion,
            Name,
            McpJson.DefaultCurrency,
            McpJson.DefaultTimezone,
            cutoffDate.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
            "cash_cutoff",
            McpProjectionStatus.RegisteredOnly,
            new { cutoffDate = cutoffDate.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture), accountId, includeArchived = includeArchived ?? false },
            null,
            new
            {
                note = "Os valores refletem apenas lançamentos e movimentos já efetivados no AGS até a data de corte, sem somar limite de cartão nem previsões.",
                totalEffectiveBalanceCents = grandTotal,
                subtotalsByKindCents = totalsByKind,
                accounts = rows,
            });

        return McpJson.BuildToolResult(envelope, options.MaxResponseBytes);
    }
}

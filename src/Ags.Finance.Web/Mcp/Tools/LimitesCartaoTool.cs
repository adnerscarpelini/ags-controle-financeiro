using System.Text.Json;
using Ags.Finance.Modules.Accounts.Contracts;
using Ags.Finance.Modules.Identity.Contracts;
using Ags.Finance.Modules.Invoices.Contracts;
using Ags.Finance.Web.Mcp.Protocol;
using ModelContextProtocol.Protocol;

namespace Ags.Finance.Web.Mcp.Tools;

/// <summary>Ferramenta MCP `limites_cartao` (#211): limite cadastrado, usado e disponível por cartão.</summary>
internal sealed class LimitesCartaoTool(
    IMcpReadOnlyScopeFactory readOnlyScopeFactory,
    McpOptions options,
    TimeProvider clock) : IMcpTool
{
    private static readonly HashSet<string> s_allowedKeys = new(StringComparer.Ordinal) { "cardId", "includeArchived" };

    private static readonly JsonElement s_inputSchema = McpJson.ParseSchema("""
        {
          "type": "object",
          "additionalProperties": false,
          "properties": {
            "cardId": { "type": "string", "format": "uuid" },
            "includeArchived": { "type": "boolean" }
          }
        }
        """);

    public string Name => McpPermissions.LimitesCartao;
    public string PermissionKey => McpPermissions.LimitesCartao;
    public string Title => "Limites disponíveis dos cartões";
    public string Description => "Consulta limite total cadastrado, limite comprometido (faturas em aberto e parcelas futuras, sem compensar crédito entre faturas) e limite livre por cartão.";
    public JsonElement InputSchema => s_inputSchema;
    public JsonElement? OutputSchema => null;

    public async Task<CallToolResult> ExecuteAsync(McpToolExecutionContext context, CancellationToken cancellationToken)
    {
        var unknown = McpInputValidator.RejectUnknownParameters(context.Arguments, s_allowedKeys);
        if (unknown is not null) { return McpToolDispatcher.CreateErrorResult("invalid_parameters", unknown); }

        var (cardId, e1) = McpInputValidator.ReadOptionalGuid(context.Arguments, "cardId");
        if (e1 is not null) { return McpToolDispatcher.CreateErrorResult("invalid_parameters", e1); }
        var (includeArchived, e2) = McpInputValidator.ReadOptionalBool(context.Arguments, "includeArchived");
        if (e2 is not null) { return McpToolDispatcher.CreateErrorResult("invalid_parameters", e2); }

        await using var scope = readOnlyScopeFactory.CreateScope();
        var accountsApi = scope.ServiceProvider.GetRequiredService<IAccountsReadQueries>();
        var invoicesApi = scope.ServiceProvider.GetRequiredService<IInvoicesReadQueries>();

        var cardsById = (await accountsApi.GetCreditCardsAsync(false, cancellationToken)).ToDictionary(c => c.ExternalId);
        if (cardId is { } targetCard && !cardsById.ContainsKey(targetCard))
        {
            return McpToolDispatcher.CreateErrorResult("card_not_found", "Cartão não encontrado.");
        }

        var limits = await invoicesApi.GetCardLimitsAsync(cardId, cancellationToken);
        var filtered = limits
            .Where(l => cardId is not null || includeArchived == true || (cardsById.TryGetValue(l.CardExternalId, out var c) && c.IsActive))
            .Select(l =>
            {
                var card = cardsById[l.CardExternalId];
                return new
                {
                    cardId = l.CardExternalId,
                    cardName = card.Name,
                    isActive = card.IsActive,
                    creditLimitCents = McpInputValidator.ToCents(l.Limit),
                    usedCents = McpInputValidator.ToCents(l.Used),
                    availableCents = McpInputValidator.ToCents(l.Available),
                    usedPercent = l.UsedPercent,
                    overLimit = l.Available.IsNegative,
                };
            })
            .ToArray();

        var today = DateOnly.FromDateTime(clock.GetLocalNow().DateTime);
        var envelope = new McpResponseEnvelope<object>(
            McpJson.DefaultSchemaVersion,
            Name,
            McpJson.DefaultCurrency,
            McpJson.DefaultTimezone,
            today.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
            "card_limit_position",
            McpProjectionStatus.RegisteredOnly,
            new { cardId, includeArchived = includeArchived ?? false },
            null,
            new
            {
                note = "Posição conforme registros do AGS. Uma nova compra parcelada compromete o valor total no limite disponível, mesmo quando apenas a primeira parcela vence no próximo mês.",
                cards = filtered,
            });

        return McpJson.BuildToolResult(envelope, options.MaxResponseBytes);
    }
}

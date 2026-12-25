using System.Text.Json;
using Ags.Finance.Modules.Accounts.Contracts;
using Ags.Finance.Modules.Identity.Contracts;
using Ags.Finance.Modules.Reimbursements.Contracts;
using Ags.Finance.Web.Mcp.Protocol;
using ModelContextProtocol.Protocol;

namespace Ags.Finance.Web.Mcp.Tools;

/// <summary>Ferramenta MCP `gastos_compartilhados` (#213): gastos compartilhados e reembolsos por pessoa, cartão e final.</summary>
internal sealed class GastosCompartilhadosTool(
    IMcpReadOnlyScopeFactory readOnlyScopeFactory,
    McpOptions options,
    TimeProvider clock) : IMcpTool
{
    private static readonly HashSet<string> s_allowedKeys = new(StringComparer.Ordinal)
    {
        "fromMonth", "toMonth", "cardId", "personId", "personName", "cardLastDigits",
    };

    private static readonly JsonElement s_inputSchema = McpJson.ParseSchema("""
        {
          "type": "object",
          "additionalProperties": false,
          "required": ["fromMonth", "toMonth"],
          "properties": {
            "fromMonth": { "type": "string", "description": "Mês inicial de referência (YYYY-MM)" },
            "toMonth": { "type": "string", "description": "Mês final de referência (YYYY-MM)" },
            "cardId": { "type": "string", "format": "uuid" },
            "personId": { "type": "string", "format": "uuid" },
            "personName": { "type": "string" },
            "cardLastDigits": { "type": "string", "description": "Últimos 4 dígitos cadastrados no cartão" }
          }
        }
        """);

    public string Name => McpPermissions.GastosCompartilhados;
    public string PermissionKey => McpPermissions.GastosCompartilhados;
    public string Title => "Gastos compartilhados e reembolsos";
    public string Description => "Distingue compras compartilhadas e reembolsos por pessoa, cartão, final cadastrado e fatura, separando previsto, recebido confirmado e pendência em aberto.";
    public JsonElement InputSchema => s_inputSchema;
    public JsonElement? OutputSchema => null;

    public async Task<CallToolResult> ExecuteAsync(McpToolExecutionContext context, CancellationToken cancellationToken)
    {
        var unknown = McpInputValidator.RejectUnknownParameters(context.Arguments, s_allowedKeys);
        if (unknown is not null) { return McpToolDispatcher.CreateErrorResult("invalid_parameters", unknown); }

        var (fromMonth, e1) = McpInputValidator.ReadOptionalMonth(context.Arguments, "fromMonth");
        if (e1 is not null) { return McpToolDispatcher.CreateErrorResult("invalid_parameters", e1); }
        var (toMonth, e2) = McpInputValidator.ReadOptionalMonth(context.Arguments, "toMonth");
        if (e2 is not null) { return McpToolDispatcher.CreateErrorResult("invalid_parameters", e2); }
        if (fromMonth is null || toMonth is null)
        {
            return McpToolDispatcher.CreateErrorResult("invalid_parameters", "Informe 'fromMonth' e 'toMonth' (YYYY-MM).");
        }

        var (rangeErr, hint) = McpInputValidator.ValidateMonthRange(fromMonth.Value, toMonth.Value, options.MaxMonthsPerRange);
        if (rangeErr is not null) { return McpToolDispatcher.CreateErrorResult("invalid_parameters", rangeErr, hint); }

        var (cardId, e3) = McpInputValidator.ReadOptionalGuid(context.Arguments, "cardId");
        if (e3 is not null) { return McpToolDispatcher.CreateErrorResult("invalid_parameters", e3); }
        var (personId, e4) = McpInputValidator.ReadOptionalGuid(context.Arguments, "personId");
        if (e4 is not null) { return McpToolDispatcher.CreateErrorResult("invalid_parameters", e4); }
        var (personName, e5) = McpInputValidator.ReadOptionalString(context.Arguments, "personName");
        if (e5 is not null) { return McpToolDispatcher.CreateErrorResult("invalid_parameters", e5); }
        var (lastDigits, e6) = McpInputValidator.ReadOptionalString(context.Arguments, "cardLastDigits");
        if (e6 is not null) { return McpToolDispatcher.CreateErrorResult("invalid_parameters", e6); }

        await using var scope = readOnlyScopeFactory.CreateScope();
        var reimbursementsApi = scope.ServiceProvider.GetRequiredService<IReimbursementsReadQueries>();
        var accountsApi = scope.ServiceProvider.GetRequiredService<IAccountsReadQueries>();

        var people = await reimbursementsApi.GetPeopleAsync(cancellationToken);
        if (personId is null && personName is not null)
        {
            var matches = people.Where(p => p.Name.Contains(personName, StringComparison.OrdinalIgnoreCase)).ToList();
            if (matches.Count == 0)
            {
                return McpToolDispatcher.CreateErrorResult(
                    "person_not_found",
                    $"Nenhuma pessoa de reembolso encontrada para '{personName}'.",
                    "Informe o total já utilizado pelo titular ou cadastre a pessoa no AGS.");
            }

            if (matches.Count > 1)
            {
                return McpToolDispatcher.CreateErrorResult(
                    "ambiguous_person",
                    $"Mais de uma pessoa corresponde a '{personName}': {string.Join(", ", matches.Select(m => m.Name))}.",
                    "Informe 'personId' ou o nome exato.");
            }

            personId = matches[0].ExternalId;
        }

        var cards = await accountsApi.GetCreditCardsAsync(false, cancellationToken);
        var cardsById = cards.ToDictionary(c => c.ExternalId);

        Guid? digitsExternalId = null;
        if (lastDigits is not null)
        {
            var matchedDigits = new List<(Guid CardId, string CardName, CardLastDigitsDetails Digits)>();
            foreach (var card in cards.Where(c => cardId is null || c.ExternalId == cardId.Value))
            {
                var cardDigitsList = await accountsApi.GetCardLastDigitsAsync(card.ExternalId, false, cancellationToken);
                foreach (var d in cardDigitsList.Where(d => string.Equals(d.Digits, lastDigits, StringComparison.OrdinalIgnoreCase)))
                {
                    matchedDigits.Add((card.ExternalId, card.Name, d));
                }
            }

            if (matchedDigits.Count == 0)
            {
                return McpToolDispatcher.CreateErrorResult("last_digits_not_found", $"Final de cartão '{lastDigits}' não encontrado.");
            }

            if (matchedDigits.Count > 1)
            {
                return McpToolDispatcher.CreateErrorResult(
                    "ambiguous_last_digits",
                    $"O final '{lastDigits}' existe em mais de um cartão ({string.Join(", ", matchedDigits.Select(m => m.CardName))}).",
                    "Informe também 'cardId' para identificar o cartão corretamente.");
            }

            digitsExternalId = matchedDigits[0].Digits.ExternalId;
            cardId ??= matchedDigits[0].CardId;
        }

        var items = await reimbursementsApi.GetSharedCardExpensesAsync(
            fromMonth.Value,
            toMonth.Value,
            cardId,
            personId,
            digitsExternalId,
            cancellationToken);

        var byInvoiceAndPerson = items
            .GroupBy(i => (
                Month: McpInputValidator.FormatMonth(i.Month),
                i.CardExternalId,
                CardName: cardsById.GetValueOrDefault(i.CardExternalId)?.Name ?? "Cartão",
                i.PersonExternalId,
                PersonName: i.PersonName ?? (digitsExternalId is not null ? "Sem reembolso atribuído (filtrado por final)" : "Sem pessoa")))
            .Select(g => new
            {
                referenceMonth = g.Key.Month,
                cardId = g.Key.CardExternalId,
                cardName = g.Key.CardName,
                personId = g.Key.PersonExternalId,
                personName = g.Key.PersonName,
                itemCount = g.Count(),
                grossAttributedCents = g.Sum(x => McpInputValidator.ToCents(x.GrossAmount)),
                expectedReimbursementCents = g.Sum(x => McpInputValidator.ToCents(x.ExpectedReimbursement)),
                receivedConfirmedCents = g.Sum(x => McpInputValidator.ToCents(x.ReceivedReimbursement)),
                pendingReimbursementCents = g.Sum(x => McpInputValidator.ToCents(x.PendingReimbursement)),
            })
            .OrderBy(g => g.referenceMonth, StringComparer.Ordinal)
            .ThenBy(g => g.cardName, StringComparer.CurrentCulture)
            .ToArray();

        var today = DateOnly.FromDateTime(clock.GetLocalNow().DateTime);
        var envelope = new McpResponseEnvelope<object>(
            McpJson.DefaultSchemaVersion,
            Name,
            McpJson.DefaultCurrency,
            McpJson.DefaultTimezone,
            today.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
            "invoice_reference",
            items.Any(i => i.IsProjected) ? McpProjectionStatus.IncludesProjected : McpProjectionStatus.RegisteredOnly,
            new
            {
                fromMonth = McpInputValidator.FormatMonth(fromMonth.Value),
                toMonth = McpInputValidator.FormatMonth(toMonth.Value),
                cardId,
                personId,
                cardLastDigits = lastDigits,
            },
            null,
            new
            {
                note = "A fatura integral continua sendo obrigação do titular. Reembolsos pendentes não aumentam o caixa nem o teto disponível.",
                totalGrossAttributedCents = items.Sum(i => McpInputValidator.ToCents(i.GrossAmount)),
                totalExpectedReimbursementCents = items.Sum(i => McpInputValidator.ToCents(i.ExpectedReimbursement)),
                totalReceivedConfirmedCents = items.Sum(i => McpInputValidator.ToCents(i.ReceivedReimbursement)),
                totalPendingReimbursementCents = items.Sum(i => McpInputValidator.ToCents(i.PendingReimbursement)),
                byInvoiceAndPerson,
            });

        return McpJson.BuildToolResult(envelope, options.MaxResponseBytes);
    }
}

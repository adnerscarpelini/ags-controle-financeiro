using System.Text.Json;
using Ags.Finance.Modules.Accounts.Contracts;
using Ags.Finance.Modules.Identity.Contracts;
using Ags.Finance.Modules.Invoices.Contracts;
using Ags.Finance.Modules.Transactions.Contracts;
using Ags.Finance.SharedKernel;
using Ags.Finance.Web.Mcp.Protocol;
using ModelContextProtocol.Protocol;

namespace Ags.Finance.Web.Mcp.Tools;

/// <summary>Ferramenta MCP `projetar_caixa` (#212): curva diária de saldo, menor folga e simulação transitória de reservas/despesas.</summary>
internal sealed class ProjetarCaixaTool(
    IMcpReadOnlyScopeFactory readOnlyScopeFactory,
    McpOptions options,
    TimeProvider clock) : IMcpTool
{
    private static readonly HashSet<string> s_allowedKeys = new(StringComparer.Ordinal)
    {
        "horizonDate", "accountId", "floorCents", "reservedInBalanceCents",
        "plannedContributionCents", "extraIncomeCents", "extraIncomeDate",
        "extraExpenseCents", "extraExpenseDate", "invoicePrepaymentCents",
        "invoicePrepaymentDueDate", "includeUncertainInflows",
    };

    private static readonly JsonElement s_inputSchema = McpJson.ParseSchema("""
        {
          "type": "object",
          "additionalProperties": false,
          "required": ["horizonDate"],
          "properties": {
            "horizonDate": { "type": "string", "description": "Data limite da projeção (YYYY-MM-DD, hoje ou futura)" },
            "accountId": { "type": "string", "format": "uuid" },
            "floorCents": { "type": "integer", "minimum": 0, "description": "Piso de segurança desejado em centavos" },
            "reservedInBalanceCents": { "type": "integer", "minimum": 0, "description": "Valor já reservado dentro do saldo consultado" },
            "plannedContributionCents": { "type": "integer", "minimum": 0, "description": "Aporte hipotético hoje em centavos" },
            "extraIncomeCents": { "type": "integer", "minimum": 0, "description": "Renda extra hipotética ainda não lançada" },
            "extraIncomeDate": { "type": "string", "description": "Data da renda extra hipotética (padrão hoje)" },
            "extraExpenseCents": { "type": "integer", "minimum": 0, "description": "Despesa adicional hipotética em centavos" },
            "extraExpenseDate": { "type": "string", "description": "Vencimento da despesa adicional hipotética (padrão hoje)" },
            "invoicePrepaymentCents": { "type": "integer", "minimum": 0, "description": "Antecipação hipotética de fatura hoje (abate a obrigação na data de vencimento)" },
            "invoicePrepaymentDueDate": { "type": "string", "description": "Data de vencimento da fatura abatida pela antecipação" },
            "includeUncertainInflows": { "type": "boolean", "description": "Incluir receitas pendentes/projetadas (padrão true)" }
          }
        }
        """);

    public string Name => McpPermissions.ProjetarCaixa;
    public string PermissionKey => McpPermissions.ProjetarCaixa;
    public string Title => "Projeção diária de caixa e margem";
    public string Description => "Calcula a evolução diária de saldo a partir da posição efetiva de hoje até a data horizonte, localizando o dia de menor folga, déficit e margem segura para reservas, aportes ou antecipação de fatura.";
    public JsonElement InputSchema => s_inputSchema;
    public JsonElement? OutputSchema => null;

    public async Task<CallToolResult> ExecuteAsync(McpToolExecutionContext context, CancellationToken cancellationToken)
    {
        var unknown = McpInputValidator.RejectUnknownParameters(context.Arguments, s_allowedKeys);
        if (unknown is not null) { return McpToolDispatcher.CreateErrorResult("invalid_parameters", unknown); }

        var (horizonDate, e1) = McpInputValidator.ReadOptionalDate(context.Arguments, "horizonDate");
        if (e1 is not null || horizonDate is null)
        {
            return McpToolDispatcher.CreateErrorResult("invalid_parameters", e1 ?? "Informe 'horizonDate' (YYYY-MM-DD).");
        }

        var today = DateOnly.FromDateTime(clock.GetLocalNow().DateTime);
        var (rangeErr, hint) = McpInputValidator.ValidateDateRange(today, horizonDate.Value, options.MaxMonthsPerRange);
        if (rangeErr is not null) { return McpToolDispatcher.CreateErrorResult("invalid_parameters", rangeErr, hint); }

        var (accountId, e2) = McpInputValidator.ReadOptionalGuid(context.Arguments, "accountId");
        if (e2 is not null) { return McpToolDispatcher.CreateErrorResult("invalid_parameters", e2); }
        var (floorCents, e3) = McpInputValidator.ReadOptionalCents(context.Arguments, "floorCents");
        if (e3 is not null) { return McpToolDispatcher.CreateErrorResult("invalid_parameters", e3); }
        var (reservedInBalanceCents, e4) = McpInputValidator.ReadOptionalCents(context.Arguments, "reservedInBalanceCents");
        if (e4 is not null) { return McpToolDispatcher.CreateErrorResult("invalid_parameters", e4); }
        var (plannedContributionCents, e5) = McpInputValidator.ReadOptionalCents(context.Arguments, "plannedContributionCents");
        if (e5 is not null) { return McpToolDispatcher.CreateErrorResult("invalid_parameters", e5); }
        var (extraIncomeCents, e6) = McpInputValidator.ReadOptionalCents(context.Arguments, "extraIncomeCents");
        if (e6 is not null) { return McpToolDispatcher.CreateErrorResult("invalid_parameters", e6); }
        var (extraIncomeDate, e7) = McpInputValidator.ReadOptionalDate(context.Arguments, "extraIncomeDate");
        if (e7 is not null) { return McpToolDispatcher.CreateErrorResult("invalid_parameters", e7); }
        var (extraExpenseCents, e8) = McpInputValidator.ReadOptionalCents(context.Arguments, "extraExpenseCents");
        if (e8 is not null) { return McpToolDispatcher.CreateErrorResult("invalid_parameters", e8); }
        var (extraExpenseDate, e9) = McpInputValidator.ReadOptionalDate(context.Arguments, "extraExpenseDate");
        if (e9 is not null) { return McpToolDispatcher.CreateErrorResult("invalid_parameters", e9); }
        var (prepayCents, e10) = McpInputValidator.ReadOptionalCents(context.Arguments, "invoicePrepaymentCents");
        if (e10 is not null) { return McpToolDispatcher.CreateErrorResult("invalid_parameters", e10); }
        var (prepayDueDate, e11) = McpInputValidator.ReadOptionalDate(context.Arguments, "invoicePrepaymentDueDate");
        if (e11 is not null) { return McpToolDispatcher.CreateErrorResult("invalid_parameters", e11); }
        var (includeUncertainInflows, e12) = McpInputValidator.ReadOptionalBool(context.Arguments, "includeUncertainInflows");
        if (e12 is not null) { return McpToolDispatcher.CreateErrorResult("invalid_parameters", e12); }

        var useUncertainInflows = includeUncertainInflows ?? true;
        var floor = floorCents ?? 0;
        var reservedInBalance = reservedInBalanceCents ?? 0;

        await using var scope = readOnlyScopeFactory.CreateScope();
        var accountsApi = scope.ServiceProvider.GetRequiredService<IAccountsReadQueries>();
        var transactions = scope.ServiceProvider.GetRequiredService<ITransactionsReadQueries>();
        var invoicesApi = scope.ServiceProvider.GetRequiredService<IInvoicesReadQueries>();

        var allAccounts = await accountsApi.GetAccountsAsync(activeOnly: false, cancellationToken);
        List<AccountDetails> selectedAccounts;
        if (accountId is { } targetId)
        {
            var found = allAccounts.FirstOrDefault(a => a.ExternalId == targetId);
            if (found is null) { return McpToolDispatcher.CreateErrorResult("account_not_found", "Conta não encontrada."); }
            selectedAccounts = [found];
        }
        else
        {
            selectedAccounts = allAccounts.Where(a => a.IsActive && a.Kind == AccountKind.Checking).ToList();
        }

        var selectedIds = selectedAccounts.Select(a => a.ExternalId).ToHashSet();

        long openingBalanceCents = 0;
        foreach (var acc in selectedAccounts)
        {
            var bal = await transactions.GetEffectiveAccountBalanceAsync(acc.ExternalId, today, cancellationToken);
            if (bal is not null)
            {
                openingBalanceCents += McpInputValidator.ToCents(bal.EffectiveBalance);
            }
        }

        var eventsByDate = new Dictionary<DateOnly, List<DailyEvent>>();
        void AddEvent(DateOnly date, long amountCents, string label, string kind)
        {
            var effectiveDate = date < today ? today : date;
            if (effectiveDate > horizonDate.Value) { return; }
            if (!eventsByDate.TryGetValue(effectiveDate, out var list))
            {
                list = [];
                eventsByDate[effectiveDate] = list;
            }

            list.Add(new DailyEvent(amountCents, label, kind));
        }

        long overduePendingOutflowsCents = 0;

        // 1. Pendências e recorrências fora do cartão.
        var entriesRes = await transactions.GetEntriesWithProjectedRecurrencesAsync(today.AddMonths(-6), horizonDate, null, null, cancellationToken);
        foreach (var item in entriesRes.Entries)
        {
            var e = item.Entry;
            if (e.CardExternalId is not null || e.IsEffective) { continue; }
            if (!selectedIds.Contains(e.AccountExternalId)) { continue; }
            if (e.Date > horizonDate.Value) { continue; }

            var cents = McpInputValidator.ToCents(e.Amount);
            if (cents > 0 && !useUncertainInflows) { continue; }
            if (cents < 0 && e.Date < today) { overduePendingOutflowsCents += -cents; }

            AddEvent(e.Date, cents, e.MerchantName, item.IsProjected ? "projected_entry" : "pending_entry");
        }

        // 2. Transferências recorrentes não confirmadas que entram ou saem do conjunto de contas.
        var transfersRes = await transactions.GetProjectedRecurringTransfersAsync(today.AddMonths(-1), horizonDate.Value, cancellationToken);
        foreach (var tr in transfersRes.Occurrences.Where(t => !t.IsConfirmed))
        {
            var srcIn = selectedIds.Contains(tr.SourceAccountExternalId);
            var dstIn = selectedIds.Contains(tr.DestinationAccountExternalId);
            if (srcIn == dstIn) { continue; } // Transferência interna ao conjunto se anula.

            var cents = McpInputValidator.ToCents(tr.Amount);
            if (srcIn)
            {
                AddEvent(tr.Date, -cents, "Transferência recorrente (saída)", tr.IsProjected ? "projected_transfer" : "pending_transfer");
            }
            else if (useUncertainInflows)
            {
                AddEvent(tr.Date, cents, "Transferência recorrente (entrada)", tr.IsProjected ? "projected_transfer" : "pending_transfer");
            }
        }

        // 3. Obrigações remanescentes de faturas de cartão por vencimento.
        var fromMonth = ReferenceMonth.FromDate(today).AddMonths(-1);
        var toMonth = ReferenceMonth.FromDate(horizonDate.Value).AddMonths(1);
        var invoicesRes = await invoicesApi.GetInvoicesAsync(fromMonth, toMonth, null, cancellationToken);
        foreach (var inv in invoicesRes.Invoices)
        {
            if (inv.Status == InvoiceStatus.Paid) { continue; }
            if (inv.DueDate > horizonDate.Value) { continue; }
            if (!selectedIds.Contains(inv.SuggestedAccountExternalId)) { continue; }

            var remainingCents = McpInputValidator.ToCents(inv.ProjectedRemainingBalance);
            if (remainingCents <= 0) { continue; }

            AddEvent(inv.DueDate, -remainingCents, $"Fatura {inv.CardName} ({McpInputValidator.FormatMonth(inv.Month)})", "card_invoice");
        }

        // 4. Hipóteses transitórias (nunca persistidas).
        if (plannedContributionCents is > 0)
        {
            AddEvent(today, -plannedContributionCents.Value, "Aporte hipotético", "hypothesis");
        }

        if (extraIncomeCents is > 0)
        {
            AddEvent(extraIncomeDate ?? today, extraIncomeCents.Value, "Renda extra hipotética", "hypothesis");
        }

        if (extraExpenseCents is > 0)
        {
            AddEvent(extraExpenseDate ?? today, -extraExpenseCents.Value, "Despesa adicional hipotética", "hypothesis");
        }

        if (prepayCents is > 0)
        {
            AddEvent(today, -prepayCents.Value, "Antecipação hipotética de fatura", "hypothesis");
            if (prepayDueDate is { } due && due >= today && due <= horizonDate.Value)
            {
                AddEvent(due, prepayCents.Value, "Abatimento correspondente no vencimento da fatura", "hypothesis");
            }
        }

        // Simulação diária conservadora: saídas antes de entradas incertas no mesmo dia.
        var availableStartCents = openingBalanceCents - reservedInBalance;
        var running = availableStartCents;
        var lowestBalance = running;
        var lowestDate = today;
        DateOnly? firstDeficitDate = running < floor ? today : null;

        var timeline = new List<object>();
        foreach (var day in eventsByDate.Keys.OrderBy(d => d))
        {
            var dayEvents = eventsByDate[day];
            var dayOutflows = dayEvents.Where(e => e.AmountCents < 0).Sum(e => e.AmountCents);
            var dayInflows = dayEvents.Where(e => e.AmountCents > 0).Sum(e => e.AmountCents);

            // Regra conservadora: avalia o vale intradiário após débitos antes das receitas incertas do mesmo dia.
            var intradayAfterOutflows = running + dayOutflows;
            if (intradayAfterOutflows < lowestBalance)
            {
                lowestBalance = intradayAfterOutflows;
                lowestDate = day;
            }

            if (firstDeficitDate is null && intradayAfterOutflows < floor)
            {
                firstDeficitDate = day;
            }

            running = intradayAfterOutflows + dayInflows;
            if (running < lowestBalance)
            {
                lowestBalance = running;
                lowestDate = day;
            }

            if (firstDeficitDate is null && running < floor)
            {
                firstDeficitDate = day;
            }

            timeline.Add(new
            {
                date = day.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
                inflowsCents = dayInflows,
                outflowsCents = -dayOutflows,
                intradayLowestCents = intradayAfterOutflows,
                endOfDayBalanceCents = running,
                eventCount = dayEvents.Count,
            });
        }

        var marginAboveFloor = lowestBalance - floor;
        var safeAdditionalTodayCents = Math.Max(0, marginAboveFloor);
        var deficitToPreserveFloorCents = marginAboveFloor < 0 ? -marginAboveFloor : 0;

        var projectionStatus = !entriesRes.ProjectionComplete || !invoicesRes.ProjectionComplete
            ? McpProjectionStatus.IncompleteProjection
            : McpProjectionStatus.IncludesProjected;

        var envelope = new McpResponseEnvelope<object>(
            McpJson.DefaultSchemaVersion,
            Name,
            McpJson.DefaultCurrency,
            McpJson.DefaultTimezone,
            today.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
            "cash_projection",
            projectionStatus,
            new
            {
                horizonDate = horizonDate.Value.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
                accountId,
                floorCents = floor,
                reservedInBalanceCents = reservedInBalance,
                plannedContributionCents = plannedContributionCents ?? 0,
                extraIncomeCents = extraIncomeCents ?? 0,
                extraExpenseCents = extraExpenseCents ?? 0,
                invoicePrepaymentCents = prepayCents ?? 0,
                includeUncertainInflows = useUncertainInflows,
            },
            null,
            new
            {
                assumptions = "Projeção conservadora: débitos do dia são avaliados antes de entradas incertas do mesmo dia. Reembolsos pendentes não são somados como caixa disponível.",
                accountsIncluded = selectedAccounts.Select(a => new { accountId = a.ExternalId, name = a.Name, kind = a.Kind.ToString().ToLowerInvariant() }),
                openingEffectiveBalanceCents = openingBalanceCents,
                reservedInBalanceCents = reservedInBalance,
                availableOpeningBalanceCents = availableStartCents,
                overduePendingOutflowsCents,
                lowestBalanceCents = lowestBalance,
                lowestBalanceDate = lowestDate.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
                endBalanceCents = running,
                floorCents = floor,
                safeAdditionalTodayCents,
                deficitToPreserveFloorCents,
                firstDeficitDate = firstDeficitDate?.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
                timeline,
            });

        return McpJson.BuildToolResult(envelope, options.MaxResponseBytes);
    }

    private sealed record DailyEvent(long AmountCents, string Label, string Kind);
}

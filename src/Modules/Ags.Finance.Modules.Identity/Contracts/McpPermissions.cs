namespace Ags.Finance.Modules.Identity.Contracts;

public sealed record McpPermissionInfo(
    string Key,
    string Label,
    string Area,
    string Description,
    string DependenciesNote);

/// <summary>Catálogo fechado de permissões MCP. Toda nova ferramenta nasce desmarcada por padrão.</summary>
public static class McpPermissions
{
    public const string Lancamentos = "lancamentos";
    public const string ResumoPeriodo = "resumo_periodo";
    public const string TotaisPorCategoria = "totais_por_categoria";
    public const string Saldos = "saldos";
    public const string ExtratoCaixa = "extrato_caixa";
    public const string ProjetarCaixa = "projetar_caixa";
    public const string Faturas = "faturas";
    public const string LimitesCartao = "limites_cartao";
    public const string GastosCompartilhados = "gastos_compartilhados";
    public const string CompararCashback = "comparar_cashback";

    public static IReadOnlyList<McpPermissionInfo> All { get; } =
    [
        new(
            Lancamentos,
            "Extrato de receitas e despesas",
            "Extrato e gastos",
            "Lista receitas e despesas por período (incluindo compras no cartão e fixos), com filtros e paginação.",
            "Inclui compras no cartão mesmo quando o acesso ao caixa estiver desligado."),
        new(
            ResumoPeriodo,
            "Resumo do período",
            "Extrato e gastos",
            "Soma receitas, despesas e resultado do intervalo completo, separando registrado e projetado.",
            "Usa a mesma base temporal do extrato analítico."),
        new(
            TotaisPorCategoria,
            "Agrupamento por categoria",
            "Extrato e gastos",
            "Agrupa receitas e despesas por categoria e subcategoria sem expor lançamentos individuais.",
            "Não concede acesso ao extrato detalhado, saldos, faturas ou compartilhamento."),
        new(
            Saldos,
            "Saldos das contas",
            "Caixa e planejamento",
            "Consulta o saldo efetivo de cada conta ativa ou arquivada na data de corte.",
            "Necessário para avaliar reservas, metas e margem de caixa."),
        new(
            ExtratoCaixa,
            "Extrato de caixa efetivado e previsto",
            "Caixa e planejamento",
            "Consulta entradas, saídas, débitos de fatura e transferências recorrentes por conta.",
            "Base de fluxo de caixa para projeção diária."),
        new(
            ProjetarCaixa,
            "Margem diária e projeção de reservas",
            "Caixa e planejamento",
            "Calcula a curva diária de saldo, o dia de menor folga e quanto cabe reservar ou adiantar.",
            "Combina saldos, extrato de caixa e faturas em aberto."),
        new(
            Faturas,
            "Faturas dos cartões",
            "Cartões",
            "Consulta fechamento, vencimento, situação, valor em aberto e compromissos futuros por cartão.",
            "Necessário para avaliar antecipação e teto de fatura."),
        new(
            LimitesCartao,
            "Limite disponível dos cartões",
            "Cartões",
            "Consulta limite total, valor comprometido (faturas e parcelas futuras) e crédito livre por cartão.",
            "Complementa faturas e margem diária na avaliação de novas compras."),
        new(
            GastosCompartilhados,
            "Gastos compartilhados e reembolsos",
            "Compartilhamento",
            "Distingue compras próprias e compartilhadas por pessoa e fatura, separando pendente e recebido.",
            "Reembolsos pendentes não ampliam o teto de gasto disponível."),
        new(
            CompararCashback,
            "Comparação de cashback",
            "Cartões",
            "Compara cashback previsto, a receber e recebido confirmado por cartão e banco, com taxa efetiva.",
            "Retorna apenas agregados por cartão e banco, sem compras individuais."),
    ];

    private static readonly HashSet<string> s_knownKeys = new(All.Select(info => info.Key), StringComparer.Ordinal);

    public static bool IsKnown(string? key)
    {
        return !string.IsNullOrWhiteSpace(key) && s_knownKeys.Contains(key);
    }
}

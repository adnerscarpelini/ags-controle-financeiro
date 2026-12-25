namespace Ags.Finance.Modules.Identity.Domain;

internal enum McpConnectionState
{
    Active = 0,
    Expired = 1,
    Revoked = 2,
}

internal static class KnownMcpPermissions
{
    private static readonly HashSet<string> s_keys = new(StringComparer.Ordinal)
    {
        "lancamentos",
        "resumo_periodo",
        "totais_por_categoria",
        "saldos",
        "extrato_caixa",
        "projetar_caixa",
        "faturas",
        "limites_cartao",
        "gastos_compartilhados",
        "comparar_cashback",
    };

    public static bool IsKnown(string? key) => !string.IsNullOrWhiteSpace(key) && s_keys.Contains(key);
}

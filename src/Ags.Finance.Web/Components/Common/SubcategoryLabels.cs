using System.Globalization;
using Ags.Finance.Modules.Transactions.Contracts;

namespace Ags.Finance.Web.Components.Common;

/// <summary>
/// Textos do tipo de categoria e da subcategoria com o tipo, para distinguir nomes iguais em despesas e receitas (#160).
/// </summary>
internal static class SubcategoryLabels
{
    private static readonly StringComparer s_comparer = StringComparer.Create(CultureInfo.GetCultureInfo("pt-BR"), ignoreCase: true);

    public static string KindPlural(CategoryKind kind) => kind switch
    {
        CategoryKind.Income => "Receitas",
        CategoryKind.Transfer => "Transferências",
        _ => "Despesas",
    };

    public static string KindSingular(CategoryKind kind) => kind switch
    {
        CategoryKind.Income => "Receita",
        CategoryKind.Transfer => "Transferência",
        _ => "Despesa",
    };

    /// <summary><c>Categoria › Subcategoria</c>.</summary>
    public static string Path(SubcategoryDetails item) => item.DisplayName.Replace(" > ", " › ", StringComparison.Ordinal);

    /// <summary><c>Categoria › Subcategoria · Despesa</c>.</summary>
    public static string WithKind(SubcategoryDetails item) => $"{Path(item)} · {KindSingular(item.Kind)}";

    /// <summary>Grupos na ordem Despesas, Receitas e Transferências, só os que têm itens, cada um em ordem alfabética.</summary>
    public static IReadOnlyList<IGrouping<CategoryKind, SubcategoryDetails>> GroupByKind(IEnumerable<SubcategoryDetails> items) => items
        .OrderBy(x => x.Kind)
        .ThenBy(Path, s_comparer)
        .GroupBy(x => x.Kind)
        .ToList();
}

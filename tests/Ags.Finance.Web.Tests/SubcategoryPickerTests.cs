using Ags.Finance.Modules.Transactions.Contracts;
using Ags.Finance.Web.Components.Common;
using Bunit;
using Microsoft.AspNetCore.Components.Web;

namespace Ags.Finance.Web.Tests;

/// <summary>Busca digitável de categorias e subcategorias cadastradas (#177, #178).</summary>
public sealed class SubcategoryPickerTests
{
    private static readonly Guid s_housingId = Guid.CreateVersion7();
    private static readonly Guid s_foodId = Guid.CreateVersion7();
    private static readonly Guid s_incomeId = Guid.CreateVersion7();

    private static readonly IReadOnlyList<CategoryDetails> s_categories =
    [
        new(s_housingId, "Moradia", CategoryKind.Expense, true),
        new(s_foodId, "Alimentação", CategoryKind.Expense, true),
        new(s_incomeId, "Renda", CategoryKind.Income, true),
    ];

    private static readonly IReadOnlyList<SubcategoryDetails> s_items =
    [
        new(Guid.CreateVersion7(), s_housingId, "Conta de água", "Moradia > Conta de água", CategoryKind.Expense, true),
        new(Guid.CreateVersion7(), s_foodId, "Supermercado", "Alimentação > Supermercado", CategoryKind.Expense, true),
        new(Guid.CreateVersion7(), s_incomeId, "Salário", "Renda > Salário", CategoryKind.Income, true),
    ];

    [Fact]
    public async Task FiltersWithoutAccentsOrCaseAndSelectsWithEnter()
    {
        await using var context = new BunitContext().UseAppUi();
        var selected = Guid.Empty;
        var picker = context.Render<SubcategoryPicker>(parameters => parameters
            .Add(x => x.Id, "sub")
            .Add(x => x.Items, s_items.Where(x => x.Kind == CategoryKind.Expense).ToList())
            .Add(x => x.Categories, s_categories)
            .Add(x => x.Value, selected)
            .Add(x => x.ValueChanged, (Guid id) => selected = id));

        await picker.Find("#sub").InputAsync("agua");

        var options = picker.FindAll("[role=option]");
        var match = Assert.Single(options);
        Assert.Equal("Moradia › Conta de água", match.TextContent.Trim());

        await picker.Find("#sub").KeyDownAsync(new KeyboardEventArgs { Key = "Enter" });

        Assert.Equal(s_items[0].ExternalId, selected);
        Assert.Equal("Moradia › Conta de água", picker.Find("#sub").GetAttribute("value"));
        Assert.Empty(picker.FindAll("#sub-listbox"));
    }

    [Fact]
    public async Task RejectsFreeTextAndShowsEmptyMessageWhenNothingMatches()
    {
        await using var context = new BunitContext().UseAppUi();
        var selected = Guid.Empty;
        var picker = context.Render<SubcategoryPicker>(parameters => parameters
            .Add(x => x.Id, "sub")
            .Add(x => x.Items, s_items)
            .Add(x => x.Categories, s_categories)
            .Add(x => x.Value, selected)
            .Add(x => x.ValueChanged, (Guid id) => selected = id));

        await picker.Find("#sub").InputAsync("xyz123");

        Assert.Equal("Nenhuma subcategoria encontrada", picker.Find("[data-combobox-empty]").TextContent.Trim());
        Assert.Equal(Guid.Empty, selected);

        await picker.Find("#sub").BlurAsync();

        Assert.Equal(Guid.Empty, selected);
        Assert.Equal(string.Empty, picker.Find("#sub").GetAttribute("value"));
    }

    [Fact]
    public async Task RestoresPreviousSelectionOnBlurAfterPartialTypingAndClearsWithButton()
    {
        await using var context = new BunitContext().UseAppUi();
        var selected = s_items[1].ExternalId;
        var picker = context.Render<SubcategoryPicker>(parameters => parameters
            .Add(x => x.Id, "sub")
            .Add(x => x.Items, s_items)
            .Add(x => x.Categories, s_categories)
            .Add(x => x.Value, selected)
            .Add(x => x.ValueChanged, (Guid id) => selected = id));

        Assert.Equal("Alimentação › Supermercado", picker.Find("#sub").GetAttribute("value"));

        await picker.Find("#sub").InputAsync("inexistente");
        await picker.Find("#sub").BlurAsync();

        Assert.Equal(s_items[1].ExternalId, selected);
        Assert.Equal("Alimentação › Supermercado", picker.Find("#sub").GetAttribute("value"));

        await picker.Find("[data-combobox-clear]").ClickAsync(new MouseEventArgs());

        Assert.Equal(Guid.Empty, selected);
        Assert.Equal(string.Empty, picker.Find("#sub").GetAttribute("value"));
    }

    [Fact]
    public async Task OptionalPickerGroupsByKindShowsKindAndFiltersByKindName()
    {
        await using var context = new BunitContext().UseAppUi();
        var selected = Guid.Empty;
        var picker = context.Render<SubcategoryPicker>(parameters => parameters
            .Add(x => x.Id, "merchant-sub")
            .Add(x => x.Items, s_items)
            .Add(x => x.GroupByKind, true)
            .Add(x => x.ShowKind, true)
            .Add(x => x.AllowEmpty, true)
            .Add(x => x.Value, selected)
            .Add(x => x.ValueChanged, (Guid id) => selected = id));

        await picker.Find("#merchant-sub").InputAsync("salario");

        var option = Assert.Single(picker.FindAll("[role=option]"));
        Assert.Equal("Renda › Salário", option.TextContent.Trim());
        Assert.Equal("Renda › Salário · Receita", option.GetAttribute("data-option-label"));

        await option.ClickAsync(new MouseEventArgs());

        Assert.Equal(s_items[2].ExternalId, selected);
        Assert.Equal("Renda › Salário · Receita", picker.Find("#merchant-sub").GetAttribute("value"));
    }
}

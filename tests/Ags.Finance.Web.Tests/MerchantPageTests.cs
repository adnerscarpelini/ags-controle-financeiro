using Ags.Finance.Modules.Transactions.Contracts;
using Ags.Finance.Web.Components.Pages;
using Bunit;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;

namespace Ags.Finance.Web.Tests;

public sealed class MerchantPageTests
{
    [Fact]
    public async Task SuggestsEquivalentDescriptionBeforeSaveAndConfirmsMerge()
    {
        await using var ui = await RegistryUi.CreateAsync();
        var catalog = ui.Context.Services.GetRequiredService<IMerchantCatalog>();
        var original = await catalog.SaveAsync(null, "Padaria São Exemplo", null);
        var target = await catalog.SaveAsync(null, "Padaria Nova", null);
        var page = ui.Context.Render<Merchants>();
        page.WaitForAssertion(() => Assert.Equal(2, RegistryUi.Rows(page).Count));
        Assert.Empty(page.FindAll("form"));

        await page.Find("[data-registry-new]").ClickAsync(new MouseEventArgs());
        await ui.Dialogs.WaitForElement("#merchant-name").InputAsync("Padaria Sao Exemplo");
        ui.Dialogs.WaitForAssertion(() => Assert.Contains("Padaria São Exemplo", ui.Dialogs.Find("[aria-label=Sugestões]").TextContent, StringComparison.Ordinal));
        await ui.Dialogs.Find("#merchant-form").SubmitAsync(EventArgs.Empty);
        ui.Dialogs.WaitForAssertion(() => Assert.Contains("já existe", ui.Dialogs.Find("[data-entry-error]").TextContent, StringComparison.Ordinal));
        Assert.Equal("Padaria Sao Exemplo", ui.Dialogs.Find("#merchant-name").GetAttribute("value"));
        Assert.Equal(2, (await catalog.FindAsync()).Count);
        await ui.Dialogs.Find("[data-dialog-cancel]").ClickAsync(new MouseEventArgs());

        await RegistryUi.Row(page, "Padaria São Exemplo").QuerySelector("[data-action=merge]")!.ClickAsync(new MouseEventArgs());
        ui.Dialogs.WaitForAssertion(() => Assert.Contains("Padaria Nova", ui.Dialogs.Find("#merge-target").TextContent, StringComparison.Ordinal));
        Assert.Equal("Padaria São Exemplo", ui.Dialogs.Find("[data-merge-source]").TextContent);
        Assert.DoesNotContain("Padaria São Exemplo", ui.Dialogs.Find("#merge-target").TextContent, StringComparison.Ordinal);
        Assert.True(ui.Dialogs.Find("[data-confirm-ok]").HasAttribute("disabled"));
        await ui.Dialogs.Find("#merge-target").ChangeAsync(target.ExternalId!.Value.ToString());
        Assert.Equal(2, (await catalog.FindAsync()).Count);
        await ui.Dialogs.Find("[data-confirm-ok]").ClickAsync(new MouseEventArgs());

        Assert.Equal(target.ExternalId, Assert.Single(await catalog.FindAsync()).ExternalId);
        Assert.DoesNotContain(await catalog.FindAsync(activeOnly: false), x => x.ExternalId == original.ExternalId);
        page.WaitForAssertion(() => Assert.Single(RegistryUi.Rows(page)));
    }

    [Fact]
    public async Task TheSearchFiltersAndDeactivationAsksForConfirmation()
    {
        await using var ui = await RegistryUi.CreateAsync();
        var catalog = ui.Context.Services.GetRequiredService<IMerchantCatalog>();
        await catalog.SaveAsync(null, "Padaria Exemplo", null);
        await catalog.SaveAsync(null, "Mercado Exemplo", null);
        var page = ui.Context.Render<Merchants>();
        page.WaitForAssertion(() => Assert.Equal(2, RegistryUi.Rows(page).Count));

        await page.Find("#registry-search").InputAsync("Padaria");
        page.WaitForAssertion(() => Assert.Single(RegistryUi.Rows(page)));

        RegistryUi.Click(RegistryUi.Rows(page)[0].QuerySelector("[data-action=delete]")!);
        ui.WaitForConfirmation();
        Assert.Contains("preserva os lançamentos", ui.Dialogs.Find(".confirm-message").TextContent, StringComparison.Ordinal);
        await ui.Dialogs.Find("[data-confirm-ok]").ClickAsync(new MouseEventArgs());

        page.WaitForAssertion(() => Assert.Contains("Desativada", RegistryUi.Rows(page)[0].TextContent, StringComparison.Ordinal));
        Assert.Single(await catalog.FindAsync());
    }

    [Fact]
    public async Task TheDefaultSubcategoryListIsGroupedByKindAndShowsTheKind()
    {
        await using var ui = await RegistryUi.CreateAsync();
        var classifications = ui.Context.Services.GetRequiredService<IClassificationCatalog>();
        var expenseRaise = await AddSubcategoryAsync(classifications, "Reajuste", CategoryKind.Expense, "Reajuste");
        await AddSubcategoryAsync(classifications, "Casa", CategoryKind.Expense, "Aluguel");
        var incomeRaise = await AddSubcategoryAsync(classifications, "Reajuste", CategoryKind.Income, "Reajuste");
        await AddSubcategoryAsync(classifications, "Salário", CategoryKind.Income, "Mensal");
        var page = ui.Context.Render<Merchants>();

        await page.WaitForElement("[data-registry-new]").ClickAsync(new MouseEventArgs());
        ui.Dialogs.WaitForAssertion(() => Assert.Equal(2, ui.Dialogs.FindAll("#merchant-subcategory optgroup").Count));
        var select = ui.Dialogs.Find("#merchant-subcategory");

        var first = select.Children[0];
        Assert.Equal("OPTION", first.TagName);
        Assert.Equal("Sem padrão", first.TextContent);
        var groups = select.QuerySelectorAll("optgroup");
        Assert.Equal(["Despesas", "Receitas"], groups.Select(x => x.GetAttribute("label")));
        Assert.Equal(["Casa › Aluguel · Despesa", "Reajuste › Reajuste · Despesa"], groups[0].QuerySelectorAll("option").Select(x => x.TextContent));
        Assert.Equal(["Reajuste › Reajuste · Receita", "Salário › Mensal · Receita"], groups[1].QuerySelectorAll("option").Select(x => x.TextContent));
        Assert.Equal(["Reajuste › Reajuste", "Salário › Mensal"], groups[1].QuerySelectorAll("option").Select(x => x.GetAttribute("data-list-label")));
        Assert.Equal(expenseRaise.ToString(), groups[0].QuerySelector("[data-list-label='Reajuste › Reajuste']")!.GetAttribute("value"));
        Assert.Equal(incomeRaise.ToString(), groups[1].QuerySelector("[data-list-label='Reajuste › Reajuste']")!.GetAttribute("value"));

        await ui.Dialogs.Find("#merchant-name").InputAsync("Empresa Exemplo");
        await ui.Dialogs.Find("#merchant-subcategory").ChangeAsync(incomeRaise.ToString());
        await ui.Dialogs.Find("#merchant-form").SubmitAsync(EventArgs.Empty);

        var merchant = Assert.Single(await ui.Context.Services.GetRequiredService<IMerchantCatalog>().FindAsync());
        Assert.Equal(incomeRaise, merchant.DefaultSubcategoryExternalId);
        page.WaitForAssertion(() => Assert.Contains("Reajuste › Reajuste · Receita", RegistryUi.Row(page, "Empresa Exemplo").TextContent, StringComparison.Ordinal));
    }

    [Fact]
    public async Task ATransferSubcategoryGetsItsOwnGroupAndADeactivatedDefaultStaysSelected()
    {
        await using var ui = await RegistryUi.CreateAsync();
        var classifications = ui.Context.Services.GetRequiredService<IClassificationCatalog>();
        await AddSubcategoryAsync(classifications, "Mercado", CategoryKind.Expense, "Feira");
        await AddSubcategoryAsync(classifications, "Movimentação", CategoryKind.Transfer, "Resgate");
        var oldDefault = await AddSubcategoryAsync(classifications, "Prêmios", CategoryKind.Income, "Sorteio");
        await AddSubcategoryAsync(classifications, "Prêmios", CategoryKind.Income, "Bônus");
        await ui.Context.Services.GetRequiredService<IMerchantCatalog>().SaveAsync(null, "Loja Exemplo", oldDefault);
        Assert.True((await classifications.DeactivateAsync(oldDefault, subcategory: true)).Succeeded);
        var page = ui.Context.Render<Merchants>();

        page.WaitForAssertion(() => Assert.Contains("Prêmios › Sorteio · Receita", RegistryUi.Row(page, "Loja Exemplo").TextContent, StringComparison.Ordinal));
        await RegistryUi.Row(page, "Loja Exemplo").QuerySelector("[data-action=edit]")!.ClickAsync(new MouseEventArgs());
        ui.Dialogs.WaitForAssertion(() => Assert.Equal(3, ui.Dialogs.FindAll("#merchant-subcategory optgroup").Count));
        var select = ui.Dialogs.Find("#merchant-subcategory");

        var groups = select.QuerySelectorAll("optgroup");
        Assert.Equal(["Despesas", "Receitas", "Transferências"], groups.Select(x => x.GetAttribute("label")));
        Assert.Equal(["Prêmios › Bônus · Receita", "Prêmios › Sorteio · Receita"], groups[1].QuerySelectorAll("option").Select(x => x.TextContent));
        Assert.Equal(["Movimentação › Resgate · Transferência"], groups[2].QuerySelectorAll("option").Select(x => x.TextContent));
        Assert.Equal(oldDefault.ToString(), select.GetAttribute("value"));
    }

    private static async Task<Guid> AddSubcategoryAsync(IClassificationCatalog classifications, string category, CategoryKind kind, string subcategory)
    {
        var categories = await classifications.GetCategoriesAsync(activeOnly: false);
        var categoryId = categories.FirstOrDefault(x => x.Name == category && x.Kind == kind)?.ExternalId
            ?? (await classifications.SaveCategoryAsync(null, category, kind)).ExternalId!.Value;
        return (await classifications.SaveSubcategoryAsync(null, categoryId, subcategory)).ExternalId!.Value;
    }

    [Fact]
    public async Task AnEmptyRegistryGuidesToCreateTheFirst()
    {
        await using var ui = await RegistryUi.CreateAsync();

        var page = ui.Context.Render<Merchants>();

        page.WaitForAssertion(() => Assert.Contains("Cadastre a primeira", page.Find(".empty-state").TextContent, StringComparison.Ordinal));
    }
}

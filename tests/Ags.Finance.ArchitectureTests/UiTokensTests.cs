using System.Text.RegularExpressions;

namespace Ags.Finance.ArchitectureTests;

/// <summary>
/// As cores da interface vêm dos tokens (variáveis CSS) de docs/architecture/ui-design.md.
/// Só o arquivo de tokens pode ter valores literais de cor.
/// </summary>
public sealed partial class UiTokensTests
{
    private const string TokensFile = "tokens.css";
    private const string OnAccent = "#FFFFFF";

    [Fact]
    public void OnlyTheTokensFileDeclaresLiteralColors()
    {
        var webRoot = Path.Combine(ProjectFiles.FindRepositoryRoot(), "src", "Ags.Finance.Web");

        var violations = UiSourceFiles(webRoot)
            .Where(file => !string.Equals(Path.GetFileName(file), TokensFile, StringComparison.OrdinalIgnoreCase))
            .SelectMany(file => LiteralColorRegex().Matches(File.ReadAllText(file))
                .Select(match => $"{Path.GetRelativePath(webRoot, file)}: {match.Value}"))
            .ToList();

        Assert.True(
            violations.Count == 0,
            $"Use as variáveis de tokens em vez de cores literais: {string.Join("; ", violations)}");
    }

    [Fact]
    public void TheTokensFileDefinesEveryPaletteColorWithTheDocumentedDarkValue()
    {
        var palette = Palette();

        string[] dark =
        [
            "--color-background: #0E0E11",
            "--color-sidebar: #15151A",
            "--color-card: #1C1B22",
            "--color-surface: #222128",
            "--color-surface-raised: #28272F",
            "--color-border: #34333D",
            "--color-border-strong: #8F8C9A",
            "--color-text-primary: #EAE8EF",
            "--color-text-secondary: #B7B3C1",
            "--color-accent: #CBB2FF",
            "--color-accent-hover: #E0CCFF",
            "--color-accent-solid: #7748DF",
            "--color-accent-solid-hover: #8051EA",
            "--color-primary-container: #35264E",
            "--color-on-primary-container: #F0E5FF",
            "--color-secondary-container: #34274D",
            "--color-on-secondary-container: #EADFFF",
            "--color-inverse-surface: #EAE8EF",
            "--color-inverse-on-surface: #1C1B20",
            "--color-income: #91D5A7",
            "--color-expense: #F2A8A3",
            "--color-warning: #E8C477",
            "--color-info: #A4C7FF",
            "--color-bank-itau: #FB923C",
            "--color-bank-nubank: #A78BFA",
            "--color-bank-bradesco: #F87171",
        ];

        Assert.All(dark, expected =>
        {
            var parts = expected.Split(": ");
            Assert.True(palette.TryGetValue(parts[0], out var colors), $"Token ausente: {parts[0]}");
            Assert.Equal(parts[1], colors.Dark, ignoreCase: true);
        });
    }

    [Fact]
    public void EveryTextColorMeetsWcagAaContrastInBothThemes()
    {
        var palette = Palette();
        string[] surfaces = ["--color-background", "--color-sidebar", "--color-card", "--color-surface", "--color-surface-raised"];
        string[] text =
        [
            "--color-text-primary", "--color-text-secondary", "--color-accent", "--color-accent-hover", "--color-income",
            "--color-expense", "--color-warning", "--color-info", "--color-secondary", "--color-tertiary", "--color-bank-itau", "--color-bank-nubank", "--color-bank-bradesco",
        ];

        text = [.. text, .. palette.Keys.Where(x => x.StartsWith("--color-cat-", StringComparison.Ordinal))];

        var failures = new List<string>();
        Assert.Contains($"--color-on-accent: {OnAccent};", ReadTokens(), StringComparison.Ordinal);
        foreach (var theme in new[] { "light", "dark" })
        {
            string Pick(string token) => theme == "light" ? palette[token].Light : palette[token].Dark;

            foreach (var foreground in text)
            {
                foreach (var surface in surfaces)
                {
                    Check(failures, theme, foreground, surface, Pick(foreground), Pick(surface));
                }
            }

            // Rótulo do botão principal: branco sobre o roxo sólido (e sobre o roxo do hover).
            Check(failures, theme, OnAccent, "--color-accent-solid", OnAccent, Pick("--color-accent-solid"));
            Check(failures, theme, OnAccent, "--color-accent-solid-hover", OnAccent, Pick("--color-accent-solid-hover"));

            // Containers tonais e superfície inversa do Material Design 3 (#171).
            Check(failures, theme, "--color-on-primary-container", "--color-primary-container", Pick("--color-on-primary-container"), Pick("--color-primary-container"));
            Check(failures, theme, "--color-income", "--color-primary-container", Pick("--color-income"), Pick("--color-primary-container"));
            Check(failures, theme, "--color-expense", "--color-primary-container", Pick("--color-expense"), Pick("--color-primary-container"));
            Check(failures, theme, "--color-on-secondary-container", "--color-secondary-container", Pick("--color-on-secondary-container"), Pick("--color-secondary-container"));
            Check(failures, theme, "--color-on-primary", "--color-accent", Pick("--color-on-primary"), Pick("--color-accent"));
            Check(failures, theme, "--color-on-secondary", "--color-secondary", Pick("--color-on-secondary"), Pick("--color-secondary"));
            Check(failures, theme, "--color-on-tertiary", "--color-tertiary", Pick("--color-on-tertiary"), Pick("--color-tertiary"));
            Check(failures, theme, "--color-on-tertiary-container", "--color-tertiary-container", Pick("--color-on-tertiary-container"), Pick("--color-tertiary-container"));
            Check(failures, theme, "--color-on-error-container", "--color-error-container", Pick("--color-on-error-container"), Pick("--color-error-container"));
            Check(failures, theme, "--color-inverse-on-surface", "--color-inverse-surface", Pick("--color-inverse-on-surface"), Pick("--color-inverse-surface"));
        }

        Assert.True(failures.Count == 0, "Contraste abaixo de 4,5:1: " + string.Join("; ", failures));
    }

    [Fact]
    public void BothThemesAreDifferentAndEveryTokenHasBothSides()
    {
        var palette = Palette();

        Assert.NotEmpty(palette);
        Assert.All(palette, token => Assert.False(string.Equals(token.Value.Light, token.Value.Dark, StringComparison.OrdinalIgnoreCase), token.Key));
    }

    private static void Check(List<string> failures, string theme, string foreground, string background, string foregroundHex, string backgroundHex)
    {
        var ratio = ContrastRatio(foregroundHex, backgroundHex);
        if (ratio < 4.5)
        {
            failures.Add($"{theme}: {foreground} {foregroundHex} sobre {background} {backgroundHex} = {ratio:0.00}");
        }
    }

    private static string ReadTokens() => File.ReadAllText(Path.Combine(
        ProjectFiles.FindRepositoryRoot(), "src", "Ags.Finance.Web", "wwwroot", "css", TokensFile));

    private static Dictionary<string, (string Light, string Dark)> Palette()
    {
        var tokens = ReadTokens();
        return PaletteRegex().Matches(tokens).ToDictionary(match => match.Groups["name"].Value, match => (match.Groups["light"].Value, match.Groups["dark"].Value));
    }

    private static double ContrastRatio(string first, string second)
    {
        var a = Luminance(first);
        var b = Luminance(second);
        var (lighter, darker) = a > b ? (a, b) : (b, a);
        return (lighter + 0.05) / (darker + 0.05);
    }

    private static double Luminance(string hex)
    {
        double Channel(int offset)
        {
            var value = int.Parse(hex.AsSpan(1 + offset, 2), System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture) / 255.0;
            return value <= 0.03928 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
        }

        return (0.2126 * Channel(0)) + (0.7152 * Channel(2)) + (0.0722 * Channel(4));
    }

    [GeneratedRegex(@"(?<name>--color-[a-z-]+):\s*light-dark\((?<light>#[0-9A-Fa-f]{6}),\s*(?<dark>#[0-9A-Fa-f]{6})\)")]
    private static partial Regex PaletteRegex();
    private static IEnumerable<string> UiSourceFiles(string webRoot)
    {
        var directories = new[] { Path.Combine(webRoot, "Components"), Path.Combine(webRoot, "wwwroot") };
        return directories
            .Where(Directory.Exists)
            .SelectMany(directory => Directory.EnumerateFiles(directory, "*.*", SearchOption.AllDirectories))
            .Where(file => file.EndsWith(".razor", StringComparison.OrdinalIgnoreCase)
                || file.EndsWith(".css", StringComparison.OrdinalIgnoreCase)
                || file.EndsWith(".js", StringComparison.OrdinalIgnoreCase));
    }

    [GeneratedRegex(@"(?<![\w&/])#(?:[0-9a-fA-F]{8}|[0-9a-fA-F]{6}|[0-9a-fA-F]{3,4})\b|\b(?:rgb|rgba|hsl|hsla|oklch|oklab|hwb)\(", RegexOptions.IgnoreCase)]
    private static partial Regex LiteralColorRegex();
}

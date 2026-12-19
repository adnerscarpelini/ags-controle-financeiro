using MudBlazor;

namespace Ags.Finance.Web.Components.Layout;

/// <summary>
/// Tema Google Material Design 3 do MudBlazor (#171). Repete os valores de wwwroot/css/tokens.css porque a biblioteca
/// calcula variações a partir da cor e não aceita var(); tokens.css continua a fonte de verdade, e AppThemeTests falha se os dois divergirem.
/// </summary>
internal static class AppTheme
{
    public static MudTheme Instance { get; } = new()
    {
        PaletteDark = new PaletteDark
        {
            Primary = "#CFBCFF",
            PrimaryDarken = "#DECFFF",
            PrimaryLighten = "#DECFFF",
            PrimaryContrastText = "#100F15",
            Secondary = "#3B3548",
            SecondaryContrastText = "#E8DEF8",
            Success = "#5EE09B",
            SuccessContrastText = "#100F15",
            Info = "#82B8FF",
            InfoContrastText = "#100F15",
            Warning = "#F7BE52",
            WarningContrastText = "#100F15",
            Error = "#FF897D",
            ErrorContrastText = "#100F15",
            Background = "#100F15",
            BackgroundGray = "#23212D",
            Surface = "#1E1C27",
            DrawerBackground = "#15141C",
            DrawerText = "#E6E1EC",
            DrawerIcon = "#ACA7B8",
            AppbarBackground = "#15141C",
            AppbarText = "#E6E1EC",
            TextPrimary = "#E6E1EC",
            TextSecondary = "#ACA7B8",
            TextDisabled = "#ACA7B8",
            ActionDefault = "#ACA7B8",
            ActionDisabled = "#ACA7B8",
            ActionDisabledBackground = "#23212D",
            LinesDefault = "#2C2938",
            LinesInputs = "#8E8A99",
            TableLines = "#2C2938",
            TableStriped = "#23212D",
            TableHover = "#23212D",
            Divider = "#2C2938",
            DividerLight = "#2C2938",
            Skeleton = "#23212D",
            GrayLight = "#2C2938",
            GrayLighter = "#23212D",
        },
        PaletteLight = new PaletteLight
        {
            Primary = "#6242E8",
            PrimaryDarken = "#5232D6",
            PrimaryLighten = "#5232D6",
            PrimaryContrastText = "#FFFFFF",
            Secondary = "#E8DEF8",
            SecondaryContrastText = "#1D192B",
            Success = "#0E6E3A",
            SuccessContrastText = "#FFFFFF",
            Info = "#175CD3",
            InfoContrastText = "#FFFFFF",
            Warning = "#7A4F00",
            WarningContrastText = "#FFFFFF",
            Error = "#B3261E",
            ErrorContrastText = "#FFFFFF",
            Background = "#FCF8FF",
            BackgroundGray = "#F3F0F8",
            Surface = "#F5F2FA",
            DrawerBackground = "#F8F5FC",
            DrawerText = "#1C1B20",
            DrawerIcon = "#49454F",
            AppbarBackground = "#F8F5FC",
            AppbarText = "#1C1B20",
            TextPrimary = "#1C1B20",
            TextSecondary = "#49454F",
            TextDisabled = "#49454F",
            ActionDefault = "#49454F",
            ActionDisabled = "#49454F",
            ActionDisabledBackground = "#F3F0F8",
            LinesDefault = "#E3DFEC",
            LinesInputs = "#79747E",
            TableLines = "#E3DFEC",
            TableStriped = "#F3F0F8",
            TableHover = "#F3F0F8",
            Divider = "#E3DFEC",
            DividerLight = "#E3DFEC",
            Skeleton = "#F3F0F8",
            GrayLight = "#E3DFEC",
            GrayLighter = "#F3F0F8",
        },
        LayoutProperties = new LayoutProperties
        {
            DefaultBorderRadius = "12px",
            DrawerWidthLeft = "256px",
            DrawerMiniWidthLeft = "80px",
        },
        Typography = new Typography
        {
            Default = new DefaultTypography
            {
                FontFamily = ["Roboto Flex", "Roboto", "system-ui", "-apple-system", "Segoe UI", "sans-serif"],
                FontSize = ".875rem",
                LetterSpacing = "0",
            },
            Button = new ButtonTypography
            {
                FontSize = ".875rem",
                FontWeight = "500",
                LetterSpacing = ".006em",
                TextTransform = "none",
            },
        },
    };
}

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
            Primary = "#CBB2FF",
            PrimaryDarken = "#E0CCFF",
            PrimaryLighten = "#E0CCFF",
            PrimaryContrastText = "#2D174E",
            Secondary = "#34274D",
            SecondaryContrastText = "#EADFFF",
            Tertiary = "#ABC8DC",
            TertiaryContrastText = "#183447",
            Success = "#91D5A7",
            SuccessContrastText = "#0E0E11",
            Info = "#A4C7FF",
            InfoContrastText = "#0E0E11",
            Warning = "#E8C477",
            WarningContrastText = "#0E0E11",
            Error = "#F2A8A3",
            ErrorContrastText = "#0E0E11",
            Background = "#0E0E11",
            BackgroundGray = "#28272F",
            Surface = "#222128",
            DrawerBackground = "#15151A",
            DrawerText = "#EAE8EF",
            DrawerIcon = "#B7B3C1",
            AppbarBackground = "#15151A",
            AppbarText = "#EAE8EF",
            TextPrimary = "#EAE8EF",
            TextSecondary = "#B7B3C1",
            TextDisabled = "#B7B3C1",
            ActionDefault = "#B7B3C1",
            ActionDisabled = "#B7B3C1",
            ActionDisabledBackground = "#28272F",
            LinesDefault = "#34333D",
            LinesInputs = "#8F8C9A",
            TableLines = "#34333D",
            TableStriped = "#28272F",
            TableHover = "#28272F",
            Divider = "#34333D",
            DividerLight = "#34333D",
            Skeleton = "#28272F",
            GrayLight = "#34333D",
            GrayLighter = "#28272F",
        },
        PaletteLight = new PaletteLight
        {
            Primary = "#6242E8",
            PrimaryDarken = "#5232D6",
            PrimaryLighten = "#5232D6",
            PrimaryContrastText = "#FFFFFF",
            Secondary = "#E8DEF8",
            SecondaryContrastText = "#1D192B",
            Tertiary = "#435F77",
            TertiaryContrastText = "#FFFFFF",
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
            DefaultBorderRadius = "8px",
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

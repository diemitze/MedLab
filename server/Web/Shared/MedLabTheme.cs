using MudBlazor;

namespace MedLab.Web.Shared;

public static class MedLabTheme
{
    public static readonly MudTheme Theme = new()
    {
        PaletteDark = new PaletteDark
        {
            Primary = "#2EC4B6",
            Secondary = "#E5484D",
            Tertiary = "#7C8CFF",

            Background = "#0D1013",
            BackgroundGray = "#11161A",
            Surface = "#151A1F",
            AppbarBackground = "#0D1013",
            AppbarText = "#E6EAEE",
            DrawerBackground = "#11161A",
            DrawerText = "#E6EAEE",

            TextPrimary = "#E6EAEE",
            TextSecondary = "#B9C3CD",
            TextDisabled = "#7E8B97",
            ActionDefault = "#93A0AC",
            Divider = "#232B33",
            DividerLight = "#1B2229",
            LinesDefault = "#232B33",
            LinesInputs = "#33404A",
            TableLines = "#1B2229",
            TableHover = "#1B2128",

            Success = "#4CC38A",
            Warning = "#F5A524",
            Error = "#E5484D",
            Info = "#5B9DFF",
        },

        LayoutProperties = new LayoutProperties
        {
            DefaultBorderRadius = "8px",
        },
    };
}

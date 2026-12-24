namespace SleekMail;

public partial class App
{
    /// <summary>Calmer, higher-contrast colours (more air between panels) plus the colour profiles Zacht / Standaard / Diep.</summary>
    private static void TweakPalette(AppSettings s, bool dark)
    {
        if (s.HighContrast) return;
        bool glass = s.GlassStyle != "Uit";
        string profile = s.ColorProfile ?? "Standaard";

        if (!glass)
        {
            if (dark)
            {
                Put("Bg", "#D90F1013"); Put("Side", "#40000000"); Put("Panel", "#C41A1B20"); Put("Field", "#2AFFFFFF");
                Put("Fg", "#F4F4F8"); Put("Muted", "#9C9CA8"); Put("Line", "#26FFFFFF");
                Put("Chip", "#22FFFFFF"); Put("ChipHover", "#36FFFFFF"); Put("Soft", "#16FFFFFF"); Put("SoftHover", "#28FFFFFF");
                Put("Menu", "#F4202226"); Put("Overlay", "#EB1D1E23");
                if (profile == "Zacht") { Put("Panel", "#B3202228"); Put("Line", "#1AFFFFFF"); Put("Muted", "#A6A6B2"); }
                else if (profile == "Diep") { Put("Bg", "#F2000000"); Put("Side", "#59000000"); Put("Panel", "#E6101114"); Put("Line", "#2EFFFFFF"); Put("Fg", "#FFFFFFFF"); }
            }
            else
            {
                Put("Bg", "#E8F3F3F6"); Put("Side", "#99E6E7EC"); Put("Panel", "#EBFFFFFF"); Put("Field", "#14000000");
                Put("Fg", "#1B1B1F"); Put("Muted", "#5C5C66"); Put("Line", "#20000000");
                Put("Chip", "#10000000"); Put("ChipHover", "#1E000000"); Put("Soft", "#0C000000"); Put("SoftHover", "#18000000");
                Put("Menu", "#FCFFFFFF"); Put("Overlay", "#F7FFFFFF");
                if (profile == "Zacht") { Put("Panel", "#D9FFFFFF"); Put("Line", "#16000000"); Put("Muted", "#6A6A74"); }
                else if (profile == "Diep") { Put("Bg", "#F2FFFFFF"); Put("Side", "#B3E8E8EE"); Put("Panel", "#FFFFFFFF"); Put("Line", "#2A000000"); Put("Fg", "#101012"); }
            }
        }

        // with the moving background on, panels get a little more transparent so the picture shows through
        if (Experimental.On("app.movingBackground"))
        {
            if (dark) { Put("Panel", "#A61A1B20"); Put("Side", "#4D000000"); Put("Line", "#1AFFFFFF"); }
            else { Put("Panel", "#B3FFFFFF"); Put("Side", "#66FFFFFF"); Put("Line", "#16000000"); }
        }
    }
}

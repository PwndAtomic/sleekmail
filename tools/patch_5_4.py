import os, sys

root = sys.argv[1] if len(sys.argv) > 1 else "."


def P(rel):
    return os.path.join(root, rel.replace("/", os.sep))


def read(rel):
    with open(P(rel), encoding="utf-8", newline="") as f:
        return f.read().replace("\r\n", "\n")


def write(rel, text):
    with open(P(rel), "w", encoding="utf-8", newline="") as f:
        f.write(text)


def rep(rel, old, new, count=1):
    t = read(rel)
    if old not in t:
        sys.exit("niet gevonden in %s: %r" % (rel, old[:70]))
    write(rel, t.replace(old, new, count))


# ---- verbindingen met de nieuwe bestanden
rep("SettingsWindow.cs", "public class SettingsWindow : Window", "public partial class SettingsWindow : Window")
rep("SettingsWindow.cs", '        AddPage("Meldingen en achtergrond"', '        AddPage("Bewegende achtergrond", BgGlyph, "Algemeen", BuildBackgroundPage);\n        AddPage("Meldingen en achtergrond"')
rep("SettingsWindow.cs", '            TextField("Eigen accentkleur (#RRGGBB)", s.AccentColor, v =>', '            Chips("Kleurprofiel", new[] { ("Standaard", "Standaard"), ("Zacht", "Zacht"), ("Diep", "Diep") }, s.ColorProfile, v => { s.ColorProfile = v; Db.Save(); App.ApplyThemeResources(s); App.RefreshWindows(); }),\n            TextField("Eigen accentkleur (#RRGGBB)", s.AccentColor, v =>')
rep("App.xaml.cs", "        if (!UI.UseBackdrop(s)) UI.SolidifyBackgrounds();", "        TweakPalette(s, dark);\n        if (!UI.UseBackdrop(s)) UI.SolidifyBackgrounds();")
rep("MainWindow.Extras.cs", "        InitMailExtras();", "        InitMailExtras();\n        InitBackground();")
rep("Models.cs", "    public bool GroupByDate { get; set; } = true;", '''    public bool GroupByDate { get; set; } = true;
    public string ColorProfile { get; set; } = "Standaard";
    public string BgSource { get; set; } = "bing";
    public string BgQuality { get; set; } = "4k";
    public string BgFolder { get; set; } = "";
    public string BgUrls { get; set; } = "";
    public string BgNasaKey { get; set; } = "";
    public string BgMotionStyle { get; set; } = "kenburns";
    public double BgMotion { get; set; } = 1.0;
    public double BgInterval { get; set; } = 90;
    public double BgFade { get; set; } = 3;
    public bool BgShuffle { get; set; } = true;
    public double BgBlur { get; set; } = 6;
    public double BgDim { get; set; } = 0.35;
    public double BgOpacity { get; set; } = 1.0;
    public string BgTint { get; set; } = "auto";''')
rep("Experimental.cs", '        new("app.smoothScroll"', '        new("app.movingBackground", "Algemeen", "Bewegende achtergrond", "Rustige bewegende foto\'s achter de app, met zachte vervaging. Alle opties staan onder Instellingen > Bewegende achtergrond.", false),\n        new("app.smoothScroll"')

# ---- minder druk: meer ruimte in de hele interface
rep("MainWindow.xaml", 'Margin="12,10,12,8"', 'Margin="18,14,18,12"')
rep("MainWindow.xaml", 'Padding="9,6,9,6"', 'Padding="12,8,12,8"', 60)
rep("MainWindow.xaml", 'CornerRadius="13" Padding="2" Margin="0,0,8,0"', 'CornerRadius="14" Padding="3" Margin="0,0,14,0"', 20)
rep("MainWindow.xaml", '<ColumnDefinition Width="6" />', '<ColumnDefinition Width="10" />', 2)
rep("MainWindow.xaml", 'Margin="10,10,10,4"', 'Margin="14,14,14,8"', 2)
rep("MainWindow.xaml", 'Padding="6,2,6,6"', 'Padding="10,4,10,10"')
rep("MainWindow.xaml", 'Height="28" Padding="30,0,8,0"', 'Height="34" Padding="38,0,10,0"')
rep("MainWindow.xaml", 'Margin="10,0,0,0" VerticalAlignment="Center" HorizontalAlignment="Left"', 'Margin="14,0,0,0" VerticalAlignment="Center" HorizontalAlignment="Left"')
rep("MainWindow.xaml", 'Margin="8,2,8,2"', 'Margin="12,4,12,6"')
rep("MainWindow.xaml", 'Margin="16,0,14,2"', 'Margin="18,0,16,6"')
rep("MainWindow.xaml", '<Setter Property="Margin" Value="6,1,6,1" />', '<Setter Property="Margin" Value="8,2,8,2" />')
rep("MainWindow.xaml", 'Margin="0,2,11,0"', 'Margin="0,2,14,0"')
rep("MainWindow.xaml", '<TextBlock Text="{Binding Subject}" TextTrimming="CharacterEllipsis" Margin="0,2,0,0">', '<TextBlock Text="{Binding Subject}" TextTrimming="CharacterEllipsis" Margin="0,4,0,0">')
rep("MainWindow.xaml", '<TextBlock Text="{Binding Preview}" Opacity="0.58" FontSize="11.5" TextTrimming="CharacterEllipsis" Margin="0,2,0,0" />', '<TextBlock Text="{Binding Preview}" Opacity="0.64" FontSize="12" TextTrimming="CharacterEllipsis" Margin="0,3,0,0" />')
rep("MainWindow.xaml", 'Padding="22,6,22,14"', 'Padding="30,12,30,20"')
rep("MainWindow.xaml", 'FontSize="21" FontWeight="SemiBold" TextWrapping="Wrap" Margin="0,0,0,12"', 'FontSize="23" FontWeight="SemiBold" TextWrapping="Wrap" Margin="0,0,0,18"')
rep("MainWindow.xaml", '<WrapPanel x:Name="AttachmentChips" Margin="0,10,0,0" />', '<WrapPanel x:Name="AttachmentChips" Margin="0,14,0,0" />')
rep("App.xaml", '<Thickness x:Key="RowPad">10,8,10,8</Thickness>', '<Thickness x:Key="RowPad">12,10,12,10</Thickness>')
rep("MainWindow.xaml.cs", '"Compact" => new Thickness(10, 4, 10, 4),\n            "Ruim" => new Thickness(10, 12, 10, 12),\n            _ => new Thickness(10, 8, 10, 8)', '"Compact" => new Thickness(12, 6, 12, 6),\n            "Ruim" => new Thickness(12, 16, 12, 16),\n            _ => new Thickness(12, 10, 12, 10)')
rep("MainWindow.xaml.cs", "padding:22px 28px", "padding:30px 40px", 5)
rep("MainWindow.xaml.cs", "line-height:1.65", "line-height:1.72", 5)
rep("MainWindow.xaml.cs", "max-width:820px", "max-width:860px", 5)

# ---- instellingenvenster: ruimer
rep("SettingsWindow.cs", "Padding = new Thickness(14),\n            Margin = new Thickness(0, 0, 8, 12),", "Padding = new Thickness(20),\n            Margin = new Thickness(0, 0, 12, 18),")
rep("SettingsWindow.cs", "CornerRadius = new CornerRadius(14), Padding = new Thickness(14), Margin = new Thickness(0, 0, 8, 12),", "CornerRadius = new CornerRadius(14), Padding = new Thickness(20), Margin = new Thickness(0, 0, 12, 18),")
rep("SettingsWindow.cs", "Margin = new Thickness(0, 4, 10, 4) };", "Margin = new Thickness(0, 7, 14, 7) };")
rep("SettingsWindow.cs", "var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };", "var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 14) };")
rep("SettingsWindow.cs", "var sp = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };", "var sp = new StackPanel { Margin = new Thickness(0, 0, 0, 14) };")
rep("SettingsWindow.cs", "var sp = new StackPanel { Margin = new Thickness(0, 0, 0, 6) };", "var sp = new StackPanel { Margin = new Thickness(0, 0, 0, 14) };")
rep("SettingsWindow.cs", "Margin = new Thickness(0, 0, 10, 8) };", "Margin = new Thickness(0, 0, 14, 14) };")
rep("SettingsWindow.cs", "Margin = new Thickness(8, 1, 8, 1),", "Margin = new Thickness(10, 3, 10, 3),")

# ---- vertalingen
rep("Loc.cs", '"Grouper les messages par date")\n    };', '''"Grouper les messages par date"),
        ["Bewegende achtergrond"] = ("Moving background", "Arrière-plan animé"),
        ["Rustige bewegende foto's achter de app, met zachte vervaging. Alle opties staan onder Instellingen > Bewegende achtergrond."] = ("Calm moving photos behind the app, with a soft blur. All options are under Settings > Moving background.", "Photos animées en douceur derrière l'application, avec un léger flou. Toutes les options sont dans Paramètres > Arrière-plan animé."),
        ["Experimenteel: een rustige, bewegende foto achter de hele app, met zachte vervaging en dimming. De foto's komen van openbare bronnen en worden op je eigen computer bewaard."] = ("Experimental: a calm, moving photo behind the whole app, with a soft blur and dimming. The photos come from public sources and are stored on your own computer.", "Expérimental : une photo animée en douceur derrière toute l'application, avec flou léger et assombrissement. Les photos viennent de sources publiques et sont stockées sur votre ordinateur."),
        ["Bewegende achtergrond inschakelen"] = ("Turn on moving background", "Activer l'arrière-plan animé"),
        ["Bron en kwaliteit"] = ("Source and quality", "Source et qualité"),
        ["Bron"] = ("Source", "Source"),
        ["Bing – foto van de dag"] = ("Bing – photo of the day", "Bing – photo du jour"),
        ["Natuur (Picsum / Unsplash)"] = ("Nature (Picsum / Unsplash)", "Nature (Picsum / Unsplash)"),
        ["NASA – ruimtefoto's"] = ("NASA – space photos", "NASA – photos de l'espace"),
        ["Wikimedia – uitgelichte foto's"] = ("Wikimedia – featured pictures", "Wikimedia – images de qualité"),
        ["Eigen map"] = ("Own folder", "Dossier personnel"),
        ["Eigen URL's"] = ("Own URLs", "URL personnelles"),
        ["Kwaliteit"] = ("Quality", "Qualité"),
        ["4K (3840 px)"] = ("4K (3840 px)", "4K (3840 px)"),
        ["Full HD (1920 px)"] = ("Full HD (1920 px)", "Full HD (1920 px)"),
        ["Eigen map (voor 'Eigen map')"] = ("Own folder (for 'Own folder')", "Dossier personnel (pour « Dossier personnel »)"),
        ["Eigen URL's, één per regel (voor 'Eigen URL's')"] = ("Own URLs, one per line (for 'Own URLs')", "URL personnelles, une par ligne (pour « URL personnelles »)"),
        ["NASA API-sleutel (leeg = DEMO_KEY)"] = ("NASA API key (empty = DEMO_KEY)", "Clé API NASA (vide = DEMO_KEY)"),
        ["Kies een map met afbeeldingen"] = ("Choose a folder with images", "Choisissez un dossier d'images"),
        ["Nu verversen"] = ("Refresh now", "Actualiser maintenant"),
        ["Volgende afbeelding"] = ("Next image", "Image suivante"),
        ["Achtergrondcache wissen"] = ("Clear background cache", "Vider le cache des arrière-plans"),
        ["Achtergrondcache gewist."] = ("Background cache cleared.", "Cache des arrière-plans vidé."),
        ["Beweging"] = ("Motion", "Mouvement"),
        ["Stijl"] = ("Style", "Style"),
        ["Ken Burns"] = ("Ken Burns", "Ken Burns"),
        ["Rustig inzoomen"] = ("Slow zoom", "Zoom lent"),
        ["Langzaam schuiven"] = ("Slow drift", "Glissement lent"),
        ["Geen beweging"] = ("No motion", "Aucun mouvement"),
        ["Sterkte van de beweging"] = ("Motion strength", "Intensité du mouvement"),
        ["Wisselen elke (seconden)"] = ("Change every (seconds)", "Changer toutes les (secondes)"),
        ["Overgang (seconden)"] = ("Transition (seconds)", "Transition (secondes)"),
        ["Willekeurige volgorde"] = ("Random order", "Ordre aléatoire"),
        ["Uiterlijk van de achtergrond"] = ("Look of the background", "Apparence de l'arrière-plan"),
        ["Vervaging (blur)"] = ("Blur", "Flou"),
        ["Verdonkering / waas"] = ("Dimming / haze", "Assombrissement / voile"),
        ["Kleur van de waas"] = ("Haze colour", "Couleur du voile"),
        ["Automatisch"] = ("Automatic", "Automatique"),
        ["Kleurprofiel"] = ("Colour profile", "Profil de couleurs"),
        ["Standaard"] = ("Default", "Standard"),
        ["Zacht"] = ("Soft", "Doux"),
        ["Diep"] = ("Deep", "Profond"),
        ["Achtergronden ophalen…"] = ("Fetching backgrounds…", "Récupération des arrière-plans…"),
        ["afbeeldingen"] = ("images", "images"),
        ["Geen afbeeldingen gevonden"] = ("No images found", "Aucune image trouvée")
    };''')

# ---- versie
rep("SleekMail.csproj", "<Version>5.3.0</Version>", "<Version>5.4.0</Version>")
rep("Setup/SleekMail.Setup.csproj", "<Version>5.3.0</Version>", "<Version>5.4.0</Version>")
print("patch 5.4 toegepast")

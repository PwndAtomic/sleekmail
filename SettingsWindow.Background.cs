using System.Windows;
using System.Windows.Controls;

namespace SleekMail;

public partial class SettingsWindow
{
    private const string BgGlyph = "\uE91B";

    static SettingsWindow()
    {
        CardGlyphs["Bewegende achtergrond"] = "\uE91B";
        CardGlyphs["Bron en kwaliteit"] = "\uE774";
        CardGlyphs["Beweging"] = "\uE9D9";
        CardGlyphs["Uiterlijk van de achtergrond"] = "\uE790";
    }

    private static FrameworkElement BgMemo(string label, string value, Action<string> set)
    {
        var tb = new TextBox { Text = value, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 64, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        tb.LostFocus += (_, _) => set(tb.Text.Trim());
        return LabeledField(label, tb);
    }

    // --- Bewegende achtergrond (experimenteel)
    private UIElement BuildBackgroundPage()
    {
        var s = Db.Settings;
        var page = new StackPanel();
        var status = new TextBlock { Opacity = 0.7, FontSize = 12, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0), Tag = "noloc" };
        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        void Show() => status.Text = (BackgroundLayer.Instance?.Status ?? "") + "   ·   " + BackgroundLayer.CacheText();
        timer.Tick += (_, _) => Show();
        timer.Start();
        Closed += (_, _) => timer.Stop();
        Show();

        void Reload() { Db.Save(); BackgroundLayer.Instance?.Apply(); Show(); }
        void Touch() => BackgroundLayer.Instance?.Touch();

        page.Children.Add(Card("Bewegende achtergrond",
            Hint("Experimenteel: een rustige, bewegende foto achter de hele app, met zachte vervaging en dimming. De foto's komen van openbare bronnen en worden op je eigen computer bewaard."),
            Toggle("Bewegende achtergrond inschakelen", Experimental.On("app.movingBackground"), v =>
            {
                Experimental.Set("app.movingBackground", v);
                App.ApplyThemeResources(s);
                App.RefreshWindows();
                BackgroundLayer.Instance?.Apply();
                Show();
            }),
            status));

        page.Children.Add(Card("Bron en kwaliteit",
            Chips("Bron", new[]
            {
                ("Bing – foto van de dag", "bing"), ("Natuur (Picsum / Unsplash)", "picsum"), ("NASA – ruimtefoto's", "nasa"),
                ("Wikimedia – uitgelichte foto's", "wiki"), ("Eigen map", "folder"), ("Eigen URL's", "urls")
            }, s.BgSource, v => { s.BgSource = v; Reload(); }),
            Chips("Kwaliteit", new[] { ("4K (3840 px)", "4k"), ("Full HD (1920 px)", "hd") }, s.BgQuality, v => { s.BgQuality = v; Reload(); }),
            TextField("Eigen map (voor 'Eigen map')", s.BgFolder, v => { s.BgFolder = v; Reload(); }),
            BgMemo("Eigen URL's, één per regel (voor 'Eigen URL's')", s.BgUrls ?? "", v => { s.BgUrls = v; Reload(); }),
            TextField("NASA API-sleutel (leeg = DEMO_KEY)", s.BgNasaKey ?? "", v => { s.BgNasaKey = v; Reload(); }),
            ButtonRow(
                ActionBtn("Map kiezen…", false, () =>
                {
                    var d = new Microsoft.Win32.OpenFolderDialog { Title = "Kies een map met afbeeldingen" };
                    if (d.ShowDialog(this) != true) return;
                    s.BgFolder = d.FolderName;
                    s.BgSource = "folder";
                    Reload();
                }),
                ActionBtn("Nu verversen", false, () => { BackgroundLayer.Instance?.Refresh(); Show(); }),
                ActionBtn("Volgende afbeelding", false, () => BackgroundLayer.Instance?.NextNow()),
                ActionBtn("Achtergrondcache wissen", false, () =>
                {
                    BackgroundLayer.ClearCache();
                    BackgroundLayer.Instance?.Refresh();
                    MessageBox.Show("Achtergrondcache gewist.", "SleekMail");
                }))));

        page.Children.Add(Card("Beweging",
            Chips("Stijl", new[] { ("Ken Burns", "kenburns"), ("Rustig inzoomen", "zoom"), ("Langzaam schuiven", "drift"), ("Geen beweging", "none") }, s.BgMotionStyle, v => { s.BgMotionStyle = v; Db.Save(); Touch(); }),
            SliderRow("Sterkte van de beweging", 0, 3, s.BgMotion, v => Math.Round(v * 100) + "%", v => { s.BgMotion = Math.Round(v, 2); Touch(); }),
            SliderRow("Wisselen elke (seconden)", 10, 600, s.BgInterval, v => Math.Round(v) + " s", v => { s.BgInterval = Math.Round(v); Touch(); }),
            SliderRow("Overgang (seconden)", 0.5, 8, s.BgFade, v => v.ToString("0.0") + " s", v => s.BgFade = Math.Round(v, 1)),
            Toggle("Willekeurige volgorde", s.BgShuffle, v => { s.BgShuffle = v; Db.Save(); })));

        page.Children.Add(Card("Uiterlijk van de achtergrond",
            SliderRow("Vervaging (blur)", 0, 30, s.BgBlur, v => Math.Round(v) + " px", v => { s.BgBlur = Math.Round(v); Touch(); }),
            SliderRow("Verdonkering / waas", 0, 0.9, s.BgDim, v => Math.Round(v * 100) + "%", v => { s.BgDim = Math.Round(v, 2); Touch(); }),
            SliderRow("Dekking", 0.1, 1, s.BgOpacity, v => Math.Round(v * 100) + "%", v => { s.BgOpacity = Math.Round(v, 2); Touch(); }),
            Chips("Kleur van de waas", new[]
            {
                ("Automatisch", "auto"), ("Zwart", "#000000"), ("Wit", "#FFFFFF"), ("Blauw", "#0A3A7A"), ("Paars", "#3A1A6A"), ("Groen", "#0F3A2A")
            }, s.BgTint, v => { s.BgTint = v; Db.Save(); Touch(); })));
        return page;
    }
}

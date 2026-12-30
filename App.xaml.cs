using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace SleekMail;

public partial class App : Application
{
    private static Mutex? _mutex;
    private static bool _ownsMutex;

    public static string DataDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SleekMail");
    public static string CrashLogPath => Path.Combine(DataDir, "crash.log");

    protected override void OnStartup(StartupEventArgs e)
    {
        Directory.CreateDirectory(DataDir);
        Environment.SetEnvironmentVariable("WEBVIEW2_USER_DATA_FOLDER", Path.Combine(DataDir, "WebView2"));

        DispatcherUnhandledException += (_, args) =>
        {
            LogCrash("Dispatcher", args.Exception);
            MessageBox.Show("Onverwachte fout:\n" + args.Exception.Message + "\n\nDetails: " + CrashLogPath, "SleekMail", MessageBoxButton.OK, MessageBoxImage.Error);
            args.Handled = true;
        };
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            if (args.ExceptionObject is Exception ex) LogCrash("AppDomain", ex);
        };
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            LogCrash("TaskScheduler", args.Exception);
            args.SetObserved();
        };

        _mutex = new Mutex(true, "SleekMail_SingleInstance_v1", out bool createdNew);
        _ownsMutex = createdNew;
        if (!createdNew)
        {
            MessageBox.Show("SleekMail draait al (kijk in het systeemvak).", "SleekMail", MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown();
            return;
        }

        base.OnStartup(e);


        Db.Load();
        Loc.Init();
        try { Timeline.DesiredFrameRateProperty.OverrideMetadata(typeof(Timeline), new FrameworkPropertyMetadata((int?)(Experimental.On("app.frame120") ? 120 : 60))); } catch { }
        try { System.Runtime.GCSettings.LatencyMode = System.Runtime.GCLatencyMode.SustainedLowLatency; } catch { }
        ScrollBarFx.Register();
        EventManager.RegisterClassHandler(typeof(ScrollViewer), FrameworkElement.LoadedEvent, new RoutedEventHandler((s, _) =>
        {
            if (s is ScrollViewer sv) { try { SmoothScroll.AttachAuto(sv); } catch { } }
        }));
        // crisp rendering on 4K / high-DPI screens: high quality bitmap scaling, ideal text formatting, pixel-snapped layout
        EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent, new RoutedEventHandler((s, _) =>
        {
            if (s is not Window w) return;
            RenderOptions.SetBitmapScalingMode(w, BitmapScalingMode.HighQuality);
            RenderOptions.SetClearTypeHint(w, ClearTypeHint.Enabled);
            TextOptions.SetTextFormattingMode(w, TextFormattingMode.Ideal);
            w.UseLayoutRounding = true;
        }));
        ApplyThemeResources(Db.Settings);
        Microsoft.Win32.SystemEvents.UserPreferenceChanged += (_, ev) =>
        {
            if (ev.Category != Microsoft.Win32.UserPreferenceCategory.General || Db.Settings.Theme != "Systeem") return;
            Dispatcher.BeginInvoke(new Action(() => { ApplyThemeResources(Db.Settings); RefreshWindows(); }));
        };

        if (Db.Settings.ReduceMotion)
        {
            try { Timeline.SpeedRatioProperty.OverrideMetadata(typeof(Timeline), new FrameworkPropertyMetadata(100.0)); } catch { }
        }
        else if (Math.Abs(Db.Settings.AnimSpeed - 1.0) > 0.01)
        {
            try { Timeline.SpeedRatioProperty.OverrideMetadata(typeof(Timeline), new FrameworkPropertyMetadata(Math.Clamp(Db.Settings.AnimSpeed, 0.25, 4.0))); } catch { }
        }
        try { ToolTipService.InitialShowDelayProperty.OverrideMetadata(typeof(FrameworkElement), new FrameworkPropertyMetadata(Math.Clamp(Db.Settings.TooltipDelay, 0, 3000))); } catch { }

        bool hidden = e.Args.Any(a => a.Equals("--background", StringComparison.OrdinalIgnoreCase));
        var main = new MainWindow(hidden);
        MainWindow = main;
        main.Show();
    }

    public static bool IsDark { get; private set; } = true;
    public static bool Glass { get; private set; }
    public static string AccentHex { get; private set; } = "#0A84FF";

    private static readonly Dictionary<string, string> LightAccent = new(StringComparer.OrdinalIgnoreCase)
    {
        ["#0A84FF"] = "#007AFF", ["#5E5CE6"] = "#5856D6", ["#BF5AF2"] = "#AF52DE", ["#FF375F"] = "#FF2D55",
        ["#FF453A"] = "#FF3B30", ["#FF9F0A"] = "#FF9500", ["#30D158"] = "#34C759", ["#64D2FF"] = "#32ADE6",
        ["#98989D"] = "#8E8E93"
    };

    public static bool ResolveDark(AppSettings s)
    {
        if (s.HighContrast) return true;
        if (s.Theme == "Donker") return true;
        if (s.Theme == "Licht") return false;
        try
        {
            using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            if (k?.GetValue("AppsUseLightTheme") is int v) return v == 0;
        }
        catch { }
        return true;
    }

    /// <summary>Specular rim light of "liquid glass": a bright edge top-left that fades out and returns softly bottom-right.</summary>
    private static LinearGradientBrush GlassRim(bool dark, bool clear)
    {
        var b = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
        if (dark)
        {
            b.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(clear ? 170 : 140), 255, 255, 255), 0));
            b.GradientStops.Add(new GradientStop(Color.FromArgb(24, 255, 255, 255), 0.45));
            b.GradientStops.Add(new GradientStop(Color.FromArgb(80, 255, 255, 255), 1));
        }
        else
        {
            b.GradientStops.Add(new GradientStop(Color.FromArgb(235, 255, 255, 255), 0));
            b.GradientStops.Add(new GradientStop(Color.FromArgb(26, 0, 0, 0), 0.5));
            b.GradientStops.Add(new GradientStop(Color.FromArgb(190, 255, 255, 255), 1));
        }
        b.Freeze();
        return b;
    }

    private static void Put(string key, string hex) =>
        Current.Resources[key] = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));

    public static void ApplyThemeResources(AppSettings s)
    {
        bool dark = ResolveDark(s);
        IsDark = dark;

        string accent = s.AccentColor;
        if (!dark && LightAccent.TryGetValue(accent, out var la)) accent = la;
        try { ColorConverter.ConvertFromString(accent); } catch { accent = dark ? "#0A84FF" : "#007AFF"; }
        Put("Accent", accent);
        AccentHex = accent.Length == 9 ? "#" + accent.Substring(3) : accent;

        if (dark)
        {
            Put("Bg", "#B3121214"); Put("Side", "#55000000"); Put("Panel", "#8C1C1C1F"); Put("Field", "#26FFFFFF");
            Put("Fg", "#F2F2F7"); Put("Muted", "#A1A1AA"); Put("Line", "#1CFFFFFF");
            Put("Tint", "#FFFFFF"); Put("Chip", "#1FFFFFFF"); Put("ChipHover", "#33FFFFFF"); Put("Soft", "#14FFFFFF");
            Put("SoftHover", "#26FFFFFF"); Put("Menu", "#F2262629"); Put("Track", "#40FFFFFF"); Put("Overlay", "#E61C1C1F");
            Put("StrokeBase", "#FF1C1C1F");
            Put("Danger", "#FF453A"); Put("Warn", "#FF9F0A"); Put("Success", "#30D158");
        }
        else
        {
            Put("Bg", "#CCF5F5F7"); Put("Side", "#80E3E3E8"); Put("Panel", "#B8FFFFFF"); Put("Field", "#12000000");
            Put("Fg", "#1D1D1F"); Put("Muted", "#6E6E73"); Put("Line", "#16000000");
            Put("Tint", "#000000"); Put("Chip", "#0F000000"); Put("ChipHover", "#1C000000"); Put("Soft", "#0B000000");
            Put("SoftHover", "#16000000"); Put("Menu", "#FAFFFFFF"); Put("Track", "#33000000"); Put("Overlay", "#F5FFFFFF");
            Put("StrokeBase", "#FFFFFFFF");
            Put("Danger", "#FF3B30"); Put("Warn", "#FF9500"); Put("Success", "#34C759");
        }

        Glass = s.GlassStyle != "Uit" && !s.HighContrast;
        if (!Glass)
        {
            Put("Bg", dark ? "#141619" : "#F5F6F8");
            Put("Side", dark ? "#191C20" : "#F5F6F8");
            Put("Panel", dark ? "#1C1F23" : "#FFFFFF");
            Put("Overlay", dark ? "#1C1F23" : "#FFFFFF");
            Put("Fg", dark ? "#E9EBEF" : "#20262E");
            Put("Muted", dark ? "#B3BAC4" : "#566170");
            Put("Line", dark ? "#30353C" : "#E4E7EC");
        }
        if (Glass)
        {
            bool clear = s.GlassStyle == "Helder";
            if (dark)
            {
                Put("Bg", clear ? "#40101014" : "#72121216"); Put("Side", clear ? "#14FFFFFF" : "#22FFFFFF");
                Put("Panel", clear ? "#12FFFFFF" : "#1CFFFFFF"); Put("Field", clear ? "#26FFFFFF" : "#30FFFFFF");
                Put("Chip", "#22FFFFFF"); Put("ChipHover", "#38FFFFFF"); Put("Soft", "#16FFFFFF"); Put("SoftHover", "#2AFFFFFF");
                Put("Menu", "#E61E1E24"); Put("Track", "#48FFFFFF"); Put("Overlay", "#CC1C1C22");
            }
            else
            {
                Put("Bg", clear ? "#4DFFFFFF" : "#80F4F4F8"); Put("Side", clear ? "#66FFFFFF" : "#80FFFFFF");
                Put("Panel", clear ? "#73FFFFFF" : "#99FFFFFF"); Put("Field", clear ? "#59FFFFFF" : "#80FFFFFF");
                Put("Chip", "#12000000"); Put("ChipHover", "#20000000"); Put("Soft", "#0E000000"); Put("SoftHover", "#1A000000");
                Put("Menu", "#F5FFFFFF"); Put("Track", "#38000000"); Put("Overlay", "#F2FFFFFF");
            }
            Current.Resources["Line"] = GlassRim(dark, clear);
        }

        if (s.HighContrast)
        {
            Put("Bg", "#FF000000"); Put("Side", "#FF080808"); Put("Panel", "#FF101010"); Put("Field", "#FF202020");
            Put("Fg", "#FFFFFFFF"); Put("Muted", "#FFD2D2D2"); Put("Line", "#C8FFFFFF");
        }

        TweakPalette(s, dark);
        if (!UI.UseBackdrop(s)) UI.SolidifyBackgrounds();
    }

    /// <summary>Re-applies Mica / dark-light frame to every open window and refreshes theme-dependent content.</summary>
    public static void RefreshWindows()
    {
        foreach (Window w in Current.Windows)
        {
            try { UI.ApplyMica(w, Db.Settings.UseMica); } catch { }
        }
        (Current.MainWindow as MainWindow)?.OnThemeChanged();
    }

    public static void SetTheme(string theme)
    {
        Db.Settings.Theme = theme;
        Db.Save();
        ApplyThemeResources(Db.Settings);
        RefreshWindows();
    }

    public static void LogCrash(string source, Exception ex)
    {
        try
        {
            Directory.CreateDirectory(DataDir);
            File.AppendAllText(CrashLogPath, "[" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "] [" + source + "] " + ex + "\n\n");
        }
        catch { }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try { if (_ownsMutex) _mutex?.ReleaseMutex(); } catch { }
        base.OnExit(e);
    }
}


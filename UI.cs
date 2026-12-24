using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace SleekMail;

public static class UI
{
    [StructLayout(LayoutKind.Sequential)]
    private struct MARGINS { public int Left, Right, Top, Bottom; }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    [DllImport("dwmapi.dll")]
    private static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd, ref MARGINS margins);

    public static bool UseBackdrop(AppSettings s) => (s.UseMica || s.GlassStyle != "Uit") && IsMicaSupported && !s.HighContrast;

    public static bool IsMicaSupported => Environment.OSVersion.Version.Build >= 22621;

    public static void ApplyMica(Window win, bool enableMica)
    {
        try
        {
            var hwnd = new WindowInteropHelper(win).Handle;
            if (hwnd == IntPtr.Zero) return;

            int dark = App.IsDark ? 1 : 0;
            DwmSetWindowAttribute(hwnd, 20, ref dark, sizeof(int));
            int corner = 2;
            DwmSetWindowAttribute(hwnd, 33, ref corner, sizeof(int));

            if (UseBackdrop(Db.Settings))
            {
                var src = HwndSource.FromHwnd(hwnd);
                if (src?.CompositionTarget != null) src.CompositionTarget.BackgroundColor = Colors.Transparent;
                win.Background = Brushes.Transparent;
                var m = new MARGINS { Left = -1, Right = -1, Top = -1, Bottom = -1 };
                DwmExtendFrameIntoClientArea(hwnd, ref m);
                int backdrop = Db.Settings.GlassStyle != "Uit" ? 3 : 2;   // 3 = acrylic (glass), 2 = Mica
                DwmSetWindowAttribute(hwnd, 38, ref backdrop, sizeof(int));
            }
            else
            {
                SolidifyBackgrounds();
                win.Background = (Brush)Application.Current.Resources["Bg"];
            }
        }
        catch (Exception ex) { App.LogCrash("ApplyMica", ex); }
    }

    public static void SolidifyBackgrounds()
    {
        // Without Mica, translucent brushes need opaque equivalents.
        var r = Application.Current.Resources;
        if (App.IsDark)
        {
            r["Bg"] = new SolidColorBrush(Color.FromRgb(0x16, 0x16, 0x18));
            r["Side"] = new SolidColorBrush(Color.FromRgb(0x11, 0x11, 0x13));
            r["Panel"] = new SolidColorBrush(Color.FromRgb(0x1D, 0x1D, 0x20));
            r["Field"] = new SolidColorBrush(Color.FromRgb(0x2B, 0x2B, 0x30));
        }
        else
        {
            r["Bg"] = new SolidColorBrush(Color.FromRgb(0xF5, 0xF5, 0xF7));
            r["Side"] = new SolidColorBrush(Color.FromRgb(0xE8, 0xE8, 0xED));
            r["Panel"] = new SolidColorBrush(Colors.White);
            r["Field"] = new SolidColorBrush(Color.FromRgb(0xE9, 0xE9, 0xED));
        }
    }

    public static Color WindowColor => App.IsDark ? Color.FromRgb(0x1C, 0x1C, 0x1E) : Color.FromRgb(0xF5, 0xF5, 0xF7);

    public static void SetSafeOwner(Window dialog, Window? owner)
    {
        if (owner != null && owner.IsVisible) dialog.Owner = owner;
    }

    public static ImageSource? CreateBadgeOverlay(int count)
    {
        if (count <= 0) return null;
        // plain red badge (no number), drawn at 4x size so it stays sharp on 4K taskbars
        const int px = 128;
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            dc.DrawEllipse(Brushes.White, null, new Point(px / 2.0, px / 2.0), px / 2.0 - 2, px / 2.0 - 2);
            dc.DrawEllipse(new SolidColorBrush(Color.FromRgb(255, 69, 58)), null, new Point(px / 2.0, px / 2.0), px / 2.0 - 14, px / 2.0 - 14);
        }
        var rtb = new RenderTargetBitmap(px, px, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(dv);
        rtb.Freeze();
        return rtb;
    }

    public static void SetStartWithWindows(bool enable)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true);
            if (key == null) return;
            if (enable)
            {
                var exe = Environment.ProcessPath;
                if (!string.IsNullOrEmpty(exe)) key.SetValue("SleekMail", "\"" + exe + "\" --background");
            }
            else key.DeleteValue("SleekMail", false);
        }
        catch (Exception ex) { App.LogCrash("StartWithWindows", ex); }
    }

    public static StackPanel IconLabel(string glyph, string label)
    {
        var sp = new StackPanel { Orientation = Orientation.Horizontal };
        sp.Children.Add(new TextBlock
        {
            Text = glyph,
            FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),
            FontSize = 14,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 6, 0)
        });
        sp.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center, FontSize = 12.5 });
        return sp;
    }

    private static Brush[]? _avatarBrushes;

    public static Brush AvatarBrushFor(string key)
    {
        if (_avatarBrushes == null)
        {
            var pairs = new[]
            {
                ("#FF7A59", "#FF3D71"), ("#7F7FFF", "#5B5BD6"), ("#36D1DC", "#2F80ED"), ("#56CCF2", "#6C63FF"),
                ("#F6D365", "#FDA085"), ("#43E97B", "#0BAF9A"), ("#F093FB", "#C471ED"), ("#FA709A", "#FEB47B")
            };
            var list = new List<Brush>();
            foreach (var (a, b) in pairs)
            {
                var g = new LinearGradientBrush((Color)ColorConverter.ConvertFromString(a), (Color)ColorConverter.ConvertFromString(b), 45);
                g.Freeze();
                list.Add(g);
            }
            _avatarBrushes = list.ToArray();
        }
        uint h = 2166136261;
        foreach (char c in (key ?? "").ToLowerInvariant()) { h ^= c; h *= 16777619; }
        return _avatarBrushes[h % (uint)_avatarBrushes.Length];
    }

    public static void FadeIn(UIElement el, int ms = 220)
    {
        if (Db.Settings.ReduceMotion || !Experimental.On("app.windowFade")) return;
        el.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(ms)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
    }

    public static void FadeSlide(UIElement el, double fromY = 8, int ms = 240)
    {
        if (Db.Settings.ReduceMotion) return;
        var tr = new TranslateTransform(0, fromY);
        el.RenderTransform = tr;
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        tr.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(fromY, 0, TimeSpan.FromMilliseconds(ms)) { EasingFunction = ease });
        var fa = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(ms)) { EasingFunction = ease };
        fa.Completed += (_, _) => { el.BeginAnimation(UIElement.OpacityProperty, null); el.Opacity = 1; el.RenderTransform = Transform.Identity; };
        el.BeginAnimation(UIElement.OpacityProperty, fa);
    }

    public static TextBlock Glyph(string glyph, double size = 16) => new()
    {
        Text = glyph,
        FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),
        FontSize = size,
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center
    };

    public static string? Prompt(Window? owner, string title, string label, string initial = "")
    {
        var win = new Window
        {
            Title = title,
            Width = 380,
            SizeToContent = SizeToContent.Height,
            ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
            Background = new SolidColorBrush(WindowColor),
            Foreground = (Brush)Application.Current.Resources["Fg"]
        };
        if (owner != null && owner.IsVisible) { win.Owner = owner; win.WindowStartupLocation = WindowStartupLocation.CenterOwner; }
        var box = new TextBox { Text = initial, Margin = new Thickness(0, 6, 0, 12), Height = 28, VerticalContentAlignment = VerticalAlignment.Center };
        string? result = null;
        var ok = new Button { Content = "OK", Style = (Style)Application.Current.Resources["AccentBtn"], IsDefault = true, MinWidth = 80 };
        ok.Click += (_, _) => { result = box.Text; win.DialogResult = true; };
        var cancel = new Button { Content = "Annuleren", Style = (Style)Application.Current.Resources["ToolBtn"], IsCancel = true, Margin = new Thickness(8, 0, 0, 0) };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(ok);
        buttons.Children.Add(cancel);
        var sp = new StackPanel { Margin = new Thickness(16) };
        sp.Children.Add(new TextBlock { Text = label, TextWrapping = TextWrapping.Wrap });
        sp.Children.Add(box);
        sp.Children.Add(buttons);
        win.Content = sp;
        win.Loaded += (_, _) => { box.Focus(); box.SelectAll(); };
        return win.ShowDialog() == true ? result : null;
    }
}

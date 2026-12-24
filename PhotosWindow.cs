using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace SleekMail;

/// <summary>Standalone photos section (iCloud Foto's).</summary>
public class PhotosWindow : Window
{
    private readonly PhotosView _view;

    public PhotosWindow(Action<List<string>> mail)
    {
        Title = "Foto's – SleekMail";
        var wa = SystemParameters.WorkArea;
        Width = Math.Min(980, wa.Width * 0.72); Height = Math.Min(640, wa.Height * 0.75);
        MinWidth = 720; MinHeight = 480;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
        Background = Brushes.Transparent;
        SetResourceReference(ForegroundProperty, "Fg");
        try { Icon = System.Windows.Media.Imaging.BitmapFrame.Create(new Uri("pack://application:,,,/Assets/icon.png")); } catch { }

        _view = new PhotosView(mail);
        _view.SelectionCountChanged += n => Title = n > 0 && Experimental.On("photos.selectionTitle") ? Loc.T("Foto's – " + n + " geselecteerd") : Loc.T("Foto's – SleekMail");
        var border = new Border { Child = _view };
        border.SetResourceReference(Border.BackgroundProperty, "Bg");
        Content = border;

        Loaded += (_, _) =>
        {
            try
            {
                UI.ApplyMica(this, Db.Settings.UseMica);
                UI.FadeIn(border, 200);
                _view.Activate();
            }
            catch (Exception ex) { App.LogCrash("PhotosWindow.Loaded", ex); }
        };
        PreviewKeyDown += (_, e) =>
        {
            if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control) && e.Key == Key.W) { e.Handled = true; Close(); }
            else if (e.Key == Key.Escape && _view.IsIdle && !(Keyboard.FocusedElement is TextBox)) { e.Handled = true; Close(); }
        };
    }
}

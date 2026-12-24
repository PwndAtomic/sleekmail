using System.Windows;
using System.Windows.Controls;

namespace SleekMail;

public partial class MainWindow
{
    private BackgroundLayer? _bgLayer;

    /// <summary>Adds the (experimental) moving background behind everything else in the window.</summary>
    private void InitBackground()
    {
        try
        {
            _bgLayer = new BackgroundLayer();
            Root.Children.Insert(0, _bgLayer);
            _bgLayer.Attach(this);
        }
        catch (Exception ex) { App.LogCrash("InitBackground", ex); }
    }
}

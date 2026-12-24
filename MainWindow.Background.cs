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
            Grid.SetRow(_bgLayer, 0);
            Grid.SetRowSpan(_bgLayer, Math.Max(1, Root.RowDefinitions.Count));
            _bgLayer.Attach(this);
        }
        catch (Exception ex) { App.LogCrash("InitBackground", ex); }
    }
}

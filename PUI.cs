using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace SleekMail;

/// <summary>Small UI helpers used by the photos part (built on the app's theme resources).</summary>
public static class PUI
{
    public static FontFamily Icons { get; } = new("Segoe Fluent Icons, Segoe MDL2 Assets");

    public static Brush Br(string key) => (Brush)Application.Current.Resources[key];

    public static Button B(string text, RoutedEventHandler click, bool accent = false)
    {
        var b = new Button
        {
            Content = text,
            Style = (Style)Application.Current.Resources[accent ? "AccentBtn" : "ToolBtn"],
            Margin = new Thickness(0, 0, 6, 4)
        };
        if (!accent) b.SetResourceReference(Control.BackgroundProperty, "Field");
        b.Click += click;
        return b;
    }

    public static TextBox T(string text = "")
    {
        return new TextBox { Text = text };
    }

    public static ListBox Choice(params string[] items)
    {
        var l = new ListBox { Background = Brushes.Transparent, BorderThickness = new Thickness(0) };
        l.ItemsPanel = new ItemsPanelTemplate(new FrameworkElementFactory(typeof(WrapPanel)));
        l.ItemContainerStyle = (Style)Application.Current.Resources["ChipItem"];
        ScrollViewer.SetVerticalScrollBarVisibility(l, ScrollBarVisibility.Disabled);
        foreach (var i in items) l.Items.Add(i);
        l.SelectedIndex = 0;
        return l;
    }
}

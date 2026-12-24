using System.Windows;

namespace SleekMail;

/// <summary>Drop-in replacement for System.Windows.MessageBox that translates the text into the chosen language.</summary>
internal static class MessageBox
{
    public static MessageBoxResult Show(string text) =>
        System.Windows.MessageBox.Show(Loc.TM(text));

    public static MessageBoxResult Show(string text, string caption) =>
        System.Windows.MessageBox.Show(Loc.TM(text), Loc.TM(caption));

    public static MessageBoxResult Show(string text, string caption, MessageBoxButton button) =>
        System.Windows.MessageBox.Show(Loc.TM(text), Loc.TM(caption), button);

    public static MessageBoxResult Show(string text, string caption, MessageBoxButton button, MessageBoxImage image) =>
        System.Windows.MessageBox.Show(Loc.TM(text), Loc.TM(caption), button, image);

    public static MessageBoxResult Show(Window owner, string text, string caption) =>
        System.Windows.MessageBox.Show(owner, Loc.TM(text), Loc.TM(caption));

    public static MessageBoxResult Show(Window owner, string text, string caption, MessageBoxButton button, MessageBoxImage image) =>
        System.Windows.MessageBox.Show(owner, Loc.TM(text), Loc.TM(caption), button, image);
}

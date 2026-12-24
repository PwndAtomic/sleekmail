using System.Windows;
using MimeKit;

namespace SleekMail;

public partial class MainWindow
{
    private void InitMailExtras()
    {
        BtnCopyAddr.Content = UI.Glyph("\uE8C8", 14);
        BtnCopyAddr.ToolTip = "Afzenderadres kopiëren";
        if (_contentGrid != null) _contentGrid.Margin = new Thickness(12, 12, 0, 0);
    }

    /// <summary>Groups the message list by date (Vandaag, Gisteren, Deze week, ...), switchable in Instellingen.</summary>
    public void ApplyGrouping()
    {
        try
        {
            var view = System.Windows.Data.CollectionViewSource.GetDefaultView(_messages);
            if (view == null) return;
            using (view.DeferRefresh())
            {
                view.GroupDescriptions.Clear();
                if (Db.Settings.GroupByDate)
                    view.GroupDescriptions.Add(new System.Windows.Data.PropertyGroupDescription("DateGroup"));
            }
        }
        catch (Exception ex) { App.LogCrash("ApplyGrouping", ex); }
    }

    private void UpdateListInfo(List<CachedMessage> list)
    {
        try
        {
            int unread = list.Count(m => m.Unread);
            var text = list.Count + " " + Loc.T(list.Count == 1 ? "bericht" : "berichten");
            if (unread > 0) text += "  ·  " + unread + " " + Loc.T("ongelezen");
            TxtListInfo.Text = text;
        }
        catch { }
    }

    /// <summary>Shows the recipients (Aan / Cc) and a reading-time estimate in the reader header.</summary>
    private void ShowRecipients(MimeMessage mime, CachedMessage msg)
    {
        try
        {
            string Names(InternetAddressList l)
            {
                var all = l.Mailboxes.ToList();
                var first = string.Join(", ", all.Take(3).Select(m => string.IsNullOrWhiteSpace(m.Name) ? m.Address : m.Name));
                return all.Count > 3 ? first + " +" + (all.Count - 3) : first;
            }

            var line = "";
            if (mime.To.Mailboxes.Any()) line = Loc.T("Aan:") + " " + Names(mime.To);
            if (mime.Cc.Mailboxes.Any()) line += (line.Length > 0 ? "   ·   " : "") + "Cc: " + Names(mime.Cc);
            TxtTo.Text = line;
            TxtTo.ToolTip = line.Length > 0 ? line : null;

            var body = mime.TextBody ?? System.Text.RegularExpressions.Regex.Replace(mime.HtmlBody ?? "", "<[^>]+>", " ");
            int words = body.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;
            int minutes = (int)Math.Ceiling(words / 200.0);
            var date = msg.DateLocal.ToString("dddd d MMMM yyyy, HH:mm", System.Globalization.CultureInfo.CurrentCulture);
            TxtDate.Text = minutes >= 2 ? date + "  ·  " + minutes + " " + Loc.T("min lezen") : date;
        }
        catch { }
    }

    private void BtnCopyAddr_Click(object sender, RoutedEventArgs e)
    {
        var addr = _selectedMsg?.SenderEmail;
        if (string.IsNullOrWhiteSpace(addr)) return;
        try { Clipboard.SetText(addr); ShowToast("Adres gekopieerd", "\uE8C8"); }
        catch { }
    }
}

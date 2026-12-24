using System.Media;
using Microsoft.Toolkit.Uwp.Notifications;

namespace SleekMail;

public static class Notifier
{
    public static void Init(Action onActivated)
    {
        try { ToastNotificationManagerCompat.OnActivated += _ => onActivated(); }
        catch (Exception ex) { App.LogCrash("Notifier.Init", ex); }
    }

    public static void Show(string title, string body, System.Windows.Forms.NotifyIcon? tray, bool force = false)
    {
        if (!Db.Settings.EnableNotifications && !force) return;
        if (!Db.Settings.NotificationPreview && !force)
        {
            title = "SleekMail";
            body = "U heeft nieuwe e-mail.";
        }
        try
        {
            title = Loc.TM(title); body = Loc.TM(body);
        var builder = new ToastContentBuilder().AddText(title).AddText(body);
            if (!Db.Settings.NotificationSound) builder.AddAudio(new ToastAudio { Silent = true });
            builder.Show();
        }
        catch
        {
            try
            {
                if (Db.Settings.NotificationSound) SystemSounds.Asterisk.Play();
                tray?.ShowBalloonTip(4000, title, body, System.Windows.Forms.ToolTipIcon.Info);
            }
            catch { }
        }
    }

    public static void ShowTest(System.Windows.Forms.NotifyIcon? tray) =>
        Show("SleekMail", "Testmelding: meldingen werken op dit systeem.", tray, true);
}

using System.Diagnostics;
using System.Reflection;
using System.Text;
using Microsoft.Win32;

namespace SleekMail.Setup;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new SetupForm());
    }
}

internal sealed class SetupForm : Form
{
    private const string AppName = "SleekMail";
    private const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\SleekMail";

    private readonly TextBox _path = new();
    private readonly Button _browse = new();
    private readonly CheckBox _desktop = new();
    private readonly CheckBox _start = new();
    private readonly CheckBox _launch = new();
    private readonly ProgressBar _bar = new();
    private readonly Label _status = new();
    private readonly Button _install = new();
    private readonly Button _cancel = new();
    private bool _busy;

    public SetupForm()
    {
        var bg = Color.FromArgb(24, 24, 28);
        var fg = Color.FromArgb(240, 240, 245);
        var field = Color.FromArgb(42, 42, 48);
        var accent = Color.FromArgb(10, 132, 255);

        Text = "SleekMail installeren";
        ClientSize = new Size(580, 420);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 9.5f);
        BackColor = bg;
        ForeColor = fg;
        try { Icon = Icon.ExtractAssociatedIcon(Environment.ProcessPath!); } catch { }

        var title = new Label { Text = "SleekMail", Font = new Font("Segoe UI Semibold", 24f), Location = new Point(28, 18), AutoSize = true };
        var sub = new Label
        {
            Text = "Een snelle, moderne mailapp met Foto's, Drive, regels en meer.\nDit programma installeert SleekMail met alle functies op deze computer.",
            Location = new Point(31, 70), Size = new Size(520, 44), ForeColor = Color.FromArgb(170, 170, 180)
        };
        var lblPath = new Label { Text = "Installeren in:", Location = new Point(31, 128), AutoSize = true };

        _path.Location = new Point(31, 152);
        _path.Size = new Size(420, 28);
        _path.BackColor = field;
        _path.ForeColor = fg;
        _path.BorderStyle = BorderStyle.FixedSingle;
        _path.Text = DefaultDir();

        StyleButton(_browse, "Bladeren…", field, fg);
        _browse.Location = new Point(460, 150);
        _browse.Size = new Size(92, 30);
        _browse.Click += (_, _) =>
        {
            using var d = new FolderBrowserDialog { Description = "Kies de map waarin SleekMail wordt geïnstalleerd", SelectedPath = _path.Text, UseDescriptionForTitle = true };
            if (d.ShowDialog(this) == DialogResult.OK) _path.Text = d.SelectedPath;
        };

        SetupCheck(_desktop, "Snelkoppeling op het bureaublad", 204);
        SetupCheck(_start, "Snelkoppeling in het Startmenu", 234);
        SetupCheck(_launch, "SleekMail starten na het installeren", 264);

        _bar.Location = new Point(31, 316);
        _bar.Size = new Size(520, 14);
        _bar.Visible = false;

        _status.Location = new Point(31, 338);
        _status.Size = new Size(520, 22);
        _status.ForeColor = Color.FromArgb(170, 170, 180);
        _status.Text = "Klaar om te installeren. Je mails en instellingen op deze computer blijven ongemoeid.";

        StyleButton(_install, Directory.Exists(DefaultDir()) ? "Bijwerken" : "Installeren", accent, Color.White);
        _install.Location = new Point(342, 372);
        _install.Size = new Size(110, 34);
        _install.Click += async (_, _) => await RunInstall();

        StyleButton(_cancel, "Annuleren", field, fg);
        _cancel.Location = new Point(462, 372);
        _cancel.Size = new Size(90, 34);
        _cancel.Click += (_, _) => Close();

        Controls.AddRange(new Control[] { title, sub, lblPath, _path, _browse, _desktop, _start, _launch, _bar, _status, _install, _cancel });
        AcceptButton = _install;
        FormClosing += (_, e) =>
        {
            if (_busy) { e.Cancel = true; MessageBox.Show(this, "Even geduld, de installatie is bezig.", AppName); }
        };
    }

    private static void StyleButton(Button b, string text, Color back, Color fore)
    {
        b.Text = text;
        b.FlatStyle = FlatStyle.Flat;
        b.FlatAppearance.BorderSize = 0;
        b.BackColor = back;
        b.ForeColor = fore;
        b.Cursor = Cursors.Hand;
    }

    private void SetupCheck(CheckBox c, string text, int y)
    {
        c.Text = text;
        c.Checked = true;
        c.AutoSize = true;
        c.Location = new Point(31, y);
        c.ForeColor = ForeColor;
    }

    private static string DefaultDir()
    {
        try
        {
            using var k = Registry.CurrentUser.OpenSubKey(UninstallKey);
            if (k?.GetValue("InstallLocation") is string existing && existing.Length > 3) return existing;
        }
        catch { }
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", AppName);
    }

    private async Task RunInstall()
    {
        if (_busy) return;
        var dir = _path.Text.Trim();
        if (string.IsNullOrWhiteSpace(dir) || !Path.IsPathRooted(dir))
        {
            MessageBox.Show(this, "Kies een geldige map (bijvoorbeeld C:\\Users\\jij\\AppData\\Local\\Programs\\SleekMail).", AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        if (Process.GetProcessesByName("SleekMail").Length > 0 &&
            MessageBox.Show(this, "SleekMail draait nog en wordt nu afgesloten. Doorgaan?", AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return;

        _busy = true;
        foreach (Control c in new Control[] { _path, _browse, _desktop, _start, _launch, _install, _cancel }) c.Enabled = false;
        _bar.Visible = true;
        var progress = new Progress<(int Pct, string Msg)>(x => { _bar.Value = Math.Clamp(x.Pct, 0, 100); _status.Text = x.Msg; });
        bool desktop = _desktop.Checked, start = _start.Checked, launch = _launch.Checked;
        try
        {
            string warning = await Task.Run(() => Install(dir, desktop, start, progress));
            _bar.Value = 100;
            _status.Text = "SleekMail is geïnstalleerd.";
            if (!string.IsNullOrWhiteSpace(warning)) MessageBox.Show(this, warning, AppName, MessageBoxButtons.OK, MessageBoxIcon.Information);
            _busy = false;
            if (launch)
            {
                try { Process.Start(new ProcessStartInfo(Path.Combine(dir, "SleekMail.exe")) { UseShellExecute = true, WorkingDirectory = dir }); } catch { }
            }
            Close();
        }
        catch (Exception ex)
        {
            _busy = false;
            MessageBox.Show(this, "De installatie is mislukt:\n\n" + ex.Message, AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
            foreach (Control c in new Control[] { _path, _browse, _desktop, _start, _launch, _install, _cancel }) c.Enabled = true;
            _bar.Visible = false;
            _status.Text = "Installatie mislukt. Je kunt het opnieuw proberen.";
        }
    }

    private static string Install(string dir, bool desktop, bool startMenu, IProgress<(int Pct, string Msg)> p)
    {
        string warning = "";

        p.Report((1, "SleekMail afsluiten…"));
        foreach (var pr in Process.GetProcessesByName("SleekMail"))
        {
            try { pr.Kill(true); pr.WaitForExit(8000); } catch { }
        }

        Directory.CreateDirectory(dir);
        string exe = Path.Combine(dir, "SleekMail.exe");
        string tmp = exe + ".new";
        using (var res = Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.exe")
                         ?? throw new InvalidOperationException("De installatiebestanden ontbreken in dit setup-programma."))
        using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            var buf = new byte[1 << 20];
            long total = Math.Max(1, res.Length), done = 0;
            int n, last = -1;
            while ((n = res.Read(buf, 0, buf.Length)) > 0)
            {
                fs.Write(buf, 0, n);
                done += n;
                int pct = 2 + (int)(done * 80 / total);
                if (pct != last) { last = pct; p.Report((pct, "Bestanden kopiëren…")); }
            }
        }
        for (int attempt = 0; ; attempt++)
        {
            try { File.Move(tmp, exe, true); break; }
            catch (IOException) when (attempt < 10) { Thread.Sleep(500); }
        }

        p.Report((84, "Controleren op WebView2…"));
        if (!HasWebView2())
        {
            try
            {
                p.Report((86, "WebView2 downloaden…"));
                string setupExe = Path.Combine(Path.GetTempPath(), "MicrosoftEdgeWebview2Setup.exe");
                using (var http = new HttpClient { Timeout = TimeSpan.FromMinutes(3) })
                    File.WriteAllBytes(setupExe, http.GetByteArrayAsync("https://go.microsoft.com/fwlink/p/?LinkId=2124703").GetAwaiter().GetResult());
                p.Report((90, "WebView2 installeren…"));
                using var proc = Process.Start(new ProcessStartInfo(setupExe, "/silent /install") { UseShellExecute = false, CreateNoWindow = true });
                proc?.WaitForExit(240000);
            }
            catch (Exception ex)
            {
                warning += "WebView2 kon niet automatisch worden geïnstalleerd (" + ex.Message + ").\nInstalleer 'Microsoft Edge WebView2 Runtime' handmatig om mails te kunnen lezen.\n\n";
            }
        }

        p.Report((93, "Snelkoppelingen maken…"));
        string desktopLnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "SleekMail.lnk");
        string startLnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "SleekMail.lnk");
        try
        {
            if (desktop) CreateShortcut(desktopLnk, exe, dir);
            if (startMenu) CreateShortcut(startLnk, exe, dir);
        }
        catch (Exception ex) { warning += "De snelkoppelingen konden niet worden gemaakt: " + ex.Message + "\n\n"; }

        p.Report((96, "Verwijderprogramma registreren…"));
        string uninstall = Path.Combine(dir, "uninstall.cmd");
        var sb = new StringBuilder();
        sb.AppendLine("@echo off");
        sb.AppendLine("chcp 65001 >nul");
        sb.AppendLine("echo SleekMail wordt verwijderd...");
        sb.AppendLine("taskkill /f /im SleekMail.exe >nul 2>&1");
        sb.AppendLine("del /q \"" + desktopLnk + "\" >nul 2>&1");
        sb.AppendLine("del /q \"" + startLnk + "\" >nul 2>&1");
        sb.AppendLine("reg delete \"HKCU\\" + UninstallKey + "\" /f >nul 2>&1");
        sb.AppendLine("reg delete \"HKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Run\" /v SleekMail /f >nul 2>&1");
        sb.AppendLine("echo Je mails en instellingen blijven bewaard in %AppData%\\SleekMail");
        sb.AppendLine("start \"\" /b cmd /c \"timeout /t 2 /nobreak >nul & rmdir /s /q \"\"" + dir + "\"\"\"");
        File.WriteAllText(uninstall, sb.ToString(), new UTF8Encoding(false));

        using (var k = Registry.CurrentUser.CreateSubKey(UninstallKey))
        {
            k.SetValue("DisplayName", "SleekMail");
            k.SetValue("DisplayVersion", Application.ProductVersion.Split('+')[0]);
            k.SetValue("Publisher", "SleekMail");
            k.SetValue("InstallLocation", dir);
            k.SetValue("DisplayIcon", exe);
            k.SetValue("UninstallString", "\"" + uninstall + "\"");
            k.SetValue("NoModify", 1, RegistryValueKind.DWord);
            k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            k.SetValue("EstimatedSize", (int)(new FileInfo(exe).Length / 1024), RegistryValueKind.DWord);
        }

        p.Report((100, "Klaar."));
        return warning.Trim();
    }

    private static bool HasWebView2()
    {
        string[] keys =
        {
            @"SOFTWARE\WOW6432Node\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}",
            @"SOFTWARE\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}"
        };
        foreach (var hive in new[] { Registry.LocalMachine, Registry.CurrentUser })
            foreach (var key in keys)
            {
                try
                {
                    using var k = hive.OpenSubKey(key);
                    if (k?.GetValue("pv") is string v && !string.IsNullOrEmpty(v) && v != "0.0.0.0") return true;
                }
                catch { }
            }
        return false;
    }

    private static void CreateShortcut(string lnk, string target, string workDir)
    {
        var type = Type.GetTypeFromProgID("WScript.Shell") ?? throw new InvalidOperationException("WScript.Shell is niet beschikbaar.");
        dynamic shell = Activator.CreateInstance(type)!;
        dynamic sc = shell.CreateShortcut(lnk);
        sc.TargetPath = target;
        sc.WorkingDirectory = workDir;
        sc.Description = "SleekMail";
        sc.IconLocation = target + ",0";
        sc.Save();
    }
}

using System.IO;
using System.Net;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using MailKit;
using MimeKit;

namespace SleekMail;

public class ComposeWindow : Window
{
    private readonly MailService _mail;
    private readonly ComboBox _fromBox = new() { MinHeight = 26 };
    private readonly TextBox _toBox = new() { MinHeight = 26 };
    private readonly TextBox _ccBox = new() { MinHeight = 26 };
    private readonly TextBox _bccBox = new() { MinHeight = 26 };
    private readonly TextBox _subjectBox = new() { FontSize = 18, FontWeight = FontWeights.SemiBold, Padding = new Thickness(6, 4, 6, 4) };
    private readonly RichTextBox _editor = new() { AcceptsReturn = true, AcceptsTab = true, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, FontSize = 14, BorderThickness = new Thickness(0), Padding = new Thickness(10) };
    private readonly WrapPanel _attachPanel = new() { Margin = new Thickness(85, 2, 0, 2) };
    private readonly List<string> _attachments = new();
    private readonly Border _undoBar = new() { Visibility = Visibility.Collapsed, Padding = new Thickness(14, 8, 14, 8), CornerRadius = new CornerRadius(14), Margin = new Thickness(12, 4, 12, 10) };
    private readonly TextBlock _undoText = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly ComboBox _scheduleBox = new() { Width = 150, Margin = new Thickness(0, 0, 8, 0) };
    private readonly TextBlock _signatureText = new() { TextWrapping = TextWrapping.Wrap, Opacity = 0.65, FontSize = 12 };
    private readonly Border _signaturePanel = new() { Padding = new Thickness(14, 6, 14, 6), Margin = new Thickness(12, 0, 12, 8), CornerRadius = new CornerRadius(12) };
    private readonly Grid _ccRow = new() { Visibility = Visibility.Collapsed };
    private readonly Grid _bccRow = new() { Visibility = Visibility.Collapsed };
    private Button _btnSend = new();
    private string _inReplyTo = "";
    private string _references = "";
    private bool _sending;
    private CancellationTokenSource? _undoCts;

    public ComposeWindow(MailService mail, string mode, CachedMessage? orig, MimeMessage? origMime, string? presetTo)
    {
        _mail = mail;
        Title = "Nieuw bericht - SleekMail";
        Width = 780;
        Height = 640;
        MinWidth = 560;
        MinHeight = 420;
        Foreground = (Brush)Application.Current.Resources["Fg"];
        FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
        Background = Brushes.Transparent;
        AllowDrop = true;
        Icon = System.Windows.Media.Imaging.BitmapFrame.Create(new Uri("pack://application:,,,/Assets/icon.png"));
        Loaded += (_, _) => { UI.ApplyMica(this, Db.Settings.UseMica); if (Content is UIElement ui) UI.FadeSlide(ui, 10, 260); };

        _editor.SpellCheck.IsEnabled = true;
        _editor.Language = XmlLanguage.GetLanguage(Loc.Lang == "en" ? "en-GB" : Loc.Lang == "fr" ? "fr-FR" : "nl-BE");
        _editor.Foreground = (Brush)Application.Current.Resources["Fg"];
        _editor.CaretBrush = (Brush)Application.Current.Resources["Fg"];
        var pStyle = new Style(typeof(Paragraph));
        pStyle.Setters.Add(new Setter(Block.MarginProperty, new Thickness(0, 0, 0, 4)));
        _editor.Resources.Add(typeof(Paragraph), pStyle);
        _subjectBox.SpellCheck.IsEnabled = true;
        _subjectBox.Language = XmlLanguage.GetLanguage(Loc.Lang == "en" ? "en-GB" : Loc.Lang == "fr" ? "fr-FR" : "nl-BE");
        AutomationProperties.SetName(_editor, "Berichttekst");
        AutomationProperties.SetName(_toBox, "Aan");
        AutomationProperties.SetName(_subjectBox, "Onderwerp");

        _fromBox.ItemsSource = Db.Accounts.ToList();
        _fromBox.SelectionChanged += (_, _) => UpdateSignaturePanel();

        _scheduleBox.Items.Add("Nu verzenden");
        _scheduleBox.Items.Add("Over 1 uur");
        _scheduleBox.Items.Add("Vanavond 20:00");
        _scheduleBox.Items.Add("Morgen 08:00");
        _scheduleBox.Items.Add("Aangepast (minuten)...");
        _scheduleBox.SelectedIndex = 0;

        AccountInfo? preferred = orig != null && mode != "new" ? Db.Accounts.FirstOrDefault(a => a.Id == orig.AccountId) : null;
        _fromBox.SelectedItem = preferred ?? Db.Accounts.FirstOrDefault();

        if (!string.IsNullOrEmpty(presetTo)) _toBox.Text = presetTo;
        if (orig != null && origMime != null && mode != "new") PrepareReplyOrForward(mode, orig, origMime);

        PreviewDragOver += (_, e) =>
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop)) { e.Effects = DragDropEffects.Copy; e.Handled = true; }
        };
        PreviewDrop += (_, e) =>
        {
            if (e.Data.GetData(DataFormats.FileDrop) is string[] files)
            {
                foreach (var f in files) AddAttachment(f);
                e.Handled = true;
            }
        };
        PreviewKeyDown += (_, e) =>
        {
            if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.Enter)
            {
                e.Handled = true;
                _ = SendOrScheduleAsync();
            }
        };
        Closing += (_, e) =>
        {
            if (_sending && _undoBar.Visibility != Visibility.Visible) { e.Cancel = true; return; }
            _undoCts?.Cancel();
        };

        Content = BuildLayout();
        UpdateSignaturePanel();
        Loaded += (_, _) => { if (string.IsNullOrEmpty(_toBox.Text)) _toBox.Focus(); else _editor.Focus(); };
    }

    private void PrepareReplyOrForward(string mode, CachedMessage orig, MimeMessage om)
    {
        var mine = Db.Accounts.Select(a => a.Email.ToLowerInvariant()).ToHashSet();
        _inReplyTo = om.MessageId ?? "";
        var refs = om.References.ToList();
        if (!string.IsNullOrEmpty(om.MessageId)) refs.Add(om.MessageId);
        _references = string.Join(" ", refs);

        string subj = orig.Subject;
        if (mode == "forward")
        {
            _subjectBox.Text = subj.StartsWith("Fwd:", StringComparison.OrdinalIgnoreCase) ? subj : "Fwd: " + subj;
            _inReplyTo = "";
        }
        else
        {
            _subjectBox.Text = subj.StartsWith("Re:", StringComparison.OrdinalIgnoreCase) ? subj : "Re: " + subj;
            var first = om.ReplyTo.Mailboxes.FirstOrDefault() ?? om.From.Mailboxes.FirstOrDefault();
            var to = new List<string>();
            if (first != null) to.Add(first.Address);
            if (mode == "replyall")
            {
                foreach (var m in om.To.Mailboxes)
                    if (!mine.Contains(m.Address.ToLowerInvariant()) && !to.Contains(m.Address)) to.Add(m.Address);
                var cc = om.Cc.Mailboxes.Where(m => !mine.Contains(m.Address.ToLowerInvariant()) && !to.Contains(m.Address)).Select(m => m.Address).ToList();
                if (cc.Count > 0) { _ccBox.Text = string.Join(", ", cc); _ccRow.Visibility = Visibility.Visible; }
            }
            _toBox.Text = string.Join(", ", to);
        }

        var doc = _editor.Document;
        doc.Blocks.Clear();
        doc.Blocks.Add(new Paragraph());
        var head = mode == "forward"
            ? "---------- Doorgestuurd bericht ----------\nVan: " + orig.Sender + " <" + orig.SenderEmail + ">\nDatum: " + orig.DateLocal.ToString("dd/MM/yyyy HH:mm") + "\nOnderwerp: " + orig.Subject
            : "Op " + orig.DateLocal.ToString("dd/MM/yyyy HH:mm") + " schreef " + orig.Sender + ":";
        doc.Blocks.Add(new Paragraph(new Run(head)) { Foreground = (Brush)Application.Current.Resources["Muted"] });

        var quote = new Section
        {
            BorderBrush = (Brush)Application.Current.Resources["Accent"],
            BorderThickness = new Thickness(2, 0, 0, 0),
            Padding = new Thickness(8, 0, 0, 0)
        };
        foreach (var line in (om.TextBody ?? "").Replace("\r", "").Split('\n'))
            quote.Blocks.Add(new Paragraph(new Run(line)) { Margin = new Thickness(0) });
        doc.Blocks.Add(quote);

        if (mode == "forward")
        {
            foreach (var att in om.Attachments.OfType<MimePart>())
            {
                try
                {
                    var dir = Path.Combine(Path.GetTempPath(), "SleekMail", Guid.NewGuid().ToString("N"));
                    Directory.CreateDirectory(dir);
                    var name = att.FileName ?? "bijlage.bin";
                    foreach (var c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
                    var path = Path.Combine(dir, name);
                    using (var fs = File.Create(path)) att.Content.DecodeTo(fs);
                    AddAttachment(path);
                }
                catch { }
            }
        }
    }

    private AccountInfo? SelectedAccount => _fromBox.SelectedItem as AccountInfo;

    private void UpdateSignaturePanel()
    {
        var sig = SelectedAccount?.Signature ?? "";
        _signatureText.Text = "Handtekening:\n" + sig;
        _signaturePanel.Visibility = string.IsNullOrWhiteSpace(sig) ? Visibility.Collapsed : Visibility.Visible;
    }

    // ---------- Layout ----------

    private UIElement BuildLayout()
    {
        var root = new DockPanel { Background = (Brush)Application.Current.Resources["Bg"] };
        var toolStyle = (Style)Application.Current.Resources["ToolBtn"];

        var top = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(12, 10, 12, 8) };
        _btnSend = new Button { Content = UI.IconLabel("\uE724", "Verzenden"), Style = (Style)Application.Current.Resources["AccentBtn"], Margin = new Thickness(0, 0, 8, 0) };
        AutomationProperties.SetName(_btnSend, "Verzenden");
        _btnSend.Click += async (_, _) => await SendOrScheduleAsync();
        var btnDraft = new Button { Content = UI.IconLabel("\uE74E", "Concept bewaren"), Style = toolStyle };
        AutomationProperties.SetName(btnDraft, "Concept bewaren");
        btnDraft.Click += async (_, _) => await SaveDraftAsync();
        var btnFile = new Button { Content = UI.IconLabel("\uE723", "Bijlage"), Style = toolStyle };
        AutomationProperties.SetName(btnFile, "Bijlage toevoegen");
        btnFile.Click += (_, _) =>
        {
            var dlg = new Microsoft.Win32.OpenFileDialog { Multiselect = true };
            if (dlg.ShowDialog() == true) foreach (var f in dlg.FileNames) AddAttachment(f);
        };
        top.Children.Add(_btnSend);
        top.Children.Add(_scheduleBox);
        top.Children.Add(btnDraft);
        top.Children.Add(btnFile);
        DockPanel.SetDock(top, Dock.Top);
        root.Children.Add(top);

        var fields = new StackPanel();
        fields.Children.Add(FieldRow("Van:", _fromBox, null));

        var ccLink = new Button { Content = "Cc/Bcc", Style = toolStyle, Padding = new Thickness(8, 2, 8, 2), Margin = new Thickness(6, 0, 0, 0) };
        ccLink.Click += (_, _) =>
        {
            _ccRow.Visibility = Visibility.Visible;
            _bccRow.Visibility = Visibility.Visible;
            ccLink.Visibility = Visibility.Collapsed;
        };
        fields.Children.Add(FieldRow("Aan:", _toBox, ccLink));
        FillRow(_ccRow, "Cc:", _ccBox, null);
        FillRow(_bccRow, "Bcc:", _bccBox, null);
        fields.Children.Add(_ccRow);
        fields.Children.Add(_bccRow);
        fields.Children.Add(FieldRow("Onderwerp:", _subjectBox, null));
        fields.Children.Add(_attachPanel);
        AttachSuggest(_toBox);
        AttachSuggest(_ccBox);
        AttachSuggest(_bccBox);

        var fmt = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 2) };
        fmt.Children.Add(FmtBtn("B", EditingCommands.ToggleBold, "Vet", FontWeights.Bold, FontStyles.Normal));
        fmt.Children.Add(FmtBtn("I", EditingCommands.ToggleItalic, "Cursief", FontWeights.Normal, FontStyles.Italic));
        fmt.Children.Add(FmtBtn("U", EditingCommands.ToggleUnderline, "Onderlijnd", FontWeights.Normal, FontStyles.Normal));
        fmt.Children.Add(FmtBtn("\u2022", EditingCommands.ToggleBullets, "Opsomming", FontWeights.Normal, FontStyles.Normal));
        fmt.Children.Add(FmtBtn("1.", EditingCommands.ToggleNumbering, "Nummering", FontWeights.Normal, FontStyles.Normal));
        var sizes = new ComboBox { Width = 64, Margin = new Thickness(8, 0, 0, 0) };
        foreach (var sz in new[] { 11, 12, 14, 16, 18, 24 }) sizes.Items.Add(sz);
        sizes.SelectedItem = 14;
        AutomationProperties.SetName(sizes, "Tekengrootte");
        sizes.SelectionChanged += (_, _) =>
        {
            if (sizes.SelectedItem is int px)
            {
                _editor.Selection.ApplyPropertyValue(TextElement.FontSizeProperty, (double)px);
                _editor.Focus();
            }
        };
        fmt.Children.Add(sizes);
        fields.Children.Add(fmt);
        var fieldsCard = new Border
        {
            Child = fields,
            Background = (Brush)Application.Current.Resources["Panel"],
            BorderBrush = (Brush)Application.Current.Resources["Line"],
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(16),
            Margin = new Thickness(12, 0, 12, 8),
            Padding = new Thickness(14, 8, 14, 8)
        };
        DockPanel.SetDock(fieldsCard, Dock.Top);
        root.Children.Add(fieldsCard);

        _undoBar.Background = (Brush)Application.Current.Resources["Panel"];
        var undoSp = new StackPanel { Orientation = Orientation.Horizontal };
        var btnUndo = new Button { Content = "Ongedaan maken", Style = (Style)Application.Current.Resources["AccentBtn"], Margin = new Thickness(12, 0, 0, 0) };
        btnUndo.Click += (_, _) => _undoCts?.Cancel();
        undoSp.Children.Add(_undoText);
        undoSp.Children.Add(btnUndo);
        _undoBar.Child = undoSp;
        DockPanel.SetDock(_undoBar, Dock.Bottom);
        root.Children.Add(_undoBar);

        _signaturePanel.Background = (Brush)Application.Current.Resources["Panel"];
        _signaturePanel.Child = _signatureText;
        DockPanel.SetDock(_signaturePanel, Dock.Bottom);
        root.Children.Add(_signaturePanel);

        _editor.Background = Brushes.Transparent;
        var editorCard = new Border
        {
            Child = _editor,
            Background = (Brush)Application.Current.Resources["Panel"],
            BorderBrush = (Brush)Application.Current.Resources["Line"],
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(16),
            Margin = new Thickness(12, 0, 12, 8),
            ClipToBounds = true
        };
        root.Children.Add(editorCard);
        return root;
    }

    private static void FillRow(Grid g, string label, UIElement input, UIElement? extra)
    {
        g.Margin = new Thickness(0, 3, 0, 3);
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(85) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var tb = new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center, Opacity = 0.75 };
        Grid.SetColumn(input, 1);
        g.Children.Add(tb);
        g.Children.Add(input);
        if (extra != null) { Grid.SetColumn(extra, 2); g.Children.Add(extra); }
    }

    private static Grid FieldRow(string label, UIElement input, UIElement? extra)
    {
        var g = new Grid();
        FillRow(g, label, input, extra);
        return g;
    }

    private Button FmtBtn(string text, RoutedUICommand cmd, string automationName, FontWeight weight, FontStyle style)
    {
        var b = new Button
        {
            Content = new TextBlock { Text = text, FontWeight = weight, FontStyle = style, TextDecorations = text == "U" ? TextDecorations.Underline : null },
            Command = cmd,
            CommandTarget = _editor,
            Style = (Style)Application.Current.Resources["ToolBtn"],
            Margin = new Thickness(0, 0, 4, 0),
            MinWidth = 30,
            Padding = new Thickness(8, 3, 8, 3)
        };
        AutomationProperties.SetName(b, automationName);
        return b;
    }

    private void AttachSuggest(TextBox box)
    {
        var list = new ListBox
        {
            MaxHeight = 190,
            MinWidth = 300,
            Background = new SolidColorBrush(Color.FromRgb(0x2C, 0x2C, 0x2E)),
            Foreground = (Brush)Application.Current.Resources["Fg"],
            BorderBrush = (Brush)Application.Current.Resources["Line"]
        };
        var popup = new Popup { PlacementTarget = box, Placement = PlacementMode.Bottom, StaysOpen = false, Child = list };
        bool programmatic = false;

        box.TextChanged += (_, _) =>
        {
            if (programmatic || !box.IsKeyboardFocused) return;
            int idx = box.Text.LastIndexOfAny(new[] { ',', ';' });
            var token = box.Text.Substring(idx + 1).Trim();
            if (token.Length < 2) { popup.IsOpen = false; return; }
            List<ContactInfo> hits;
            lock (Db.Contacts)
            {
                hits = Db.Contacts.Where(c => c.Email.Contains(token, StringComparison.OrdinalIgnoreCase) ||
                                              c.Name.Contains(token, StringComparison.OrdinalIgnoreCase)).Take(6).ToList();
            }
            if (hits.Count == 0) { popup.IsOpen = false; return; }
            list.ItemsSource = hits;
            popup.IsOpen = true;
        };
        list.SelectionChanged += (_, _) =>
        {
            if (list.SelectedItem is not ContactInfo c) return;
            int idx = box.Text.LastIndexOfAny(new[] { ',', ';' });
            var prefix = idx >= 0 ? box.Text.Substring(0, idx + 1) + " " : "";
            programmatic = true;
            box.Text = prefix + c.Email + ", ";
            box.CaretIndex = box.Text.Length;
            programmatic = false;
            popup.IsOpen = false;
            list.SelectedItem = null;
            box.Focus();
        };
    }

    public void AttachFiles(IEnumerable<string> paths)
    {
        foreach (var p in paths) AddAttachment(p);
    }

    private void AddAttachment(string path)
    {
        if (!File.Exists(path) || _attachments.Contains(path)) return;
        _attachments.Add(path);
        var fi = new FileInfo(path);
        string size = fi.Length > 1048576 ? (fi.Length / 1048576.0).ToString("0.0") + " MB" : Math.Max(1, fi.Length / 1024) + " KB";
        var btn = new Button
        {
            Content = fi.Name + " (" + size + ")  \u2715",
            Style = (Style)Application.Current.Resources["ToolBtn"],
            Background = (Brush)Application.Current.Resources["Field"],
            Margin = new Thickness(0, 2, 6, 2)
        };
        AutomationProperties.SetName(btn, "Bijlage verwijderen: " + fi.Name);
        btn.Click += (_, _) => { _attachments.Remove(path); _attachPanel.Children.Remove(btn); };
        _attachPanel.Children.Add(btn);
    }

    // ---------- Body conversion ----------

    private (string Plain, string Html) ExtractBody(AccountInfo acc)
    {
        var plain = new TextRange(_editor.Document.ContentStart, _editor.Document.ContentEnd).Text.TrimEnd();
        var sb = new StringBuilder("<div style=\"font-family:'Segoe UI',Arial,sans-serif;font-size:14px\">");
        foreach (var b in _editor.Document.Blocks) BlockToHtml(b, sb);
        if (!string.IsNullOrWhiteSpace(acc.Signature))
        {
            plain += "\n\n-- \n" + acc.Signature;
            sb.Append("<p style=\"margin:12px 0 0 0\">-- <br/>").Append(WebUtility.HtmlEncode(acc.Signature).Replace("\r", "").Replace("\n", "<br/>")).Append("</p>");
        }
        sb.Append("</div>");
        return (plain, sb.ToString());
    }

    private static void BlockToHtml(Block b, StringBuilder sb)
    {
        switch (b)
        {
            case Paragraph p:
                sb.Append("<p style=\"margin:0 0 6px 0\">");
                if (!p.Inlines.Any()) sb.Append("<br/>");
                InlinesToHtml(p.Inlines, sb);
                sb.Append("</p>");
                break;
            case System.Windows.Documents.List l:
            {
                bool numbered = l.MarkerStyle == TextMarkerStyle.Decimal;
                sb.Append(numbered ? "<ol>" : "<ul>");
                foreach (var li in l.ListItems)
                {
                    sb.Append("<li>");
                    foreach (var inner in li.Blocks) BlockToHtml(inner, sb);
                    sb.Append("</li>");
                }
                sb.Append(numbered ? "</ol>" : "</ul>");
                break;
            }
            case Section s:
            {
                bool quote = s.BorderThickness.Left > 0;
                if (quote) sb.Append("<blockquote style=\"margin:4px 0;padding-left:10px;border-left:3px solid #0A84FF;color:#555\">");
                foreach (var inner in s.Blocks) BlockToHtml(inner, sb);
                if (quote) sb.Append("</blockquote>");
                break;
            }
        }
    }

    private static void InlinesToHtml(InlineCollection inlines, StringBuilder sb)
    {
        foreach (var inline in inlines)
        {
            switch (inline)
            {
                case LineBreak:
                    sb.Append("<br/>");
                    break;
                case Run r:
                    WrapInline(r, sb, () => sb.Append(WebUtility.HtmlEncode(r.Text)));
                    break;
                case Span sp:
                    WrapInline(sp, sb, () => InlinesToHtml(sp.Inlines, sb));
                    break;
            }
        }
    }

    private static void WrapInline(Inline i, StringBuilder sb, Action inner)
    {
        var closers = new Stack<string>();
        bool bold = i is Bold || (i.ReadLocalValue(TextElement.FontWeightProperty) is FontWeight fw && fw == FontWeights.Bold);
        bool italic = i is Italic || (i.ReadLocalValue(TextElement.FontStyleProperty) is FontStyle fs && fs == FontStyles.Italic);
        bool underline = i is Underline || i.TextDecorations.Count > 0;
        if (i.ReadLocalValue(TextElement.FontSizeProperty) is double size)
        {
            sb.Append("<span style=\"font-size:").Append(Math.Round(size)).Append("px\">");
            closers.Push("</span>");
        }
        if (bold) { sb.Append("<b>"); closers.Push("</b>"); }
        if (italic) { sb.Append("<i>"); closers.Push("</i>"); }
        if (underline) { sb.Append("<u>"); closers.Push("</u>"); }
        inner();
        while (closers.Count > 0) sb.Append(closers.Pop());
    }

    // ---------- MIME ----------

    private static void AddAddresses(InternetAddressList list, string text)
    {
        foreach (var address in MailInput.ParseRecipients(text))
            list.Add(address);
    }

    private static MimeMessage BuildMime(AccountInfo acc, string to, string cc, string bcc, string subject, string plain, string html,
        string inReplyTo, string references, IEnumerable<string> attachments)
    {
        var msg = new MimeMessage();
        msg.From.Add(new MailboxAddress(acc.DisplayName, acc.Email));
        AddAddresses(msg.To, to);
        AddAddresses(msg.Cc, cc);
        AddAddresses(msg.Bcc, bcc);
        msg.Subject = subject;
        if (!string.IsNullOrEmpty(inReplyTo)) msg.InReplyTo = inReplyTo;
        foreach (var r in references.Split(' ', StringSplitOptions.RemoveEmptyEntries)) msg.References.Add(r);
        var bb = new BodyBuilder { TextBody = plain, HtmlBody = html };
        foreach (var a in MailInput.RequireAttachments(attachments)) bb.Attachments.Add(a);
        msg.Body = bb.ToMessageBody();
        return msg;
    }

    public static MimeMessage BuildScheduledMime(AccountInfo acc, ScheduledMail s) =>
        BuildMime(acc, s.To, s.Cc, s.Bcc, s.Subject, s.PlainBody, s.HtmlBody, s.InReplyTo, s.References, s.AttachmentPaths);

    private MimeMessage BuildCurrent(AccountInfo acc)
    {
        var (plain, html) = ExtractBody(acc);
        return BuildMime(acc, _toBox.Text, _ccBox.Text, _bccBox.Text, _subjectBox.Text, plain, html, _inReplyTo, _references, _attachments);
    }

    private async Task SaveDraftAsync()
    {
        var acc = SelectedAccount;
        if (acc == null) return;
        try
        {
            if (!await _mail.AppendAsync(acc, SpecialFolder.Drafts, "Drafts", BuildCurrent(acc), MessageFlags.Draft | MessageFlags.Seen))
                throw new InvalidOperationException("Geen conceptenmap gevonden.");
            MessageBox.Show("Opgeslagen in Concepten.", "SleekMail");
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Concept bewaren", MessageBoxButton.OK, MessageBoxImage.Warning); }
    }

    private DateTime? ResolveScheduleTime()
    {
        var now = DateTime.Now;
        switch (_scheduleBox.SelectedIndex)
        {
            case 1: return now.AddHours(1);
            case 2:
            {
                var t = now.Date.AddHours(20);
                return t <= now ? t.AddDays(1) : t;
            }
            case 3: return now.Date.AddDays(1).AddHours(8);
            case 4:
            {
                var input = UI.Prompt(this, "Verzenden plannen", "Over hoeveel minuten verzenden?", "30");
                if (input != null && int.TryParse(input.Trim(), out int minutes) && minutes > 0) return now.AddMinutes(minutes);
                return null;
            }
            default: return now;
        }
    }

    private async Task SendOrScheduleAsync()
    {
        if (_sending) return;
        var acc = SelectedAccount;
        if (acc == null) { MessageBox.Show("Voeg eerst een account toe.", "SleekMail"); return; }

        MimeMessage message;
        try
        {
            message = BuildCurrent(acc);
            if (message.To.Count + message.Cc.Count + message.Bcc.Count == 0)
                throw new InvalidOperationException("Vul minstens één geldige ontvanger in.");
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Controleer je bericht", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (_scheduleBox.SelectedIndex > 0)
        {
            var when = ResolveScheduleTime();
            if (when == null) return;
            var item = new ScheduledMail
            {
                AccountId = acc.Id,
                Subject = message.Subject ?? "",
                SendAtUtc = when.Value.ToUniversalTime(),
                HasSnapshot = true
            };
            try
            {
                ScheduledStore.Save(item, message);
                Db.Scheduled.Add(item);
                Db.SaveOrThrow();
            }
            catch (Exception ex)
            {
                Db.Scheduled.Remove(item);
                ScheduledStore.Delete(item);
                MessageBox.Show(ex.Message, "Plannen mislukt", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }
            MessageBox.Show("Bericht ingepland voor " + when.Value.ToString("dd/MM/yyyy HH:mm") + ". Laat SleekMail actief in het systeemvak.", "SleekMail");
            Close();
            return;
        }

        _sending = true;
        _btnSend.IsEnabled = false;
        try
        {
            int delay = Db.Settings.UndoSendSeconds;
            if (delay > 0)
            {
                _undoCts = new CancellationTokenSource();
                _undoBar.Visibility = Visibility.Visible;
                try
                {
                    for (int i = delay; i > 0; i--)
                    {
                        _undoText.Text = "Verzenden over " + i + " s...";
                        await Task.Delay(1000, _undoCts.Token);
                    }
                }
                catch (TaskCanceledException)
                {
                    _undoBar.Visibility = Visibility.Collapsed;
                    // Keep the compose window and editable contents intact.
                    MessageBox.Show("Verzenden ongedaan gemaakt. Je kunt het bericht verder bewerken.", "SleekMail");
                    return;
                }
                _undoBar.Visibility = Visibility.Collapsed;
            }

            await _mail.SendAsync(acc, message);
            _sending = false;
            Close();
        }
        catch (Exception ex)
        {
            _undoBar.Visibility = Visibility.Collapsed;
            MessageBox.Show(ex.Message, "Verzenden mislukt", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            _sending = false;
            _undoCts?.Dispose();
            _undoCts = null;
            _btnSend.IsEnabled = true;
        }
    }
}


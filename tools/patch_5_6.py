import os, re, sys

root = sys.argv[1] if len(sys.argv) > 1 else "."


def P(rel):
    return os.path.join(root, rel.replace("/", os.sep))


def read(rel):
    with open(P(rel), encoding="utf-8", newline="") as f:
        return f.read().replace("\r\n", "\n")


def write(rel, text):
    with open(P(rel), "w", encoding="utf-8", newline="") as f:
        f.write(text)


def rep(rel, old, new, count=1):
    t = read(rel)
    if old not in t:
        sys.exit("niet gevonden in %s: %r" % (rel, old[:70]))
    write(rel, t.replace(old, new, count))


def rx(rel, pattern, new, flags=0):
    t = read(rel)
    r = re.compile(pattern, flags)
    if not r.search(t):
        sys.exit("patroon niet gevonden in %s: %r" % (rel, pattern[:70]))
    write(rel, r.sub(lambda m: new, t, count=1))


# ---- NASA: de oude APOD-sleutel werkt niet betrouwbaar meer; gebruik de NASA Image Library (geen sleutel nodig)
rx("MovingBackground.cs", r'            case "nasa":\n.*?(?=            case "wiki":)', """            case "nasa":
            {
                var topics = new[] { "nebula", "galaxy", "earth from space", "aurora", "hubble", "webb telescope", "milky way", "solar eclipse", "mars surface", "moon surface" };
                foreach (var topic in topics.OrderBy(_ => _rnd.Next()).Take(3))
                {
                    try
                    {
                        var json = await Http.GetStringAsync("https://images-api.nasa.gov/search?media_type=image&page_size=40&year_start=2008&q=" + Uri.EscapeDataString(topic), ct);
                        using var doc = JsonDocument.Parse(json);
                        var found = new List<string>();
                        foreach (var it in doc.RootElement.GetProperty("collection").GetProperty("items").EnumerateArray())
                        {
                            var data = it.GetProperty("data")[0];
                            if (data.GetProperty("media_type").GetString() != "image") continue;
                            var nid = data.GetProperty("nasa_id").GetString();
                            if (string.IsNullOrEmpty(nid) || nid.Contains(' ')) continue;
                            if (it.TryGetProperty("links", out var lk) && lk.GetArrayLength() > 0 && lk[0].TryGetProperty("width", out var lw) && lk[0].TryGetProperty("height", out var lh) && lw.GetInt32() < lh.GetInt32() * 1.2) continue;
                            found.Add("https://images-assets.nasa.gov/image/" + nid + "/" + nid + (uhd ? "~orig.jpg" : "~large.jpg"));
                        }
                        urls.AddRange(found.OrderBy(_ => _rnd.Next()).Take(6));
                    }
                    catch (OperationCanceledException) { throw; }
                    catch { }
                }
                break;
            }
""", re.S)
rep("MovingBackground.cs", "var bytes = await Http.GetByteArrayAsync(url, ct);", """byte[] bytes;
            try { bytes = await Http.GetByteArrayAsync(url, ct); }
            catch (OperationCanceledException) { throw; }
            catch when (url.Contains("~orig.")) { bytes = await Http.GetByteArrayAsync(url.Replace("~orig.", "~large."), ct); }""")
rep("MovingBackground.cs", "var h = new HttpClient { Timeout = TimeSpan.FromSeconds(45) };", "var h = new HttpClient { Timeout = TimeSpan.FromSeconds(120), MaxResponseContentBufferSize = 40_000_000 };")

# ---- voorbeeldtekst zonder html-resten (bv. "<!doctype html>")
rep("Cache.cs", "    public string Initial =>", r"""    public string PreviewClean
    {
        get
        {
            var p = Preview ?? "";
            if (p.IndexOf('<') >= 0)
            {
                p = System.Text.RegularExpressions.Regex.Replace(p, @"<(style|script)[^>]*>.*?</\1>|<!--.*?-->|<[^>]+>|<[^>]*$", " ", System.Text.RegularExpressions.RegexOptions.Singleline | System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                p = System.Net.WebUtility.HtmlDecode(p);
            }
            p = System.Text.RegularExpressions.Regex.Replace(p, @"\s+", " ").Trim();
            return p.Length > 220 ? p.Substring(0, 220) : p;
        }
    }
    public string Initial =>""")
rep("MainWindow.xaml", '<TextBlock Text="{Binding Preview}" Opacity="0.64"', '<TextBlock Text="{Binding PreviewClean}" Opacity="0.64"')

# ---- leesvenster: kleinere, afgeronde kop als kaart; afgeronde pagina
rep("MainWindow.xaml", '<Border x:Name="HeaderCard" DockPanel.Dock="Top" Padding="30,12,30,20" Visibility="Collapsed" BorderBrush="{DynamicResource Line}" BorderThickness="0,0,0,1">', '<Border x:Name="HeaderCard" DockPanel.Dock="Top" Padding="22,14,22,14" Margin="6,0,10,10" CornerRadius="18" Background="{DynamicResource Overlay}" Visibility="Collapsed" BorderBrush="{DynamicResource Line}" BorderThickness="1">')
rep("MainWindow.xaml", 'FontSize="23" FontWeight="SemiBold" TextWrapping="Wrap" Margin="0,0,0,18"', 'FontSize="19" FontWeight="SemiBold" TextWrapping="Wrap" Margin="0,0,0,12"')
rep("MainWindow.xaml", 'Width="40" Height="40"', 'Width="36" Height="36"', 2)
rep("MainWindow.xaml", 'CornerRadius="20" Background="{DynamicResource Accent}"', 'CornerRadius="18" Background="{DynamicResource Accent}"')
rep("MainWindow.xaml", '<wv2:WebView2 x:Name="ReaderView" />', '<wv2:WebView2 x:Name="ReaderView" Margin="6,0,10,16" />')
rep("MainWindow.xaml.cs", "html,body{margin:0;background:transparent;", "html,body{margin:0;background:transparent!important;")
rep("MainWindow.xaml.cs", "body{padding:18px 20px}.paper{background:#fff;color:#1d1d1f;border-radius:16px;", "body{padding:6px 12px 24px}.paper{background:#fff;color:#1d1d1f;border-radius:20px;")
rep("UI.cs", "el.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(ms)) { EasingFunction = ease });\n    }\n\n    public static TextBlock Glyph", """var fa = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(ms)) { EasingFunction = ease };
        fa.Completed += (_, _) => { el.BeginAnimation(UIElement.OpacityProperty, null); el.Opacity = 1; el.RenderTransform = Transform.Identity; };
        el.BeginAnimation(UIElement.OpacityProperty, fa);
    }

    public static TextBlock Glyph""")

# ---- zijbalk als afgeronde kaart, filters die wrappen, meer lucht rond alles
rep("MainWindow.xaml", '<DockPanel Grid.Column="0" Background="{DynamicResource Side}">', '<Border Grid.Column="0" Background="{DynamicResource Side}" CornerRadius="18" BorderBrush="{DynamicResource Line}" BorderThickness="1" Margin="0,0,0,16" ClipToBounds="True"><DockPanel>')
rx("MainWindow.xaml", r'(</DockPanel>)(\s*<Thumb Grid\.Column="1")', '</DockPanel></Border>\n            <Thumb Grid.Column="1"')
rep("MainWindow.xaml", 'Background="Transparent" BorderThickness="0" Margin="12,4,12,6"', 'Background="Transparent" BorderThickness="0" Margin="12,4,12,6" ScrollViewer.HorizontalScrollBarVisibility="Disabled"')
rep("MainWindow.Mail.cs", '        BtnCopyAddr.ToolTip = "Afzenderadres kopiëren";', '        BtnCopyAddr.ToolTip = "Afzenderadres kopiëren";\n        if (_contentGrid != null) _contentGrid.Margin = new Thickness(12, 12, 0, 0);')
rep("SleekMail.csproj", "<Version>5.4.1</Version>", "<Version>5.4.2</Version>")
print("patch 5.6 toegepast")

import os, sys

root = sys.argv[1] if len(sys.argv) > 1 else "."


def P(rel):
    return os.path.join(root, rel.replace("/", os.sep))


def read(rel):
    with open(P(rel), encoding="utf-8", newline="") as f:
        return f.read().replace("\r\n", "\n")


def write(rel, text):
    with open(P(rel), "w", encoding="utf-8", newline="") as f:
        f.write(text)


def fail(msg):
    sys.exit(msg)


def delete(rel):
    if os.path.exists(P(rel)):
        os.remove(P(rel))


def rep(rel, old, new, count=1):
    t = read(rel)
    if old not in t:
        fail("niet gevonden in %s: %r" % (rel, old[:70]))
    write(rel, t.replace(old, new, count))


def dropline(rel, needle):
    lines = read(rel).split("\n")
    keep = [l for l in lines if needle not in l]
    if len(keep) == len(lines):
        fail("regel niet gevonden in %s: %r" % (rel, needle))
    write(rel, "\n".join(keep))


def cut(rel, start, end, keep_end=False):
    t = read(rel)
    i = t.find(start)
    if i < 0:
        fail("start niet gevonden in %s: %r" % (rel, start[:70]))
    j = t.find(end, i + len(start))
    if j < 0:
        fail("einde niet gevonden in %s: %r" % (rel, end[:70]))
    write(rel, t[:i] + t[j if keep_end else j + len(end):])


def cut_element(rel, anchor, open_tok, close_tok):
    t = read(rel)
    a = t.find(anchor)
    if a < 0:
        fail("anker niet gevonden in %s: %r" % (rel, anchor))
    i = t.rfind(open_tok, 0, a)
    j = t.find(close_tok, a)
    if i < 0 or j < 0:
        fail("element niet gevonden in %s" % rel)
    write(rel, t[:i].rstrip(" \t") + t[j + len(close_tok):])


# ---- 1. Foto's en Drive verwijderen
for f in ["PhotosWindow", "PhotosView", "PhotoViewer", "Photos", "ThumbRowControl", "HoverPreview",
          "CloudBrowserWindow", "CloudProviders", "PUI"]:
    delete(f + ".cs")

cut_element("MainWindow.xaml", 'x:Name="BtnPhotos"', "<Border", "</Border>")
dropline("MainWindow.xaml.cs", 'new("Google Drive openen"')
dropline("MainWindow.xaml.cs", 'new("Foto\'s openen"')
dropline("MainWindow.BrowserTabs.cs", "public void ShowPhotosFromPalette()")
dropline("MainWindow.Extras.cs", "private PhotosWindow? _photosWin;")
dropline("MainWindow.Extras.cs", "standalone sections: photos, Google Drive")
cut("MainWindow.Extras.cs", "    public void OpenPhotos()", 'MessageBox.Show(ex.Message, "Google Drive"); }\n    }\n')
for n in ["BtnPhotos.Content", "BtnDrive.Content", "BtnPhotos.ToolTip", "BtnDrive.ToolTip", "OpenPhotos(); return Done();"]:
    dropline("MainWindow.Extras.cs", n)
rep("ShortcutsWindow.cs", ' ("Ctrl Shift P", "Foto\'s openen"),', "")
cut("ShortcutsWindow.cs", ',\n        ("Foto\'s", new[]', "\n        })")
for n in ["HoverSpeed", "HoverStrength", "HoverOpacity", "HoverColor", "PhotoGap", "PhotoRadius", "SlideshowSeconds",
          "CloudView", "GoogleDriveToken2", "PhotoRoot", "PhotoTarget", "PhotoMode", "PhotoFavs"]:
    dropline("Models.cs", " " + n + " { get; set; }")
cut("LegacyMigration.cs", 'if (root.TryGetProperty("PhotoFavs"', "data.PhotoFavs.Add(s);\n")
for n in ["s.PhotoRoot", "s.PhotoTarget", "s.PhotoMode"]:
    dropline("LegacyMigration.cs", n)
for n in ['new("photos.', 'new("drive.', 'new("app.hiResThumbs"']:
    while True:
        try:
            dropline("Experimental.cs", n)
        except SystemExit:
            break

dropline("SettingsWindow.cs", 'AddPage("Foto\'s en Drive"')
cut("SettingsWindow.cs", "    // --- Foto's en Drive\n    private UIElement BuildPhotosPage()", "        page.Children.Add(BuildHoverCard());\n        return page;\n    }\n")
cut("SettingsWindow.cs", "    private static Border BuildHoverCard()", 'Heropen deze pagina om de schuifjes bij te werken.", "SleekMail");\n            }));\n    }\n')
cut("SettingsWindow.cs", "        var thumbLabel = new TextBlock", "        });\n")
dropline("SettingsWindow.cs", "var row2 = new StackPanel")
dropline("SettingsWindow.cs", "row2.Children.Add(clearThumbs)")
rep("SettingsWindow.cs", 'Card("Cache", row1, row2)', 'Card("Cache", row1)')
cut("SettingsWindow.cs", "    private static string[] ThumbDirs()", "try { Directory.Delete(d, true); } catch { }\n    }\n")
cut("SettingsWindow.cs", '["Foto\'s"] = ', '["E-mail"]', keep_end=True)
cut("SettingsWindow.cs", ', ["Drive"] = ', "\n    };", keep_end=True)
cut("SettingsWindow.cs", '["Foto\'s – weergave"]', '["Experimenteel"]', keep_end=True)
rep("SettingsWindow.cs", "GoogleDriveToken2 = Db.Settings.GoogleDriveToken2, ", "")
for n in ["Foto", "foto", "Drive", "Diavoor", "diavoor", "Miniatuur", "miniatur", "HEIC", "Wolk", "wolk", "Bibliotheek", "ALBUM"]:
    while True:
        try:
            dropline("Loc.cs", n)
        except SystemExit:
            break

# ---- 2. E-mailtab: groepen per datum, teller, ontvangers, leestijd, adres kopieren
rep("Cache.cs", 'return "gisteren";', 'return Loc.T("gisteren");')
rep("Cache.cs", 'CultureInfo.GetCultureInfo("nl-BE")', "CultureInfo.CurrentCulture")
rep("Cache.cs", "    public string Initial =>", '''    public string DateGroup
    {
        get
        {
            var d = DateLocal.Date;
            var today = DateTime.Today;
            if (d >= today) return Loc.T("Vandaag");
            if (d == today.AddDays(-1)) return Loc.T("Gisteren");
            double days = (today - d).TotalDays;
            if (days < 7) return Loc.T("Deze week");
            if (days < 14) return Loc.T("Vorige week");
            if (d.Year == today.Year && d.Month == today.Month) return Loc.T("Eerder deze maand");
            if (d.Year == today.Year)
            {
                var m = d.ToString("MMMM", CultureInfo.CurrentCulture);
                return m.Length > 0 ? char.ToUpper(m[0]) + m.Substring(1) : m;
            }
            return d.Year.ToString();
        }
    }
    public string Initial =>''')
rep("Models.cs", '    public string Language { get; set; } = "nl";', '    public string Language { get; set; } = "nl";\n    public bool GroupByDate { get; set; } = true;')
rep("MainWindow.xaml", 'VirtualizingPanel.VirtualizationMode="Recycling"', 'VirtualizingPanel.VirtualizationMode="Recycling" VirtualizingPanel.IsVirtualizingWhenGrouping="True"')
rep("MainWindow.xaml", "</ListBox.ItemTemplate>", '''</ListBox.ItemTemplate>
                        <ListBox.GroupStyle>
                            <GroupStyle>
                                <GroupStyle.HeaderTemplate>
                                    <DataTemplate>
                                        <TextBlock Text="{Binding Name}" FontSize="11" FontWeight="SemiBold" Opacity="0.55" Margin="16,12,0,4" />
                                    </DataTemplate>
                                </GroupStyle.HeaderTemplate>
                            </GroupStyle>
                        </ListBox.GroupStyle>''')
rep("MainWindow.xaml", '<ListBox x:Name="MsgList"', '<TextBlock x:Name="TxtListInfo" Tag="noloc" DockPanel.Dock="Top" Opacity="0.55" FontSize="11.5" Margin="16,0,14,2" />\n                    <ListBox x:Name="MsgList"')
rep("MainWindow.xaml", '<TextBlock x:Name="TxtDate" Tag="noloc" Opacity="0.6" FontSize="12" />', '<TextBlock x:Name="TxtDate" Tag="noloc" Opacity="0.6" FontSize="12" />\n                            <TextBlock x:Name="TxtTo" Tag="noloc" Opacity="0.6" FontSize="12" TextTrimming="CharacterEllipsis" Margin="0,2,0,0" />')
rep("MainWindow.xaml", '</Grid.ColumnDefinitions>\n                            <Button x:Name="BtnAvatar"', '<ColumnDefinition Width="Auto" />\n                            </Grid.ColumnDefinitions>\n                            <Button x:Name="BtnAvatar"')
rep("MainWindow.xaml", 'Click="BtnLoadRemote_Click" VerticalAlignment="Center" />', 'Click="BtnLoadRemote_Click" VerticalAlignment="Center" />\n                            <Button x:Name="BtnCopyAddr" Grid.Column="3" Style="{StaticResource ToolBtn}" Padding="9,6,9,6" VerticalAlignment="Center" Click="BtnCopyAddr_Click" AutomationProperties.Name="Afzenderadres kopiëren" />')
rep("MainWindow.xaml.cs", "MsgList.ItemsSource = _messages;", "MsgList.ItemsSource = _messages;\n        ApplyGrouping();", 2)
rep("MainWindow.xaml.cs", 'CultureInfo.GetCultureInfo("nl-BE"));\n        AttachmentChips.Children.Clear();', 'CultureInfo.CurrentCulture);\n        TxtTo.Text = "";\n        AttachmentChips.Children.Clear();')
rep("MainWindow.xaml.cs", "            _selectedMime = mime;\n\n            if (msg.Unread)", "            _selectedMime = mime;\n            ShowRecipients(mime, msg);\n\n            if (msg.Unread)")
rep("MainWindow.xaml.cs", "        finally { _suppressSelect = false; }\n    }\n\n    private void SearchBox_TextChanged", "        finally { _suppressSelect = false; }\n        UpdateListInfo(target);\n    }\n\n    private void SearchBox_TextChanged")
rep("MainWindow.BrowserTabs.cs", 'CultureInfo.GetCultureInfo("nl-BE")', "CultureInfo.CurrentCulture")
rep("MainWindow.Extras.cs", "    private void InitSectionButtons()\n    {", "    private void InitSectionButtons()\n    {\n        InitMailExtras();")
rep("SettingsWindow.cs", '                Toggle("Verwijderen bevestigen", s.ConfirmDelete, v => s.ConfirmDelete = v),\n                new Border()),', '                Toggle("Verwijderen bevestigen", s.ConfirmDelete, v => s.ConfirmDelete = v),\n                Toggle("Berichten groeperen op datum", s.GroupByDate, v => { s.GroupByDate = v; _main.ApplyGrouping(); })),')
rep("ComposeWindow.cs", 'XmlLanguage.GetLanguage("nl-BE")', 'XmlLanguage.GetLanguage(Loc.Lang == "en" ? "en-GB" : Loc.Lang == "fr" ? "fr-FR" : "nl-BE")', 2)
rep("Loc.cs", ')\n    };\n\n    private static readonly (Regex Rx', '''),
        ["Vandaag"] = ("Today", "Aujourd'hui"),
        ["Gisteren"] = ("Yesterday", "Hier"),
        ["gisteren"] = ("yesterday", "hier"),
        ["Deze week"] = ("This week", "Cette semaine"),
        ["Vorige week"] = ("Last week", "La semaine dernière"),
        ["Eerder deze maand"] = ("Earlier this month", "Plus tôt ce mois-ci"),
        ["bericht"] = ("message", "message"),
        ["berichten"] = ("messages", "messages"),
        ["ongelezen"] = ("unread", "non lus"),
        ["min lezen"] = ("min read", "min de lecture"),
        ["Aan:"] = ("To:", "À :"),
        ["Adres gekopieerd"] = ("Address copied", "Adresse copiée"),
        ["Afzenderadres kopiëren"] = ("Copy sender address", "Copier l'adresse de l'expéditeur"),
        ["Berichten groeperen op datum"] = ("Group messages by date", "Grouper les messages par date")
    };

    private static readonly (Regex Rx''')
rep("SleekMail.csproj", "<Version>5.2.0</Version>", "<Version>5.3.0</Version>")
rep("Setup/SleekMail.Setup.csproj", "<Version>5.2.0</Version>", "<Version>5.3.0</Version>")
print("patch toegepast")

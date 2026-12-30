using System.Collections.Generic;

namespace SleekMail;

public record ExpFeature(string Id, string Group, string Title, string Description, bool Default);

/// <summary>Experimental / optional features that can be switched on or off in Instellingen &gt; Experimenteel.</summary>
public static class Experimental
{
    private static readonly object Gate = new();

    public static readonly ExpFeature[] All =
    {
        new("mail.rowNudge", "E-mail", "Rij schuift op bij hover", "Een bericht in de lijst schuift een paar pixels op onder de muis.", false),
        new("mail.rowTooltip", "E-mail", "Voorbeeldtekst als tooltip", "Toont afzender, onderwerp en begin van het bericht bij hover.", false),
        new("mail.rowFadeIn", "E-mail", "Rijen faden in", "Nieuwe rijen in de lijst verschijnen met een zachte overgang.", false),
        new("mail.headerSlide", "E-mail", "Berichtkop schuift in", "De kop (onderwerp en afzender) schuift in bij een nieuw bericht.", false),
        new("mail.actionToasts", "E-mail", "Melding na acties", "Korte melding na archiveren, verwijderen, vlag en gelezen/ongelezen.", false),
        new("mail.titleUnread", "E-mail", "Ongelezen in venstertitel", "Toont (3) SleekMail wanneer er ongelezen berichten zijn.", false),
        new("mail.inboxZeroToast", "E-mail", "Melding bij Inbox zero", "Kort bericht wanneer je alles hebt gelezen.", true),
        new("mail.inboxZeroConfetti", "E-mail", "Confetti bij Inbox zero", "Feestelijke confetti wanneer je alles hebt gelezen.", false),
        new("mail.inboxZeroSound", "E-mail", "Geluidje bij Inbox zero", "Speelt een systeemgeluid bij Inbox zero.", false),
        new("mail.greeting", "E-mail", "Begroeting in lege leesweergave", "Goedemorgen/-middag/-avond in plaats van 'Geen bericht geselecteerd'.", false),
        new("mail.senderMarquee", "E-mail", "Afzendernaam loopt als lopende band", "Een lange afzendernaam schuift als een lopende band wanneer de actieknoppen hem bedekken.", false),
        new("mail.typeToSearch", "E-mail", "Typ om te zoeken", "Begin met typen in de lijst om meteen in het zoekveld te beginnen.", false),
        new("app.movingBackground", "Algemeen", "Bewegende achtergrond", "Rustige bewegende foto's achter de app, met zachte vervaging. Alle opties staan onder Instellingen > Bewegende achtergrond.", false),
        new("app.smoothScroll", "Algemeen", "Vloeiend scrollen", "Wielscrollen met versnelling en uitloop overal in de app.", false),
        new("app.autoHideScrollbars", "Algemeen", "Scrollbalken automatisch verbergen", "Uit = scrollbalken blijven zichtbaar.", false),
        new("app.sidebarAnim", "Algemeen", "Zijbalk schuift open/dicht", "Animatie bij Ctrl+B.", true),
        new("app.toastOnTheme", "Algemeen", "Melding bij thema-wissel", "Korte melding wanneer thema, glas of accentkleur verandert.", false),
        new("app.dropFilesCompose", "Algemeen", "Bestanden slepen = nieuw bericht", "Sleep bestanden op het venster om ze als bijlage te mailen.", true),
        new("app.rememberTab", "Algemeen", "Laatste mailbox onthouden", "Start in de mailbox-tab die je het laatst gebruikte.", false),
        new("app.tabFadeClose", "Algemeen", "Tabs faden uit bij sluiten", "Animatie bij het sluiten van een tab.", true),
        new("app.tabDoubleClickNew", "Algemeen", "Dubbelklik op tabbalk = nieuw tabblad", "Dubbelklik op een lege plek in de tabbalk.", true),
        new("app.windowFade", "Algemeen", "Vensters faden in", "Zachte overgang bij het openen van vensters.", true),
        new("app.themeCrossfade", "Algemeen", "Overgang bij thema-wissel", "Korte fade wanneer het thema verandert.", true),
        new("app.frame120", "Algemeen", "Tot 120 beelden per seconde", "Hoger frame-plafond voor animaties (herstart nodig).", false),
        new("app.taskbarBadge", "Algemeen", "Ongelezen-badge op de taakbalk", "Toont het aantal ongelezen berichten als rode badge op het taakbalkpictogram.", true),
        new("app.trayUnread", "Algemeen", "Ongelezen in systeemvak-tooltip", "De tooltip van het systeemvakpictogram toont het aantal ongelezen berichten.", true),
    };

    private static readonly Dictionary<string, bool> Defaults = All.ToDictionary(f => f.Id, f => f.Default);

    public static bool On(string id)
    {
        lock (Gate)
        {
            if (Db.Settings.Exp.TryGetValue(id, out var v)) return v;
            return Defaults.TryGetValue(id, out var d) && d;
        }
    }

    public static void Set(string id, bool value)
    {
        lock (Gate) { Db.Settings.Exp[id] = value; }
        Db.Save();
    }

    public static void ResetAll()
    {
        lock (Gate) { Db.Settings.Exp.Clear(); }
        Db.Save();
    }

    public static void SetAll(bool value)
    {
        lock (Gate) { foreach (var f in All) Db.Settings.Exp[f.Id] = value; }
        Db.Save();
    }
}


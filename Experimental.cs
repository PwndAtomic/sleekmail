using System.Collections.Generic;

namespace SleekMail;

public record ExpFeature(string Id, string Group, string Title, string Description, bool Default);

/// <summary>Experimental / optional features that can be switched on or off in Instellingen &gt; Experimenteel.</summary>
public static class Experimental
{
    private static readonly object Gate = new();

    public static readonly ExpFeature[] All =
    {
        new("photos.hoverLift", "Foto's", "Foto tilt op bij hover", "De foto onder de muis wordt iets groter, met een zachte waas eromheen.", true),
        new("photos.hoverRing", "Foto's", "Lichte rand bij hover", "Een dunne lichte rand rond de foto onder de muis.", true),
        new("photos.hoverHeart", "Foto's", "Hartje voor snel favoriet", "Hartje rechtsonder bij hover; klikken zet de foto in Favorieten.", true),
        new("photos.hoverDate", "Foto's", "Datum tonen bij hover", "Toont de datum van de foto onder de muis.", false),
        new("photos.hoverName", "Foto's", "Bestandsnaam tonen bij hover", "Toont de bestandsnaam van de foto onder de muis.", false),
        new("photos.fadeIn", "Foto's", "Miniaturen faden in", "Miniaturen verschijnen met een zachte overgang.", true),
        new("photos.roundCorners", "Foto's", "Afgeronde hoeken", "Uit = vrijwel rechte hoeken.", true),
        new("photos.videoBadge", "Foto's", "Video-badge", "Toont een afspeel-badge op video's.", true),
        new("photos.cloudBadge", "Foto's", "Wolk-badge", "Toont een wolkje bij foto's die nog niet gedownload zijn.", true),
        new("photos.ctrlWheelZoom", "Foto's", "Ctrl + wiel = miniatuurgrootte", "Zoomt het raster en houdt je scrollpositie vast.", true),
        new("photos.spaceQuickLook", "Foto's", "Spatie opent foto onder de muis", "Snel bekijken met de spatiebalk.", true),
        new("photos.viewerZoomAnim", "Foto's", "Vloeiend zoomen in de viewer", "Zoomt animerend naar de muisaanwijzer.", true),
        new("photos.viewerFadeIn", "Foto's", "Viewer fade in/uit", "De foto-viewer verschijnt en verdwijnt met een overgang.", true),
        new("photos.selectionTitle", "Foto's", "Selectieteller in venstertitel", "Toont '3 geselecteerd' in de titel van het Foto's-venster.", false),
        new("photos.liveWatch", "Foto's", "Map automatisch volgen", "Nieuwe foto's van iCloud verschijnen vanzelf.", true),
        new("photos.hoverImageZoom", "Foto's", "Foto zoomt mee bij hover", "De afbeelding zelf zoomt een beetje in terwijl de foto omhoog komt.", true),
        new("photos.hoverDimOthers", "Foto's", "Andere foto's dimmen bij hover", "De overige foto's in de rij worden zachter terwijl één foto omhoog is.", false),
        new("photos.fileTypeBadge", "Foto's", "Bestandstype-badge", "Toont een klein label (PNG, HEIC, MOV…) op foto's die geen JPG zijn.", false),
        new("photos.hoverHandCursor", "Foto's", "Handje als muisaanwijzer", "De muisaanwijzer wordt een handje boven een foto.", true),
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
        new("mail.senderMarquee", "E-mail", "Afzendernaam loopt als lopende band", "Een lange afzendernaam schuift als een lopende band wanneer de actieknoppen hem bedekken.", true),
        new("mail.typeToSearch", "E-mail", "Typ om te zoeken", "Begin met typen in de lijst om meteen in het zoekveld te beginnen.", false),
        new("app.smoothScroll", "Algemeen", "Vloeiend scrollen", "Wielscrollen met versnelling en uitloop overal in de app.", true),
        new("app.autoHideScrollbars", "Algemeen", "Scrollbalken automatisch verbergen", "Uit = scrollbalken blijven zichtbaar.", true),
        new("app.sidebarAnim", "Algemeen", "Zijbalk schuift open/dicht", "Animatie bij Ctrl+B.", true),
        new("app.toastOnTheme", "Algemeen", "Melding bij thema-wissel", "Korte melding wanneer thema, glas of accentkleur verandert.", false),
        new("app.dropFilesCompose", "Algemeen", "Bestanden slepen = nieuw bericht", "Sleep bestanden op het venster om ze als bijlage te mailen.", true),
        new("app.rememberTab", "Algemeen", "Laatste mailbox onthouden", "Start in de mailbox-tab die je het laatst gebruikte.", false),
        new("app.tabFadeClose", "Algemeen", "Tabs faden uit bij sluiten", "Animatie bij het sluiten van een tab.", true),
        new("app.tabDoubleClickNew", "Algemeen", "Dubbelklik op tabbalk = nieuw tabblad", "Dubbelklik op een lege plek in de tabbalk.", true),
        new("app.windowFade", "Algemeen", "Vensters faden in", "Zachte overgang bij het openen van vensters.", true),
        new("app.themeCrossfade", "Algemeen", "Overgang bij thema-wissel", "Korte fade wanneer het thema verandert.", true),
        new("app.hiResThumbs", "Algemeen", "Miniaturen in hoge resolutie", "Uit = maximaal 320 px (minder geheugen op 4K-schermen).", true),
        new("app.frame120", "Algemeen", "Tot 120 beelden per seconde", "Hoger frame-plafond voor animaties (herstart nodig).", true),
        new("app.taskbarBadge", "Algemeen", "Ongelezen-badge op de taakbalk", "Toont het aantal ongelezen berichten als rode badge op het taakbalkpictogram.", true),
        new("app.trayUnread", "Algemeen", "Ongelezen in systeemvak-tooltip", "De tooltip van het systeemvakpictogram toont het aantal ongelezen berichten.", true),
        new("drive.thumbs", "Drive", "Miniaturen in Drive", "Uit = alleen pictogrammen (minder dataverkeer).", true)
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

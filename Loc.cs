using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Markup;

namespace SleekMail;

/// <summary>Simple runtime translation (Dutch is the source language) for Dutch, English and French.</summary>
public static class Loc
{
    public static string Lang { get; private set; } = "nl";

    public static readonly (string Text, string Value)[] Languages = { ("Nederlands", "nl"), ("English", "en"), ("Français", "fr") };

    private static readonly Dictionary<string, (string En, string Fr)> D = new()
    {
        ["Accent"] = ("Accent", "Accent"),
        ["Accentkleur"] = ("Accent colour", "Couleur d'accent"),
        ["Account"] = ("Account", "Compte"),
        ["Account bewerken"] = ("Edit account", "Modifier le compte"),
        ["Account opgeslagen."] = ("Account saved.", "Compte enregistré."),
        ["Account toevoegen"] = ("Add account", "Ajouter un compte"),
        ["Account toevoegen..."] = ("Add account...", "Ajouter un compte..."),
        ["Account verwijderen"] = ("Remove account", "Supprimer le compte"),
        ["Accounts"] = ("Accounts", "Comptes"),
        ["Afdrukken"] = ("Print", "Imprimer"),
        ["Afmelden voor deze nieuwsbrief"] = ("Unsubscribe from this newsletter", "Se désabonner de cette newsletter"),
        ["Afsluiten"] = ("Quit", "Quitter"),
        ["Afzender"] = ("Sender", "Expéditeur"),
        ["Afzender blokkeren"] = ("Block sender", "Bloquer l'expéditeur"),
        ["Algemeen"] = ("General", "Général"),
        ["Alle"] = ("All", "Tous"),
        ["Alle accounts"] = ("All accounts", "Tous les comptes"),
        ["Alle postvakken"] = ("All mailboxes", "Toutes les boîtes"),
        ["Allen beantwoorden"] = ("Reply all", "Répondre à tous"),
        ["Allen beantwoorden (Ctrl+Shift+R)"] = ("Reply all (Ctrl+Shift+R)", "Répondre à tous (Ctrl+Maj+R)"),
        ["Alles"] = ("Everything", "Tout"),
        ["Alles aan"] = ("All on", "Tout activer"),
        ["Alles uit"] = ("All off", "Tout désactiver"),
        ["Alles als gelezen"] = ("Mark all as read", "Tout marquer comme lu"),
        ["Alles als gelezen gemarkeerd"] = ("All marked as read", "Tout marqué comme lu"),
        ["Alles als gelezen markeren"] = ("Mark all as read", "Tout marquer comme lu"),
        ["Alles in deze map als gelezen markeren"] = ("Mark everything in this folder as read", "Marquer tout le dossier comme lu"),
        ["Alles selecteren"] = ("Select all", "Tout sélectionner"),
        ["Alles staat aan. Heropen deze pagina om de schakelaars bij te werken."] = ("Everything is on. Reopen this page to refresh the switches.", "Tout est activé. Rouvrez cette page pour actualiser les commutateurs."),
        ["Alles staat uit. Heropen deze pagina om de schakelaars bij te werken."] = ("Everything is off. Reopen this page to refresh the switches.", "Tout est désactivé. Rouvrez cette page pour actualiser les commutateurs."),
        ["Altijd"] = ("Always", "Toujours"),
        ["Aangepast (minuten)..."] = ("Custom (minutes)...", "Personnalisé (minutes)..."),
        ["Animaties verminderen (herstart nodig)"] = ("Reduce animations (restart needed)", "Réduire les animations (redémarrage requis)"),
        ["Annuleren"] = ("Cancel", "Annuler"),
        ["Antwoorden naar"] = ("Reply to", "Répondre à"),
        ["Antwoordtekst (bij automatisch antwoorden)"] = ("Reply text (for automatic replies)", "Texte de réponse (réponses automatiques)"),
        ["Archiveren"] = ("Archive", "Archiver"),
        ["Archiveren (Ctrl+E)"] = ("Archive (Ctrl+E)", "Archiver (Ctrl+E)"),
        ["Automatisch antwoord"] = ("Automatic reply", "Réponse automatique"),
        ["Automatisch antwoord inschakelen"] = ("Enable automatic reply", "Activer la réponse automatique"),
        ["Automatisch antwoorden"] = ("Automatic replies", "Réponses automatiques"),
        ["Automatiseringsregels"] = ("Automation rules", "Règles d'automatisation"),
        ["Beantwoorden"] = ("Reply", "Répondre"),
        ["Beantwoorden (Ctrl+R)"] = ("Reply (Ctrl+R)", "Répondre (Ctrl+R)"),
        ["Bericht in nieuw tabblad"] = ("Message in new tab", "Message dans un nouvel onglet"),
        ["Bericht in nieuw tabblad openen"] = ("Open message in new tab", "Ouvrir le message dans un nouvel onglet"),
        ["Bericht verwijderen?"] = ("Delete message?", "Supprimer le message ?"),
        ["Berichten"] = ("Messages", "Messages"),
        ["Berichten synchroniseren (nieuwste)"] = ("Messages to sync (newest)", "Messages à synchroniser (récents)"),
        ["Berichten tonen in lijst"] = ("Messages shown in list", "Messages affichés dans la liste"),
        ["Berichtenlijst"] = ("Message list", "Liste des messages"),
        ["Berichttekst"] = ("Message body", "Corps du message"),
        ["Bestanden uploaden"] = ("Upload files", "Téléverser des fichiers"),
        ["Bevat tekst"] = ("Contains text", "Contient le texte"),
        ["Bezig met verbinden..."] = ("Connecting...", "Connexion..."),
        ["Bibliotheek"] = ("Library", "Bibliothèque"),
        ["Bijlage"] = ("Attachment", "Pièce jointe"),
        ["Bijlage openen"] = ("Open attachment", "Ouvrir la pièce jointe"),
        ["Bijlage toegevoegd aan nieuw bericht"] = ("Attachment added to new message", "Pièce jointe ajoutée au nouveau message"),
        ["Bijlage toevoegen"] = ("Add attachment", "Ajouter une pièce jointe"),
        ["Bijlagen"] = ("Attachments", "Pièces jointes"),
        ["Bijlagen opslaan"] = ("Save attachments", "Enregistrer les pièces jointes"),
        ["Blauw"] = ("Blue", "Bleu"),
        ["Bureaubladwidget tonen"] = ("Show desktop widget", "Afficher le widget de bureau"),
        ["Cache"] = ("Cache", "Cache"),
        ["Cache gewist. Mappen worden opnieuw gesynchroniseerd."] = ("Cache cleared. Folders will be synced again.", "Cache vidé. Les dossiers vont être resynchronisés."),
        ["Cache wissen"] = ("Clear cache", "Vider le cache"),
        ["Commandopalet"] = ("Command palette", "Palette de commandes"),
        ["Commandopalet zoeken"] = ("Search commands", "Rechercher des commandes"),
        ["Compact"] = ("Compact", "Compact"),
        ["Concept bewaren"] = ("Save draft", "Enregistrer le brouillon"),
        ["Contact opgeslagen voor automatisch aanvullen."] = ("Contact saved for autocomplete.", "Contact enregistré pour la saisie automatique."),
        ["Contact opslaan"] = ("Save contact", "Enregistrer le contact"),
        ["Contactkaart"] = ("Contact card", "Fiche contact"),
        ["Contactkaart openen"] = ("Open contact card", "Ouvrir la fiche contact"),
        ["Cyaan"] = ("Cyan", "Cyan"),
        ["Dagen"] = ("Days", "Jours"),
        ["Datum"] = ("Date", "Date"),
        ["Deze afbeelding kan niet worden geladen."] = ("This image can't be loaded.", "Impossible de charger cette image."),
        ["Deze lijst"] = ("This list", "Cette liste"),
        ["Diavoorstelling (spatie)"] = ("Slideshow (space)", "Diaporama (espace)"),
        ["Dit bericht heeft geen bijlagen."] = ("This message has no attachments.", "Ce message n'a pas de pièces jointes."),
        ["Doelmap (bij verplaatsen)"] = ("Target folder (when moving)", "Dossier cible (déplacement)"),
        ["Domein"] = ("Domain", "Domaine"),
        ["Donker"] = ("Dark", "Sombre"),
        ["Doorsturen"] = ("Forward", "Transférer"),
        ["Doorsturen (Ctrl+Shift+F)"] = ("Forward (Ctrl+Shift+F)", "Transférer (Ctrl+Maj+F)"),
        ["Downloaden van iCloud…"] = ("Downloading from iCloud…", "Téléchargement depuis iCloud…"),
        ["Downloaden…"] = ("Downloading…", "Téléchargement…"),
        ["Draaien"] = ("Rotate", "Pivoter"),
        ["Draaien (R)"] = ("Rotate (R)", "Pivoter (R)"),
        ["Drive"] = ("Drive", "Drive"),
        ["Dubbelklik"] = ("Double-click", "Double-clic"),
        ["E-mail"] = ("Email", "E-mail"),
        ["E-mailadres"] = ("Email address", "Adresse e-mail"),
        ["Experimenteel"] = ("Experimental", "Expérimental"),
        ["Exporteren naar…"] = ("Export to…", "Exporter vers…"),
        ["Exporteren…"] = ("Export…", "Exporter…"),
        ["Externe afbeeldingen"] = ("External images", "Images externes"),
        ["Externe afbeeldingen laden"] = ("Load external images", "Charger les images externes"),
        ["Favoriet"] = ("Favourite", "Favori"),
        ["Favoriet (F)"] = ("Favourite (F)", "Favori (F)"),
        ["Favoriet maken"] = ("Add to favourites", "Ajouter aux favoris"),
        ["Favorieten"] = ("Favourites", "Favoris"),
        ["Filter: alle berichten"] = ("Filter: all messages", "Filtre : tous les messages"),
        ["Filter: met vlag"] = ("Filter: flagged", "Filtre : suivis"),
        ["Filter: ongelezen"] = ("Filter: unread", "Filtre : non lus"),
        ["Foto openen"] = ("Open photo", "Ouvrir la photo"),
        ["Foto's"] = ("Photos", "Photos"),
        ["Foto's (iCloud en Google) - Ctrl+Shift+P"] = ("Photos (iCloud and Google) - Ctrl+Shift+P", "Photos (iCloud et Google) - Ctrl+Maj+P"),
        ["Foto's kiezen in Google Foto's…"] = ("Choose photos in Google Photos…", "Choisir des photos dans Google Photos…"),
        ["Foto's openen"] = ("Open Photos", "Ouvrir Photos"),
        ["Foto's zoeken…"] = ("Search photos…", "Rechercher des photos…"),
        ["Foto's – SleekMail"] = ("Photos – SleekMail", "Photos – SleekMail"),
        ["Ga naar tabblad"] = ("Go to tab", "Aller à l'onglet"),
        ["Gearchiveerd"] = ("Archived", "Archivé"),
        ["Geen bericht geselecteerd"] = ("No message selected", "Aucun message sélectionné"),
        ["Geen ongelezen berichten"] = ("No unread messages", "Aucun message non lu"),
        ["Gelezen of ongelezen"] = ("Read or unread", "Lu ou non lu"),
        ["Gesloten tabblad terug"] = ("Reopen closed tab", "Rouvrir l'onglet fermé"),
        ["Getint"] = ("Tinted", "Teinté"),
        ["Glas (Liquid Glass)"] = ("Glass (Liquid Glass)", "Verre (Liquid Glass)"),
        ["Glas: getint (Liquid Glass)"] = ("Glass: tinted (Liquid Glass)", "Verre : teinté (Liquid Glass)"),
        ["Glas: helder (Liquid Glass)"] = ("Glass: clear (Liquid Glass)", "Verre : clair (Liquid Glass)"),
        ["Glas: uit"] = ("Glass: off", "Verre : désactivé"),
        ["Goedemiddag"] = ("Good afternoon", "Bonne après-midi"),
        ["Goedemorgen"] = ("Good morning", "Bonjour"),
        ["Goedenacht"] = ("Good night", "Bonne nuit"),
        ["Goedenavond"] = ("Good evening", "Bonsoir"),
        ["Google Drive"] = ("Google Drive", "Google Drive"),
        ["Google Drive openen"] = ("Open Google Drive", "Ouvrir Google Drive"),
        ["Google Drive verbinden en bladeren"] = ("Connect and browse Google Drive", "Connecter et parcourir Google Drive"),
        ["Grafiet"] = ("Graphite", "Graphite"),
        ["Groen"] = ("Green", "Vert"),
        ["HTML-weergave"] = ("HTML view", "Affichage HTML"),
        ["Handtekening"] = ("Signature", "Signature"),
        ["Helder"] = ("Clear", "Clair"),
        ["Hoog contrast (herstart nodig)"] = ("High contrast (restart needed)", "Contraste élevé (redémarrage requis)"),
        ["IMAP-poort"] = ("IMAP port", "Port IMAP"),
        ["IMAP-server"] = ("IMAP server", "Serveur IMAP"),
        ["IMAP-server, poort en beveiliging"] = ("IMAP server, port and security", "Serveur IMAP, port et sécurité"),
        ["IMAP-verbinding testen..."] = ("Test IMAP connection...", "Tester la connexion IMAP..."),
        ["Indigo"] = ("Indigo", "Indigo"),
        ["Info (I)"] = ("Info (I)", "Infos (I)"),
        ["Inbox zero – alles gelezen"] = ("Inbox zero – all read", "Boîte vide – tout est lu"),
        ["Instellingen"] = ("Settings", "Paramètres"),
        ["Instellingen (Ctrl+,)"] = ("Settings (Ctrl+,)", "Paramètres (Ctrl+,)"),
        ["Instellingen - SleekMail"] = ("Settings - SleekMail", "Paramètres - SleekMail"),
        ["Instellingen openen"] = ("Open settings", "Ouvrir les paramètres"),
        ["Inzoomen"] = ("Zoom in", "Zoom avant"),
        ["Jaren"] = ("Years", "Années"),
        ["Je hebt geen schrijfrechten op dit bestand of deze map."] = ("You don't have write permission for this file or folder.", "Vous n'avez pas les droits d'écriture sur ce fichier ou dossier."),
        ["Kopiëren"] = ("Copy", "Copier"),
        ["Laden…"] = ("Loading…", "Chargement…"),
        ["Lettergrootte interface"] = ("Interface font size", "Taille de police de l'interface"),
        ["Lettergrootte lijst"] = ("List font size", "Taille de police de la liste"),
        ["Licht"] = ("Light", "Clair"),
        ["Lijst"] = ("List", "Liste"),
        ["Lijstdichtheid"] = ("List density", "Densité de la liste"),
        ["Maanden"] = ("Months", "Mois"),
        ["Mail"] = ("Mail", "Mail"),
        ["Map hernoemen"] = ("Rename folder", "Renommer le dossier"),
        ["Map hernoemen..."] = ("Rename folder...", "Renommer le dossier..."),
        ["Map kiezen…"] = ("Choose folder…", "Choisir un dossier…"),
        ["Map openen"] = ("Open folder", "Ouvrir le dossier"),
        ["Map verwijderen"] = ("Delete folder", "Supprimer le dossier"),
        ["Map voor bijlagen kiezen"] = ("Choose folder for attachments", "Choisir le dossier des pièces jointes"),
        ["Mappenlijst"] = ("Folder list", "Liste des dossiers"),
        ["Markeren als gelezen"] = ("Mark as read", "Marquer comme lu"),
        ["Markeren met vlag"] = ("Flag", "Marquer d'un indicateur"),
        ["Medium"] = ("Medium", "Moyen"),
        ["Meer (Ctrl+K: commandopalet)"] = ("More (Ctrl+K: command palette)", "Plus (Ctrl+K : palette de commandes)"),
        ["Meer acties"] = ("More actions", "Plus d'actions"),
        ["Meerdere selecteren"] = ("Select multiple", "Sélection multiple"),
        ["Meldingen en achtergrond"] = ("Notifications and background", "Notifications et arrière-plan"),
        ["Meldingen inschakelen"] = ("Enable notifications", "Activer les notifications"),
        ["Meldingsgeluid"] = ("Notification sound", "Son de notification"),
        ["Met vlag"] = ("Flagged", "Suivis"),
        ["Mica"] = ("Mica", "Mica"),
        ["Morgen 08:00"] = ("Tomorrow 08:00", "Demain 08h00"),
        ["Naam"] = ("Name", "Nom"),
        ["Nieuw"] = ("New", "Nouveau"),
        ["Nieuw bericht"] = ("New message", "Nouveau message"),
        ["Nieuw bericht (Ctrl+N)"] = ("New message (Ctrl+N)", "Nouveau message (Ctrl+N)"),
        ["Nieuw bericht - SleekMail"] = ("New message - SleekMail", "Nouveau message - SleekMail"),
        ["Nieuw tabblad"] = ("New tab", "Nouvel onglet"),
        ["Nieuw tabblad (Ctrl+T)"] = ("New tab (Ctrl+T)", "Nouvel onglet (Ctrl+T)"),
        ["Nieuwe map"] = ("New folder", "Nouveau dossier"),
        ["Nieuwe map..."] = ("New folder...", "Nouveau dossier..."),
        ["Nieuwe map…"] = ("New folder…", "Nouveau dossier…"),
        ["Nieuwe regel"] = ("New rule", "Nouvelle règle"),
        ["Nooit"] = ("Never", "Jamais"),
        ["Normaal"] = ("Normal", "Normal"),
        ["Nu herstarten"] = ("Restart now", "Redémarrer maintenant"),
        ["Nu verzenden"] = ("Send now", "Envoyer maintenant"),
        ["OAuth-instellingen"] = ("OAuth settings", "Paramètres OAuth"),
        ["Omhoog (Backspace)"] = ("Up (Backspace)", "Haut (Retour arrière)"),
        ["Onbekend"] = ("Unknown", "Inconnu"),
        ["Onbekende fout"] = ("Unknown error", "Erreur inconnue"),
        ["Onderwerp"] = ("Subject", "Objet"),
        ["Onderwerp automatisch antwoord"] = ("Automatic reply subject", "Objet de la réponse automatique"),
        ["Ongedaan maken"] = ("Undo", "Annuler"),
        ["Ongedaan maken verzenden (seconden)"] = ("Undo send (seconds)", "Annuler l'envoi (secondes)"),
        ["Ongelezen"] = ("Unread", "Non lus"),
        ["Ongelezen berichten"] = ("Unread messages", "Messages non lus"),
        ["Ontvangers"] = ("Recipients", "Destinataires"),
        ["Op achtergrond blijven draaien (systeemvak)"] = ("Keep running in background (system tray)", "Rester actif en arrière-plan (zone de notification)"),
        ["Open in tabblad"] = ("Open in tab", "Ouvrir dans un onglet"),
        ["Openen"] = ("Open", "Ouvrir"),
        ["Openen in nieuw tabblad"] = ("Open in new tab", "Ouvrir dans un nouvel onglet"),
        ["Opnieuw zoeken"] = ("Search again", "Rechercher à nouveau"),
        ["Opslaan"] = ("Save", "Enregistrer"),
        ["Opslaan als .eml"] = ("Save as .eml", "Enregistrer en .eml"),
        ["Opslaan als…"] = ("Save as…", "Enregistrer sous…"),
        ["Opslaan in…"] = ("Save in…", "Enregistrer dans…"),
        ["Opsomming"] = ("Bullet list", "Liste à puces"),
        ["Opstellen"] = ("Compose", "Rédiger"),
        ["Oranje"] = ("Orange", "Orange"),
        ["Over 1 uur"] = ("In 1 hour", "Dans 1 heure"),
        ["Over hoeveel minuten verzenden?"] = ("Send in how many minutes?", "Envoyer dans combien de minutes ?"),
        ["Overal"] = ("Everywhere", "Partout"),
        ["Overal zoeken"] = ("Search everywhere", "Rechercher partout"),
        ["Paars"] = ("Purple", "Violet"),
        ["Poll-interval (seconden)"] = ("Poll interval (seconds)", "Intervalle d'interrogation (secondes)"),
        ["Postvak IN"] = ("Inbox", "Boîte de réception"),
        ["Push (IMAP IDLE)"] = ("Push (IMAP IDLE)", "Push (IMAP IDLE)"),
        ["Recent (30 dagen)"] = ("Recent (30 days)", "Récents (30 jours)"),
        ["Regel"] = ("Rule", "Règle"),
        ["Regel actief"] = ("Rule active", "Règle active"),
        ["Regel bewerken"] = ("Edit rule", "Modifier la règle"),
        ["Regel opgeslagen."] = ("Rule saved.", "Règle enregistrée."),
        ["Regel opslaan"] = ("Save rule", "Enregistrer la règle"),
        ["Regel toevoegen"] = ("Add rule", "Ajouter une règle"),
        ["Regel verwijderen"] = ("Delete rule", "Supprimer la règle"),
        ["Regels"] = ("Rules", "Règles"),
        ["Rood"] = ("Red", "Rouge"),
        ["Roze"] = ("Pink", "Rose"),
        ["Ruim"] = ("Spacious", "Aéré"),
        ["SMTP-poort"] = ("SMTP port", "Port SMTP"),
        ["SMTP-server"] = ("SMTP server", "Serveur SMTP"),
        ["SMTP-server, poort en beveiliging"] = ("SMTP server, port and security", "Serveur SMTP, port et sécurité"),
        ["Selecteer eerst een of meer bestanden."] = ("Select one or more files first.", "Sélectionnez d'abord un ou plusieurs fichiers."),
        ["Selecteren"] = ("Select", "Sélectionner"),
        ["Sluiten"] = ("Close", "Fermer"),
        ["Snelle filters"] = ("Quick filters", "Filtres rapides"),
        ["Sneltoetsen"] = ("Shortcuts", "Raccourcis"),
        ["Sneltoetsen tonen"] = ("Show shortcuts", "Afficher les raccourcis"),
        ["Spatie"] = ("Space", "Espace"),
        ["Standaard herstellen"] = ("Restore defaults", "Rétablir les valeurs par défaut"),
        ["Starten met Windows"] = ("Start with Windows", "Démarrer avec Windows"),
        ["Synchronisatie en cache"] = ("Sync and cache", "Synchronisation et cache"),
        ["Systeem"] = ("System", "Système"),
        ["Tabblad sluiten"] = ("Close tab", "Fermer l'onglet"),
        ["Tabblad sluiten (Ctrl+W)"] = ("Close tab (Ctrl+W)", "Fermer l'onglet (Ctrl+W)"),
        ["Tabbladen"] = ("Tabs", "Onglets"),
        ["Tegels"] = ("Tiles", "Vignettes"),
        ["Tekengrootte"] = ("Font size", "Taille de police"),
        ["Tekst automatisch antwoord"] = ("Automatic reply text", "Texte de la réponse automatique"),
        ["Terug (Esc)"] = ("Back (Esc)", "Retour (Échap)"),
        ["Testmelding"] = ("Test notification", "Notification de test"),
        ["Testmelding: meldingen werken op dit systeem."] = ("Test notification: notifications work on this system.", "Notification de test : les notifications fonctionnent sur ce système."),
        ["Thema"] = ("Theme", "Thème"),
        ["Thema: automatisch (systeem)"] = ("Theme: automatic (system)", "Thème : automatique (système)"),
        ["Thema: donker"] = ("Theme: dark", "Thème : sombre"),
        ["Thema: licht"] = ("Theme: light", "Thème : clair"),
        ["Tonen in map"] = ("Show in folder", "Afficher dans le dossier"),
        ["Uit favorieten halen"] = ("Remove from favourites", "Retirer des favoris"),
        ["Uiterlijk"] = ("Appearance", "Apparence"),
        ["Uitschrijven"] = ("Unsubscribe", "Se désabonner"),
        ["Uitzoomen"] = ("Zoom out", "Zoom arrière"),
        ["Uploaden…"] = ("Uploading…", "Téléversement…"),
        ["Verbinden..."] = ("Connecting...", "Connexion..."),
        ["Verbinding geslaagd."] = ("Connection successful.", "Connexion réussie."),
        ["Verbinding mislukt"] = ("Connection failed", "Échec de la connexion"),
        ["Verbinding testen"] = ("Test connection", "Tester la connexion"),
        ["Verbinding testen en opslaan"] = ("Test connection and save", "Tester la connexion et enregistrer"),
        ["Vernieuwen"] = ("Refresh", "Actualiser"),
        ["Vernieuwen (F5)"] = ("Refresh (F5)", "Actualiser (F5)"),
        ["Verplaatsen"] = ("Move", "Déplacer"),
        ["Verplaatsen naar map"] = ("Move to folder", "Déplacer vers le dossier"),
        ["Verplaatsen naar..."] = ("Move to...", "Déplacer vers..."),
        ["Versturen als bijlage"] = ("Send as attachment", "Envoyer en pièce jointe"),
        ["Versturen per mail"] = ("Send by email", "Envoyer par e-mail"),
        ["Verwijderd"] = ("Deleted", "Supprimé"),
        ["Verwijderen"] = ("Delete", "Supprimer"),
        ["Verwijderen (Del)"] = ("Delete (Del)", "Supprimer (Suppr)"),
        ["Verwijderen bevestigen"] = ("Confirm deletion", "Confirmer la suppression"),
        ["Verzenden"] = ("Send", "Envoyer"),
        ["Verzenden mislukt"] = ("Sending failed", "Échec de l'envoi"),
        ["Verzenden ongedaan gemaakt. Het bericht staat in Concepten."] = ("Send undone. The message is in Drafts.", "Envoi annulé. Le message est dans les brouillons."),
        ["Verzenden plannen"] = ("Schedule send", "Planifier l'envoi"),
        ["Video's"] = ("Videos", "Vidéos"),
        ["Vlag"] = ("Flag", "Indicateur"),
        ["Vlag (Ctrl+Shift+L)"] = ("Flag (Ctrl+Shift+L)", "Indicateur (Ctrl+Maj+L)"),
        ["Vlag gewijzigd"] = ("Flag changed", "Indicateur modifié"),
        ["Vlag zetten"] = ("Set flag", "Placer un indicateur"),
        ["Voeg eerst een account toe."] = ("Add an account first.", "Ajoutez d'abord un compte."),
        ["Volgend tabblad"] = ("Next tab", "Onglet suivant"),
        ["Vooraf laden (berichttekst)"] = ("Preload (message text)", "Précharger (texte des messages)"),
        ["Vragen"] = ("Ask", "Demander"),
        ["Vul een geldig e-mailadres in."] = ("Enter a valid email address.", "Saisissez une adresse e-mail valide."),
        ["Vul uw IMAP- en SMTP-gegevens in."] = ("Enter your IMAP and SMTP details.", "Saisissez vos informations IMAP et SMTP."),
        ["Weergave"] = ("View", "Affichage"),
        ["Weergavenaam"] = ("Display name", "Nom d'affichage"),
        ["Wijzigingen opslaan"] = ("Save changes", "Enregistrer les modifications"),
        ["Windows 11 Mica (herstart nodig)"] = ("Windows 11 Mica (restart needed)", "Windows 11 Mica (redémarrage requis)"),
        ["Wissen"] = ("Clear", "Effacer"),
        ["Zoek e-mails"] = ("Search emails", "Rechercher des e-mails"),
        ["Zoek in alle mappen en accounts"] = ("Search all folders and accounts", "Rechercher dans tous les dossiers et comptes"),
        ["Zoeken"] = ("Search", "Rechercher"),
        ["Zoeken en filters"] = ("Search and filters", "Recherche et filtres"),
        ["Zoeken in berichten"] = ("Search messages", "Rechercher dans les messages"),
        ["Zoekveld wissen"] = ("Clear search", "Effacer la recherche"),
        ["Zoom herstellen"] = ("Reset zoom", "Réinitialiser le zoom"),
        ["♥ Favoriet"] = ("♥ Favourite", "♥ Favori"),
        ["ALBUMS"] = ("ALBUMS", "ALBUMS"),
        ["Taal"] = ("Language", "Langue"),
        ["Gebruik een Google-app-wachtwoord (vereist 2-stapsverificatie)."] = ("Use a Google app password (requires 2-step verification).", "Utilisez un mot de passe d'application Google (vérification en 2 étapes requise)."),
        ["Geen archiefmap gevonden voor dit account."] = ("No archive folder found for this account.", "Aucun dossier d'archives trouvé pour ce compte."),
        ["(Geen onderwerp)"] = ("(No subject)", "(Sans objet)"),
        ["(geen onderwerp)"] = ("(no subject)", "(sans objet)"),
        ["Opgenomen"] = ("Recorded", "Enregistré"),
        ["Bezig"] = ("Busy", "Occupé"),
        ["Proefonderdelen en kleine extra's. Alles is los aan of uit te zetten; wijzigingen werken meteen (behalve waar 'herstart' staat)."] = ("Trial features and small extras. Each one can be switched on or off; changes apply immediately (except where it says 'restart').", "Fonctions d'essai et petits extras. Chacune peut être activée ou désactivée ; les changements s'appliquent immédiatement (sauf mention « redémarrage »)."),
        ["SleekMail draait al (kijk in het systeemvak)."] = ("SleekMail is already running (check the system tray).", "SleekMail est déjà en cours d'exécution (voir la zone de notification)."),
        ["SleekMail widget met ongelezen berichten"] = ("SleekMail widget with unread messages", "Widget SleekMail avec les messages non lus"),
        ["U heeft nieuwe e-mail."] = ("You have new email.", "Vous avez de nouveaux e-mails."),
        ["Open account.apple.com"] = ("Open account.apple.com", "Ouvrir account.apple.com"),
        ["Kies je foto-map (bv. Afbeeldingen\\\\iCloud Photos)"] = ("Choose your photo folder (e.g. Pictures\\\\iCloud Photos)", "Choisissez votre dossier de photos (p. ex. Images\\\\iCloud Photos)"),
        ["Foto tilt op bij hover"] = ("Photo rises on hover", "La photo se soulève au survol"),
        ["De foto onder de muis wordt iets groter, met een zachte waas eromheen."] = ("The photo under the mouse grows slightly, with a soft haze around it.", "La photo sous la souris grossit légèrement, avec un voile doux autour."),
        ["Lichte rand bij hover"] = ("Light outline on hover", "Contour clair au survol"),
        ["Een dunne lichte rand rond de foto onder de muis."] = ("A thin light outline around the photo under the mouse.", "Un fin contour clair autour de la photo sous la souris."),
        ["Hartje voor snel favoriet"] = ("Quick-favourite heart", "Cœur pour favori rapide"),
        ["Hartje rechtsonder bij hover; klikken zet de foto in Favorieten."] = ("Heart at the bottom right on hover; click to add the photo to Favourites.", "Cœur en bas à droite au survol ; cliquez pour ajouter aux favoris."),
        ["Datum tonen bij hover"] = ("Show date on hover", "Afficher la date au survol"),
        ["Toont de datum van de foto onder de muis."] = ("Shows the date of the photo under the mouse.", "Affiche la date de la photo sous la souris."),
        ["Bestandsnaam tonen bij hover"] = ("Show file name on hover", "Afficher le nom de fichier au survol"),
        ["Toont de bestandsnaam van de foto onder de muis."] = ("Shows the file name of the photo under the mouse.", "Affiche le nom de fichier de la photo sous la souris."),
        ["Miniaturen faden in"] = ("Thumbnails fade in", "Les miniatures apparaissent en fondu"),
        ["Miniaturen verschijnen met een zachte overgang."] = ("Thumbnails appear with a soft transition.", "Les miniatures apparaissent en fondu."),
        ["Afgeronde hoeken"] = ("Rounded corners", "Coins arrondis"),
        ["Uit = vrijwel rechte hoeken."] = ("Off = almost square corners.", "Désactivé = coins presque droits."),
        ["Video-badge"] = ("Video badge", "Badge vidéo"),
        ["Toont een afspeel-badge op video's."] = ("Shows a play badge on videos.", "Affiche un badge de lecture sur les vidéos."),
        ["Wolk-badge"] = ("Cloud badge", "Badge nuage"),
        ["Toont een wolkje bij foto's die nog niet gedownload zijn."] = ("Shows a cloud on photos that are not downloaded yet.", "Affiche un nuage sur les photos pas encore téléchargées."),
        ["Ctrl + wiel = miniatuurgrootte"] = ("Ctrl + wheel = thumbnail size", "Ctrl + molette = taille des miniatures"),
        ["Zoomt het raster en houdt je scrollpositie vast."] = ("Zooms the grid and keeps your scroll position.", "Zoome la grille et garde votre position de défilement."),
        ["Spatie opent foto onder de muis"] = ("Space opens photo under the mouse", "Espace ouvre la photo sous la souris"),
        ["Snel bekijken met de spatiebalk."] = ("Quick look with the space bar.", "Aperçu rapide avec la barre d'espace."),
        ["Vloeiend zoomen in de viewer"] = ("Smooth zoom in the viewer", "Zoom fluide dans la visionneuse"),
        ["Zoomt animerend naar de muisaanwijzer."] = ("Zooms towards the pointer with an animation.", "Zoom animé vers le pointeur."),
        ["Viewer fade in/uit"] = ("Viewer fade in/out", "Fondu de la visionneuse"),
        ["De foto-viewer verschijnt en verdwijnt met een overgang."] = ("The photo viewer appears and disappears with a transition.", "La visionneuse apparaît et disparaît en fondu."),
        ["Selectieteller in venstertitel"] = ("Selection count in window title", "Nombre de sélections dans le titre"),
        ["Toont '3 geselecteerd' in de titel van het Foto's-venster."] = ("Shows '3 selected' in the Photos window title.", "Affiche « 3 sélectionnées » dans le titre de la fenêtre Photos."),
        ["Map automatisch volgen"] = ("Watch folder automatically", "Suivre le dossier automatiquement"),
        ["Nieuwe foto's van iCloud verschijnen vanzelf."] = ("New iCloud photos appear on their own.", "Les nouvelles photos iCloud apparaissent d'elles-mêmes."),
        ["Rij schuift op bij hover"] = ("Row slides on hover", "La ligne glisse au survol"),
        ["Een bericht in de lijst schuift een paar pixels op onder de muis."] = ("A message in the list slides a few pixels under the mouse.", "Un message de la liste glisse de quelques pixels sous la souris."),
        ["Voorbeeldtekst als tooltip"] = ("Preview text as tooltip", "Aperçu du texte en infobulle"),
        ["Toont afzender, onderwerp en begin van het bericht bij hover."] = ("Shows sender, subject and the start of the message on hover.", "Affiche l'expéditeur, l'objet et le début du message au survol."),
        ["Rijen faden in"] = ("Rows fade in", "Les lignes apparaissent en fondu"),
        ["Nieuwe rijen in de lijst verschijnen met een zachte overgang."] = ("New rows in the list appear with a soft transition.", "Les nouvelles lignes de la liste apparaissent en fondu."),
        ["Berichtkop schuift in"] = ("Message header slides in", "L'en-tête du message glisse"),
        ["De kop (onderwerp en afzender) schuift in bij een nieuw bericht."] = ("The header (subject and sender) slides in for a new message.", "L'en-tête (objet et expéditeur) glisse à l'arrivée d'un nouveau message."),
        ["Melding na acties"] = ("Notice after actions", "Notification après les actions"),
        ["Korte melding na archiveren, verwijderen, vlag en gelezen/ongelezen."] = ("Short notice after archive, delete, flag and read/unread.", "Courte notification après archivage, suppression, indicateur et lu/non lu."),
        ["Ongelezen in venstertitel"] = ("Unread count in window title", "Non lus dans le titre de la fenêtre"),
        ["Toont (3) SleekMail wanneer er ongelezen berichten zijn."] = ("Shows (3) SleekMail when there are unread messages.", "Affiche (3) SleekMail quand il y a des messages non lus."),
        ["Melding bij Inbox zero"] = ("Notice at Inbox zero", "Notification à la boîte vide"),
        ["Kort bericht wanneer je alles hebt gelezen."] = ("Short message when you have read everything.", "Court message lorsque vous avez tout lu."),
        ["Confetti bij Inbox zero"] = ("Confetti at Inbox zero", "Confettis à la boîte vide"),
        ["Feestelijke confetti wanneer je alles hebt gelezen."] = ("Festive confetti when you have read everything.", "Confettis lorsque vous avez tout lu."),
        ["Geluidje bij Inbox zero"] = ("Sound at Inbox zero", "Son à la boîte vide"),
        ["Speelt een systeemgeluid bij Inbox zero."] = ("Plays a system sound at Inbox zero.", "Joue un son système à la boîte vide."),
        ["Begroeting in lege leesweergave"] = ("Greeting in empty reader", "Salutation dans la lecture vide"),
        ["Goedemorgen/-middag/-avond in plaats van 'Geen bericht geselecteerd'."] = ("Good morning/afternoon/evening instead of 'No message selected'.", "Bonjour/bonsoir au lieu de « Aucun message sélectionné »."),
        ["Afzendernaam loopt als lopende band"] = ("Sender name scrolls on hover", "Le nom de l'expéditeur défile au survol"),
        ["Een lange afzendernaam schuift als een lopende band wanneer de actieknoppen hem bedekken."] = ("A long sender name scrolls like a ticker when the action buttons cover it.", "Un long nom d'expéditeur défile comme un bandeau quand les boutons d'action le recouvrent."),
        ["Vloeiend scrollen"] = ("Smooth scrolling", "Défilement fluide"),
        ["Wielscrollen met versnelling en uitloop overal in de app."] = ("Mouse-wheel scrolling with acceleration and coasting everywhere in the app.", "Défilement avec accélération et inertie partout dans l'application."),
        ["Scrollbalken automatisch verbergen"] = ("Hide scrollbars automatically", "Masquer automatiquement les barres de défilement"),
        ["Uit = scrollbalken blijven zichtbaar."] = ("Off = scrollbars stay visible.", "Désactivé = les barres de défilement restent visibles."),
        ["Zijbalk schuift open/dicht"] = ("Sidebar slides open/closed", "La barre latérale glisse"),
        ["Animatie bij Ctrl+B."] = ("Animation with Ctrl+B.", "Animation avec Ctrl+B."),
        ["Melding bij thema-wissel"] = ("Notice on theme change", "Notification au changement de thème"),
        ["Korte melding wanneer thema, glas of accentkleur verandert."] = ("Short notice when theme, glass or accent colour changes.", "Courte notification quand le thème, le verre ou l'accent change."),
        ["Bestanden slepen = nieuw bericht"] = ("Drop files = new message", "Déposer des fichiers = nouveau message"),
        ["Sleep bestanden op het venster om ze als bijlage te mailen."] = ("Drop files on the window to mail them as attachments.", "Déposez des fichiers sur la fenêtre pour les envoyer en pièces jointes."),
        ["Laatste mailbox onthouden"] = ("Remember last mailbox", "Mémoriser la dernière boîte"),
        ["Start in de mailbox-tab die je het laatst gebruikte."] = ("Start in the mailbox tab you used last.", "Démarre dans l'onglet de boîte utilisé en dernier."),
        ["Tabs faden uit bij sluiten"] = ("Tabs fade out when closed", "Les onglets se fondent à la fermeture"),
        ["Animatie bij het sluiten van een tab."] = ("Animation when closing a tab.", "Animation à la fermeture d'un onglet."),
        ["Dubbelklik op tabbalk = nieuw tabblad"] = ("Double-click tab bar = new tab", "Double-clic sur la barre d'onglets = nouvel onglet"),
        ["Dubbelklik op een lege plek in de tabbalk."] = ("Double-click an empty spot in the tab bar.", "Double-clic sur un espace vide de la barre d'onglets."),
        ["Vensters faden in"] = ("Windows fade in", "Les fenêtres apparaissent en fondu"),
        ["Zachte overgang bij het openen van vensters."] = ("Soft transition when a window opens.", "Transition douce à l'ouverture d'une fenêtre."),
        ["Overgang bij thema-wissel"] = ("Transition on theme change", "Transition au changement de thème"),
        ["Korte fade wanneer het thema verandert."] = ("Short fade when the theme changes.", "Court fondu lors du changement de thème."),
        ["Miniaturen in hoge resolutie"] = ("High-resolution thumbnails", "Miniatures en haute résolution"),
        ["Uit = maximaal 320 px (minder geheugen op 4K-schermen)."] = ("Off = at most 320 px (less memory on 4K screens).", "Désactivé = 320 px maximum (moins de mémoire sur écrans 4K)."),
        ["Tot 120 beelden per seconde"] = ("Up to 120 frames per second", "Jusqu'à 120 images par seconde"),
        ["Hoger frame-plafond voor animaties (herstart nodig)."] = ("Higher frame ceiling for animations (restart needed).", "Plafond d'images plus élevé pour les animations (redémarrage requis)."),
        ["Miniaturen in Drive"] = ("Thumbnails in Drive", "Miniatures dans Drive"),
        ["Uit = alleen pictogrammen (minder dataverkeer)."] = ("Off = icons only (less data).", "Désactivé = icônes seulement (moins de données)."),
        ["FOTO'S"] = ("PHOTOS", "PHOTOS"),
        ["E-MAIL"] = ("EMAIL", "E-MAIL"),
        ["ALGEMEEN"] = ("GENERAL", "GÉNÉRAL"),
        ["DRIVE"] = ("DRIVE", "DRIVE"),
        ["Account toevoegen - SleekMail"] = ("Add account - SleekMail", "Ajouter un compte - SleekMail"),
        ["iCloud (app-specifiek wachtwoord)"] = ("iCloud (app-specific password)", "iCloud (mot de passe spécifique à l'app)"),
        ["Gmail (app-wachtwoord)"] = ("Gmail (app password)", "Gmail (mot de passe d'application)"),
        ["Gmail (Google OAuth)"] = ("Gmail (Google OAuth)", "Gmail (Google OAuth)"),
        ["Yahoo (app-wachtwoord)"] = ("Yahoo (app password)", "Yahoo (mot de passe d'application)"),
        ["iCloud (Apple-autorisatie, optioneel)"] = ("iCloud (Apple authorisation, optional)", "iCloud (autorisation Apple, facultatif)"),
        ["OAuth autorisatie-URL (door u in te vullen)"] = ("OAuth authorisation URL (to be filled in by you)", "URL d'autorisation OAuth (à renseigner)"),
        ["OAuth token-URL"] = ("OAuth token URL", "URL de jeton OAuth"),
        ["Client ID"] = ("Client ID", "ID client"),
        ["Poortnummers moeten getallen zijn."] = ("Port numbers must be numbers.", "Les numéros de port doivent être des nombres."),
        ["Rond de aanmelding in uw browser af..."] = ("Finish signing in in your browser...", "Terminez la connexion dans votre navigateur..."),
        ["Google gaf geen refresh token terug. Trek de toegang van SleekMail in uw Google-account in en probeer opnieuw."] = ("Google did not return a refresh token. Revoke SleekMail's access in your Google account and try again.", "Google n'a pas renvoyé de jeton d'actualisation. Révoquez l'accès de SleekMail dans votre compte Google et réessayez."),
        ["Geen refresh token ontvangen."] = ("No refresh token received.", "Aucun jeton d'actualisation reçu."),
        ["Downloaden:"] = ("Downloading:", "Téléchargement :"),
        ["Uploaden:"] = ("Uploading:", "Téléversement :"),
        ["Naam van de map:"] = ("Folder name:", "Nom du dossier :"),
        ["Naam van de nieuwe map:"] = ("Name of the new folder:", "Nom du nouveau dossier :"),
        ["Nieuwe naam:"] = ("New name:", "Nouveau nom :"),
        ["De Google Drive API staat niet aan in je Google Cloud-project."] = ("The Google Drive API is not enabled in your Google Cloud project.", "L'API Google Drive n'est pas activée dans votre projet Google Cloud."),
        ["Niet alle Drive-rechten zijn toegestaan. SleekMail vraagt opnieuw om toestemming: vink bij het inloggen alle rechten aan."] = ("Not all Drive permissions were granted. SleekMail will ask again: tick all permissions when signing in.", "Toutes les autorisations Drive n'ont pas été accordées. SleekMail les redemandera : cochez toutes les autorisations lors de la connexion."),
        ["Google beperkt tijdelijk het aantal aanvragen. Wacht even en probeer opnieuw."] = ("Google is temporarily limiting requests. Wait a moment and try again.", "Google limite temporairement les requêtes. Patientez un instant et réessayez."),
        ["Vanavond 20:00"] = ("Tonight 20:00", "Ce soir 20h00"),
        ["Van:"] = ("From:", "De :"),
        ["Aan:"] = ("To:", "À :"),
        ["Onderwerp:"] = ("Subject:", "Objet :"),
        ["Bijlage verwijderen"] = ("Remove attachment", "Supprimer la pièce jointe"),
        ["Opgeslagen in Concepten."] = ("Saved in Drafts.", "Enregistré dans les brouillons."),
        ["Bericht ingepland voor"] = ("Message scheduled for", "Message planifié pour"),
        ["Verzenden over"] = ("Sending in", "Envoi dans"),
        ["Alle toekomstige berichten van"] = ("All future messages from", "Tous les futurs messages de"),
        ["Blokkeer"] = ("Block", "Bloquer"),
        ["Geen Google-token opgeslagen. Voeg het account opnieuw toe."] = ("No Google token saved. Add the account again.", "Aucun jeton Google enregistré. Ajoutez à nouveau le compte."),
        ["Microsoft-aanmelding mislukt"] = ("Microsoft sign-in failed", "Échec de la connexion Microsoft"),
        ["iCloud-aanmelding mislukt. Gebruik een app-specifiek wachtwoord (geen 6-cijferige 2FA-code). Details"] = ("iCloud sign-in failed. Use an app-specific password (not the 6-digit 2FA code). Details", "Échec de la connexion iCloud. Utilisez un mot de passe spécifique à l'app (pas le code 2FA à 6 chiffres). Détails"),
        ["Verzenden mislukt via"] = ("Sending failed via", "Échec de l'envoi via"),
        ["Verzenden mislukt. Geprobeerd"] = ("Sending failed. Tried", "Échec de l'envoi. Essayé"),
        ["SMTP-aanmelding bij Microsoft 365 mislukt (SMTP AUTH kan uitgeschakeld zijn voor uw tenant)"] = ("SMTP sign-in to Microsoft 365 failed (SMTP AUTH may be disabled for your tenant)", "Échec de la connexion SMTP à Microsoft 365 (SMTP AUTH peut être désactivé pour votre tenant)"),
        ["Uitschrijven via de link van de afzender?"] = ("Unsubscribe using the sender's link?", "Se désabonner via le lien de l'expéditeur ?"),
        ["WebView2 Runtime ontbreekt of kon niet starten."] = ("WebView2 Runtime is missing or could not start.", "WebView2 Runtime est manquant ou n'a pas pu démarrer."),
        ["Kan niet verbinden"] = ("Cannot connect", "Connexion impossible"),
        ["Commandopalet   Ctrl+K"] = ("Command palette   Ctrl+K", "Palette de commandes   Ctrl+K"),
        ["Ga naar"] = ("Go to", "Aller à"),
        ["OAuth-eindpunten en client ID zijn vereist."] = ("OAuth endpoints and client ID are required.", "Les points de terminaison OAuth et l'ID client sont requis."),
        ["Aanmelding in de browser is niet op tijd afgerond."] = ("Sign-in in the browser was not completed in time.", "La connexion dans le navigateur n'a pas été terminée à temps."),
        ["OAuth-fout"] = ("OAuth error", "Erreur OAuth"),
        ["Ongeldige OAuth-respons."] = ("Invalid OAuth response.", "Réponse OAuth non valide."),
        ["Token-aanvraag mislukt"] = ("Token request failed", "Échec de la demande de jeton"),
        ["Deze video kan niet worden afgespeeld (codec ontbreekt?). Gebruik 'Tonen in map' om hem extern te openen."] = ("This video can't be played (codec missing?). Use 'Show in folder' to open it externally.", "Cette vidéo ne peut pas être lue (codec manquant ?). Utilisez « Afficher dans le dossier » pour l'ouvrir en externe."),
        ["Vorige (←)"] = ("Previous (←)", "Précédent (←)"),
        ["Volgende (→)"] = ("Next (→)", "Suivant (→)"),
        ["HEIC kan niet worden weergegeven. Installeer 'HEIF-afbeeldingsextensies' en 'HEVC-video-extensies' uit de Microsoft Store."] = ("HEIC can't be displayed. Install 'HEIF Image Extensions' and 'HEVC Video Extensions' from the Microsoft Store.", "Impossible d'afficher le HEIC. Installez « Extensions d'image HEIF » et « Extensions vidéo HEVC » depuis le Microsoft Store."),
        ["Zoek op bestandsnaam of datum (bv. 2024 of juli)"] = ("Search by file name or date (e.g. 2024 or July)", "Rechercher par nom de fichier ou date (p. ex. 2024 ou juillet)"),
        ["iCloud-foto's"] = ("iCloud Photos", "Photos iCloud"),
        ["iCloud voor Windows downloaden"] = ("Download iCloud for Windows", "Télécharger iCloud pour Windows"),
        ["Fout"] = ("Error", "Erreur"),
        ["Foto's –"] = ("Photos –", "Photos –"),
        ["Instellingenpagina"] = ("Settings page", "Page de paramètres"),
        ["Standaardwaarden hersteld. Heropen deze pagina om de schakelaars bij te werken."] = ("Defaults restored. Reopen this page to refresh the switches.", "Valeurs par défaut rétablies. Rouvrez cette page pour actualiser les commutateurs."),
        ["Google OAuth Client ID"] = ("Google OAuth Client ID", "ID client Google OAuth"),
        ["Google OAuth Client Secret"] = ("Google OAuth Client Secret", "Secret client Google OAuth"),
        ["Azure Client ID (Microsoft 365 / UAntwerpen)"] = ("Azure Client ID (Microsoft 365 / UAntwerp)", "Azure Client ID (Microsoft 365 / UAntwerp)"),
        ["Azure tenant (common / organizations / tenant-ID)"] = ("Azure tenant (common / organizations / tenant ID)", "Tenant Azure (common / organizations / ID de tenant)"),
        ["Cachegrootte"] = ("Cache size", "Taille du cache"),
        ["Regels worden toegepast op nieuwe ongelezen berichten in het postvak IN zolang SleekMail draait."] = ("Rules are applied to new unread messages in the inbox while SleekMail is running.", "Les règles s'appliquent aux nouveaux messages non lus de la boîte de réception tant que SleekMail est ouvert."),
        ["ongelezen bericht"] = ("unread message", "message non lu"),
        ["ongelezen berichten"] = ("unread messages", "messages non lus"),
        ["bestand(en) opgeslagen"] = ("file(s) saved", "fichier(s) enregistré(s)"),
        ["bijlage(n) opgeslagen."] = ("attachment(s) saved.", "pièce(s) jointe(s) enregistrée(s)."),
        ["nieuwe berichten in"] = ("new messages in", "nouveaux messages dans"),
        ["verwijderen? De lokale cache voor dit account wordt gewist."] = ("delete? The local cache for this account will be cleared.", "supprimer ? Le cache local de ce compte sera effacé."),
        ["en alle berichten erin verwijderen?"] = ("and all messages in it?", "et tous les messages qu'il contient ?"),
        ["vervangen."] = ("replace.", "remplacer."),
        ["schreef"] = ("wrote", "a écrit"),
        ["Doorgestuurd bericht"] = ("Forwarded message", "Message transféré"),
        ["Gemarkeerd"] = ("Marked", "Marqué"),
        ["Sluit"] = ("Close", "Fermer"),
        ["Concepten"] = ("Drafts", "Brouillons"),
        ["Verzonden"] = ("Sent", "Envoyés"),
        ["Prullenbak"] = ("Trash", "Corbeille"),
        ["Ongewenst"] = ("Junk", "Courrier indésirable"),
        ["Archief"] = ("Archive", "Archives"),
        ["Alle berichten"] = ("All messages", "Tous les messages"),
        ["Concept"] = ("Draft", "Brouillon"),
        ["Verzonden items"] = ("Sent items", "Éléments envoyés"),
        ["Verwijderde items"] = ("Deleted items", "Éléments supprimés"),
        ["Postvak"] = ("Mailbox", "Boîte"),
        ["Inbox"] = ("Inbox", "Boîte de réception"),
        ["Widget tonen/verbergen"] = ("Show/hide widget", "Afficher/masquer le widget"),
        ["Foto-hover (Foto's)"] = ("Photo hover (Photos)", "Survol des photos (Photos)"),
        ["Instellingen voor de hover-animatie op foto's. Het voorbeeld toont de wijzigingen meteen."] = ("Settings for the hover animation on photos. The preview shows changes immediately.", "Réglages de l'animation au survol des photos. L'aperçu montre les changements immédiatement."),
        ["Snelheid"] = ("Speed", "Vitesse"),
        ["Sterkte"] = ("Strength", "Intensité"),
        ["Kleur"] = ("Colour", "Couleur"),
        ["Dekking"] = ("Opacity", "Opacité"),
        ["Wit"] = ("White", "Blanc"),
        ["IJsblauw"] = ("Ice blue", "Bleu glacé"),
        ["Zwart"] = ("Black", "Noir"),
        ["Voorbeeld"] = ("Preview", "Aperçu"),
        ["Hover-instellingen herstellen"] = ("Reset hover settings", "Rétablir les réglages de survol"),
        ["Hover-instellingen hersteld. Heropen deze pagina om de schuifjes bij te werken."] = ("Hover settings reset. Reopen this page to refresh the sliders.", "Réglages de survol rétablis. Rouvrez cette page pour actualiser les curseurs."),
        ["Kies een bericht in de lijst om het te lezen."] = ("Select a message in the list to read it.", "Choisissez un message dans la liste pour le lire."),
        ["nieuw bericht"] = ("new message", "nouveau message"),
        ["commandopalet"] = ("command palette", "palette de commandes"),
        ["Taal gewijzigd. Herstart SleekMail om overal toe te passen."] = ("Language changed. Restart SleekMail to apply it everywhere.", "Langue modifiée. Redémarrez SleekMail pour l'appliquer partout."),
        ["Taal / Language / Langue"] = ("Taal / Language / Langue", "Taal / Language / Langue"),
        ["Nu herstarten?"] = ("Restart now?", "Redémarrer maintenant ?"),
        ["Taal en regio"] = ("Language and region", "Langue et région"),
        ["Lezen en lijst"] = ("Reading and list", "Lecture et liste"),
        ["Foto's en Drive"] = ("Photos and Drive", "Photos et Drive"),
        ["Verbindingen (OAuth)"] = ("Connections (OAuth)", "Connexions (OAuth)"),
        ["Onderhoud en info"] = ("Maintenance and info", "Maintenance et infos"),
        ["Zoeken in experimenten"] = ("Search experiments", "Rechercher dans les expériences"),
        ["Thema en kleur"] = ("Theme and colour", "Thème et couleur"),
        ["Lettertype en grootte"] = ("Font and size", "Police et taille"),
        ["Venster en animaties"] = ("Window and animations", "Fenêtre et animations"),
        ["Scrollen en tooltips"] = ("Scrolling and tooltips", "Défilement et infobulles"),
        ["Voorbeeld van datum en tijd"] = ("Date and time preview", "Aperçu de la date et de l'heure"),
        ["Berichten lezen"] = ("Reading messages", "Lecture des messages"),
        ["Acties en bevestigingen"] = ("Actions and confirmations", "Actions et confirmations"),
        ["Achtergrond en opstarten"] = ("Background and startup", "Arrière-plan et démarrage"),
        ["Foto's – weergave"] = ("Photos – display", "Photos – affichage"),
        ["Over SleekMail"] = ("About SleekMail", "À propos de SleekMail"),
        ["Mappen en sneltoetsen"] = ("Folders and shortcuts", "Dossiers et raccourcis"),
        ["Back-up van instellingen"] = ("Settings backup", "Sauvegarde des paramètres"),
        ["Herstellen en herstarten"] = ("Reset and restart", "Réinitialiser et redémarrer"),
        ["Altijd bovenop andere vensters"] = ("Always on top of other windows", "Toujours au premier plan"),
        ["Animatiesnelheid (herstart nodig)"] = ("Animation speed (restart needed)", "Vitesse des animations (redémarrage requis)"),
        ["Vertraging van tooltips in ms (herstart nodig)"] = ("Tooltip delay in ms (restart needed)", "Délai des infobulles en ms (redémarrage requis)"),
        ["De taal wisselt meteen in alle vensters. Herstart voor een volledige toepassing (bijvoorbeeld datums in lijsten)."] = ("The language changes immediately in all windows. Restart to apply it fully (for example dates in lists).", "La langue change immédiatement dans toutes les fenêtres. Redémarrez pour l'appliquer complètement (par exemple les dates dans les listes)."),
        ["Korte datum"] = ("Short date", "Date courte"),
        ["Duur van kleine meldingen (seconden)"] = ("Duration of small notices (seconds)", "Durée des petites notifications (secondes)"),
        ["Miniatuurcache wissen"] = ("Clear thumbnail cache", "Vider le cache des miniatures"),
        ["Miniaturen"] = ("Thumbnails", "Miniatures"),
        ["Wijzigingen aan afstand en hoeken zijn zichtbaar zodra je het Foto's-venster opnieuw opent of van grootte verandert."] = ("Changes to spacing and corners show once you reopen the Photos window or resize it.", "Les changements d'espacement et de coins apparaissent dès que vous rouvrez la fenêtre Photos ou la redimensionnez."),
        ["Ruimte tussen foto's (px)"] = ("Space between photos (px)", "Espace entre les photos (px)"),
        ["Hoekafronding (px)"] = ("Corner rounding (px)", "Arrondi des coins (px)"),
        ["Interval diavoorstelling (seconden)"] = ("Slideshow interval (seconds)", "Intervalle du diaporama (secondes)"),
        ["Standaardweergave"] = ("Default view", "Affichage par défaut"),
        ["Alleen nodig voor Microsoft 365 en Google-aanmelding. Laat leeg als je een app-wachtwoord gebruikt."] = ("Only needed for Microsoft 365 and Google sign-in. Leave empty if you use an app password.", "Nécessaire uniquement pour la connexion Microsoft 365 et Google. Laissez vide si vous utilisez un mot de passe d'application."),
        ["Gegevensmap openen"] = ("Open data folder", "Ouvrir le dossier de données"),
        ["Crashlog openen"] = ("Open crash log", "Ouvrir le journal d'erreurs"),
        ["Er is geen crashlog. Dat is goed nieuws."] = ("There is no crash log. That's good news.", "Il n'y a pas de journal d'erreurs. C'est une bonne nouvelle."),
        ["Bewaart alle instellingen (niet je accounts of mails) in één bestand, bijvoorbeeld om ze op een andere computer te gebruiken."] = ("Saves all settings (not your accounts or mail) in one file, for example to use them on another computer.", "Enregistre tous les paramètres (pas vos comptes ni vos e-mails) dans un fichier, par exemple pour les utiliser sur un autre ordinateur."),
        ["Instellingen exporteren…"] = ("Export settings…", "Exporter les paramètres…"),
        ["Instellingen geëxporteerd."] = ("Settings exported.", "Paramètres exportés."),
        ["Instellingen importeren…"] = ("Import settings…", "Importer les paramètres…"),
        ["Dit bestand bevat geen geldige instellingen."] = ("This file does not contain valid settings.", "Ce fichier ne contient pas de paramètres valides."),
        ["Instellingen geïmporteerd. SleekMail moet herstarten om ze toe te passen. Nu herstarten?"] = ("Settings imported. SleekMail must restart to apply them. Restart now?", "Paramètres importés. SleekMail doit redémarrer pour les appliquer. Redémarrer maintenant ?"),
        ["Standaardinstellingen herstellen laat je accounts, regels en mails ongemoeid."] = ("Restoring default settings leaves your accounts, rules and mail untouched.", "La réinitialisation des paramètres ne touche pas vos comptes, règles et e-mails."),
        ["Standaardinstellingen herstellen"] = ("Restore default settings", "Rétablir les paramètres par défaut"),
        ["Alle instellingen terugzetten naar de standaardwaarden? SleekMail herstart daarna."] = ("Reset all settings to their defaults? SleekMail will restart afterwards.", "Rétablir tous les paramètres par défaut ? SleekMail redémarrera ensuite."),
        ["Media"] = ("Media", "Médias"),
        ["MEDIA"] = ("MEDIA", "MÉDIAS"),
        ["Geavanceerd"] = ("Advanced", "Avancé"),
        ["GEAVANCEERD"] = ("ADVANCED", "AVANCÉ"),
        ["Eigen accentkleur (#RRGGBB)"] = ("Custom accent colour (#RRGGBB)", "Couleur d'accent personnalisée (#RRGGBB)"),
        ["Scrollsnelheid"] = ("Scroll speed", "Vitesse de défilement"),
        ["Zachtheid van scrollen (laag = zachter)"] = ("Scroll smoothness (low = softer)", "Douceur du défilement (bas = plus doux)"),
        ["Leeszoom"] = ("Reading zoom", "Zoom de lecture"),
        ["Meldingen"] = ("Notifications", "Notifications"),
        ["Achtergrond"] = ("Background", "Arrière-plan"),
        ["Synchronisatie"] = ("Synchronisation", "Synchronisation"),
        ["Ongelezen bericht"] = ("Unread message", "Message non lu"),
        ["Versie"] = ("Version", "Version"),
        ["Gegevensmap"] = ("Data folder", "Dossier de données"),
        ["Runtime"] = ("Runtime", "Runtime"),
        ["Nu"] = ("Now", "Maintenant"),
        ["Foto zoomt mee bij hover"] = ("Photo zooms along on hover", "La photo zoome au survol"),
        ["De afbeelding zelf zoomt een beetje in terwijl de foto omhoog komt."] = ("The image itself zooms in a little while the photo rises.", "L'image elle-même zoome légèrement pendant que la photo se soulève."),
        ["Andere foto's dimmen bij hover"] = ("Dim other photos on hover", "Atténuer les autres photos au survol"),
        ["De overige foto's in de rij worden zachter terwijl één foto omhoog is."] = ("The other photos in the row fade back while one photo is raised.", "Les autres photos de la rangée s'estompent pendant qu'une photo est soulevée."),
        ["Bestandstype-badge"] = ("File type badge", "Badge de type de fichier"),
        ["Toont een klein label (PNG, HEIC, MOV…) op foto's die geen JPG zijn."] = ("Shows a small label (PNG, HEIC, MOV…) on photos that are not JPG.", "Affiche une petite étiquette (PNG, HEIC, MOV…) sur les photos qui ne sont pas des JPG."),
        ["Handje als muisaanwijzer"] = ("Hand pointer", "Curseur en forme de main"),
        ["De muisaanwijzer wordt een handje boven een foto."] = ("The mouse pointer becomes a hand over a photo.", "Le pointeur devient une main au-dessus d'une photo."),
        ["Typ om te zoeken"] = ("Type to search", "Taper pour rechercher"),
        ["Begin met typen in de lijst om meteen in het zoekveld te beginnen."] = ("Start typing in the list to jump straight into the search box.", "Commencez à taper dans la liste pour aller directement dans le champ de recherche."),
        ["Ongelezen-badge op de taakbalk"] = ("Unread badge on the taskbar", "Badge de non lus dans la barre des tâches"),
        ["Toont het aantal ongelezen berichten als rode badge op het taakbalkpictogram."] = ("Shows the number of unread messages as a red badge on the taskbar icon.", "Affiche le nombre de messages non lus sous forme de badge rouge sur l'icône de la barre des tâches."),
        ["Ongelezen in systeemvak-tooltip"] = ("Unread in tray tooltip", "Non lus dans l'infobulle de la zone de notification"),
        ["De tooltip van het systeemvakpictogram toont het aantal ongelezen berichten."] = ("The tray icon tooltip shows the number of unread messages.", "L'infobulle de l'icône de la zone de notification affiche le nombre de messages non lus.")
    };

    private static readonly (Regex Rx, string En, string Fr)[] Patterns =
    {
        (new Regex(@"^(\d[\d.,]*) geselecteerd$"), "$1 selected", "$1 sélectionné(s)"),
        (new Regex(@"^Foto's – (\d+) geselecteerd$"), "Photos – $1 selected", "Photos – $1 sélectionné(s)"),
        (new Regex(@"^(\d+) bijlagen toegevoegd aan nieuw bericht$"), "$1 attachments added to new message", "$1 pièces jointes ajoutées au nouveau message"),
        (new Regex(@"^Ga naar (.+)$"), "Go to $1", "Aller à $1"),
        (new Regex(@"^(\d+) ongelezen$"), "$1 unread", "$1 non lu(s)"),
        (new Regex(@"^(\d+) van (\d+) geëxporteerd$"), "$1 of $2 exported", "$1 sur $2 exportés"),
        (new Regex(@"^(\d+) items$"), "$1 items", "$1 éléments"),
    };

    private static readonly CultureInfo Orig = CultureInfo.CurrentCulture;
    private static readonly Dictionary<string, string> Rev = BuildRev();
    private static string[]? _longKeys;
    private static bool _switching, _hooked, _langMeta;

    private static readonly Regex ShortcutRx = new(@"^(.*?)(\s*\((?:[^)]*(?:Ctrl|Alt|Shift|F\d|Del|Esc|Backspace|Enter|Spatie|Space|←|→)[^)]*)\))$", RegexOptions.Compiled);
    private static readonly Regex TailRx = new(@"^(.*?)(\s*(?:\.\.\.|…|:)\s*)$", RegexOptions.Compiled);

    public static event Action? LanguageChanged;

    private static Dictionary<string, string> BuildRev()
    {
        var r = new Dictionary<string, string>();
        foreach (var kv in D)
        {
            if (kv.Value.En != kv.Key && !D.ContainsKey(kv.Value.En)) r.TryAdd(kv.Value.En, kv.Key);
            if (kv.Value.Fr != kv.Key && !D.ContainsKey(kv.Value.Fr)) r.TryAdd(kv.Value.Fr, kv.Key);
        }
        return r;
    }

    private static System.Windows.Threading.DispatcherTimer? _sweeper;
    private static int _visited, _changed, _sweeps, _loadedHits;
    private static string _lastError = "";

    public static void Init()
    {
        Lang = Db.Settings.Language is "en" or "fr" ? Db.Settings.Language : "nl";
        Hook();
        ApplyCulture();
        StartSweeper();
    }

    /// <summary>Safety net: while a non-Dutch language is active every open window is re-checked a few times per second,
    /// so texts that are set after a control was loaded are translated as well.</summary>
    private static void StartSweeper()
    {
        if (_sweeper == null)
        {
            _sweeper = new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(700) };
            _sweeper.Tick += (_, _) =>
            {
                if (Lang == "nl") { _sweeper!.Stop(); return; }
                WalkAll();
            };
        }
        if (Lang != "nl" && !_sweeper.IsEnabled) _sweeper.Start();
    }

    /// <summary>Human-readable status, shown by the "Taaldiagnose" button.</summary>
    public static string Diagnose() =>
        "Taal / Language: " + Lang + "\n" +
        "Woordenboek / entries: " + D.Count + "\n" +
        "Controles bezocht (laatste ronde) / visited: " + _visited + "\n" +
        "Teksten vertaald (totaal) / translated: " + _changed + "\n" +
        "Loaded-gebeurtenissen / loaded events: " + _loadedHits + "\n" +
        "Controles gedaan / sweeps: " + _sweeps + "\n" +
        "Laatste fout / last error: " + (_lastError.Length == 0 ? "-" : _lastError);

    private static void Hook()
    {
        if (_hooked) return;
        _hooked = true;
        EventManager.RegisterClassHandler(typeof(FrameworkElement), FrameworkElement.LoadedEvent, new RoutedEventHandler(OnLoaded));
        EventManager.RegisterClassHandler(typeof(FrameworkContentElement), FrameworkContentElement.LoadedEvent, new RoutedEventHandler(OnLoaded));
    }

    private static void ApplyCulture()
    {
        var ci = Lang == "en" ? new CultureInfo("en-GB") : Lang == "fr" ? new CultureInfo("fr-FR") : Orig;
        CultureInfo.DefaultThreadCurrentCulture = ci;
        CultureInfo.DefaultThreadCurrentUICulture = ci;
        CultureInfo.CurrentCulture = ci;
        CultureInfo.CurrentUICulture = ci;
        if (Lang != "nl" && !_langMeta)
        {
            _langMeta = true;
            try { FrameworkElement.LanguageProperty.OverrideMetadata(typeof(FrameworkElement), new FrameworkPropertyMetadata(XmlLanguage.GetLanguage(ci.IetfLanguageTag))); } catch { }
        }
    }

    /// <summary>Switches the language immediately: every open window is re-translated and the main window is rebuilt.</summary>
    public static void SetLanguage(string lang)
    {
        if (lang is not ("en" or "fr")) lang = "nl";
        Db.Settings.Language = lang;
        Db.Save();
        Lang = lang;
        ApplyCulture();
        WalkAll();
        try { LanguageChanged?.Invoke(); } catch (Exception ex) { _lastError = ex.Message; App.LogCrash("Loc.LanguageChanged", ex); }
        WalkAll();
        StartSweeper();
        if (lang == "nl") { var s = _sweeper; s?.Stop(); }
    }

    /// <summary>Re-translates all open windows right now.</summary>
    public static void Refresh() { if (Lang != "nl") WalkAll(); }

    private static void WalkAll()
    {
        _switching = true;
        _visited = 0;
        _sweeps++;
        try
        {
            foreach (Window w in Application.Current.Windows.Cast<Window>().ToList())
                if (w.IsVisible || w.IsLoaded) Walk(w, new HashSet<DependencyObject>());
        }
        catch (Exception ex) { _lastError = ex.Message; App.LogCrash("Loc.Walk", ex); }
        finally { _switching = false; }
    }

    public static string For(string lang, string s)
    {
        if (lang == "nl" || !D.TryGetValue(s, out var t)) return s;
        return lang == "en" ? t.En : t.Fr;
    }

    private static string? Lookup(string s)
    {
        string? key = D.ContainsKey(s) ? s : Rev.TryGetValue(s, out var k) ? k : null;
        if (key == null) return null;
        if (Lang == "nl") return key;
        var t = D[key];
        return Lang == "en" ? t.En : t.Fr;
    }

    /// <summary>Translates a Dutch (or already translated) UI string. Unknown strings are returned unchanged.</summary>
    public static string T(string? s)
    {
        if (string.IsNullOrEmpty(s)) return s ?? "";
        if (Lang == "nl" && !_switching) return s;
        var r = Lookup(s);
        if (r != null) return r;

        // "Text..." / "Text…" / "Text:" variants and keyboard-shortcut hints such as "Archiveren (Ctrl+E)"
        var m = TailRx.Match(s);
        if (m.Success && m.Groups[1].Length > 1)
        {
            var core = Lookup(m.Groups[1].Value);
            if (core != null)
            {
                var tail = m.Groups[2].Value.Trim();
                if (tail.StartsWith('.')) tail = "…";
                if (Lang == "fr" && tail == ":") tail = " :";
                return core + tail + (m.Groups[2].Value.EndsWith(' ') ? " " : "");
            }
        }
        m = ShortcutRx.Match(s);
        if (m.Success && m.Groups[1].Length > 1)
        {
            var core = T(m.Groups[1].Value);
            if (core != m.Groups[1].Value) return core + m.Groups[2].Value;
        }
        var trimmed = s.Trim();
        if (trimmed != s && trimmed.Length > 1)
        {
            var tr = Lookup(trimmed);
            if (tr != null) return s.Substring(0, s.Length - s.TrimStart().Length) + tr + s.Substring(s.TrimEnd().Length);
        }
        if (Lang != "nl")
            foreach (var (rx, en, fr) in Patterns)
                if (rx.IsMatch(s)) return rx.Replace(s, Lang == "en" ? en : fr);
        return s;
    }

    /// <summary>Like <see cref="T"/>, but also translates known phrases inside longer messages (dialogs, notices, status lines).</summary>
    public static string TM(string? s)
    {
        if (string.IsNullOrEmpty(s)) return s ?? "";
        if (Lang == "nl") return _switching ? T(s) : s;
        var exact = T(s);
        if (exact != s) return exact;
        _longKeys ??= D.Keys.Where(k => k.Length >= 8).OrderByDescending(k => k.Length).ToArray();
        foreach (var key in _longKeys)
        {
            if (!s.Contains(key, StringComparison.Ordinal)) continue;
            var t = D[key];
            s = s.Replace(key, Lang == "en" ? t.En : t.Fr, StringComparison.Ordinal);
        }
        return s;
    }

    private static void Walk(DependencyObject? d, HashSet<DependencyObject> seen)
    {
        if (d == null || !seen.Add(d)) return;
        _visited++;
        Apply(d);
        try
        {
            if (d is System.Windows.Media.Visual or System.Windows.Media.Media3D.Visual3D)
            {
                int n = System.Windows.Media.VisualTreeHelper.GetChildrenCount(d);
                for (int i = 0; i < n; i++)
                {
                    try { Walk(System.Windows.Media.VisualTreeHelper.GetChild(d, i), seen); } catch (Exception ex) { _lastError = ex.Message; }
                }
            }
            if (d is FrameworkElement or FrameworkContentElement)
                foreach (var c in LogicalTreeHelper.GetChildren(d))
                    if (c is DependencyObject dc) { try { Walk(dc, seen); } catch (Exception ex) { _lastError = ex.Message; } }
            if (d is FrameworkElement fe)
            {
                if (fe.ContextMenu != null) Walk(fe.ContextMenu, seen);
                if (fe.ToolTip is DependencyObject td) Walk(td, seen);
            }
        }
        catch (Exception ex) { _lastError = ex.Message; }
    }

    private static void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (Lang == "nl" && !_switching) return;
        _loadedHits++;
        if (sender is DependencyObject d) Apply(d);
    }

    private static void Apply(DependencyObject sender)
    {
        try
        {
            switch (sender)
            {
                case Run run:
                    if (!BindingOperations.IsDataBound(run, Run.TextProperty)) { var rn = T(run.Text); if (rn != run.Text) { run.Text = rn; _changed++; } }
                    break;
                case TextBlock tb:
                    if (!BindingOperations.IsDataBound(tb, TextBlock.TextProperty) && !Equals(tb.Tag, "noloc") && tb.Inlines.Count <= 1 && tb.Text.Length < 400)
                    { var n = TM(tb.Text); if (n != tb.Text) { tb.Text = n; _changed++; } }
                    break;
                case Window w:
                    if (!string.IsNullOrEmpty(w.Title) && !BindingOperations.IsDataBound(w, Window.TitleProperty)) { var nt = TM(w.Title); if (nt != w.Title) { w.Title = nt; _changed++; } }
                    break;
                case HeaderedItemsControl hi:
                    if (hi.Header is string h && !BindingOperations.IsDataBound(hi, HeaderedItemsControl.HeaderProperty)) { var nh = TM(h); if (nh != h) { hi.Header = nh; _changed++; } }
                    break;
                case HeaderedContentControl hc:
                    if (hc.Header is string hh && !BindingOperations.IsDataBound(hc, HeaderedContentControl.HeaderProperty)) { var nh2 = TM(hh); if (nh2 != hh) { hc.Header = nh2; _changed++; } }
                    break;
                case ContentControl cc:
                    if (cc.Content is string c && !BindingOperations.IsDataBound(cc, ContentControl.ContentProperty)) { var nc = TM(c); if (nc != c) { cc.Content = nc; _changed++; } }
                    break;
            }
            if (sender is FrameworkElement fe)
            {
                if (fe.ToolTip is string tip && !BindingOperations.IsDataBound(fe, FrameworkElement.ToolTipProperty)) { var ntip = TM(tip); if (ntip != tip) { fe.ToolTip = ntip; _changed++; } }
                var an = System.Windows.Automation.AutomationProperties.GetName(fe);
                if (!string.IsNullOrEmpty(an)) { var nan = TM(an); if (nan != an) { System.Windows.Automation.AutomationProperties.SetName(fe, nan); _changed++; } }
            }
        }
        catch (Exception ex) { _lastError = ex.Message; }
    }
}

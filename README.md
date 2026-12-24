# SleekMail 4

Een rustige, afgeronde e-mailclient voor Windows 11 in Apple-stijl, met een vernieuwd logo, **licht en donker thema**, browser-tabs en een **Foto's**-tab voor iCloud-foto's.
Ondersteunt iCloud, Gmail, Outlook / Microsoft 365, Yahoo en eigen IMAP/SMTP. C# 12, .NET 8, WPF.

## Wat is nieuw in 4
- **Nieuw logo** (afgeronde "squircle" met envelop en meldingsstip) en nieuw tray-/app-icoon.
- **Thema**: Systeem (volgt Windows live), Licht of Donker. Elk met de juiste Apple-systeemkleuren voor het gekozen thema (Blauw, Indigo, Paars, Roze, Rood, Oranje, Groen, Cyaan, Grafiet). Ook de mailweergave volgt het thema.
- **Ronder en rustiger ontwerp**: grotere hoeken op knoppen, kaarten, rijen en tabs, zachte glas-vlakken (Mica) in beide thema's.
- **Meer sneltoetsen** en een overzicht met **F1**.
- Browser-tabs, Foto's, snelle weergave, overal zoeken en slepen naar mappen (zie hieronder).

## Sneltoetsen (F1 toont ze in de app)
| Toets | Actie |
|---|---|
| Ctrl N | Nieuw bericht |
| R / A / F | Beantwoorden / Allen / Doorsturen |
| E, Del | Archiveren, Verwijderen |
| U, S | Gelezen of ongelezen, Vlag |
| J / K | Volgend / vorig bericht |
| Enter | Bericht in nieuw tabblad |
| / of Ctrl F, Esc | Zoeken, zoekveld wissen |
| 1 2 3 4 | Filter: Alle, Ongelezen, Vlag, Bijlage |
| Ctrl K | Commandopalet (ook thema en accentkleur) |
| Ctrl T / W / Shift+T | Nieuw tabblad, sluiten, gesloten tabblad terug |
| Ctrl Tab, Ctrl PgUp/PgDn, Ctrl 1-9 | Tabs wisselen |
| Ctrl Shift D | Donker / licht |
| Ctrl B | Zijbalk tonen of verbergen |
| Ctrl + / - / 0 | Leesweergave zoomen |
| Ctrl Shift A | Alles als gelezen |
| Ctrl S, Ctrl P | Opslaan als .eml, afdrukken |
| Ctrl , | Instellingen |

## Upgraden vanaf een eerdere versie
Zat er al een `%AppData%\\SleekMail\\data.json` of `cache.db` van een oudere SleekMail-versie? Die worden automatisch herkend: accounts, wachtwoorden (DPAPI), instellingen, contacten en favoriete foto's worden geïmporteerd, de oude `data.json` blijft als `data.json.legacy-<datum>` bewaard en de lokale cache (alleen een kopie van je mail) wordt opnieuw opgebouwd. Outlook/Microsoft 365-accounts vragen één keer opnieuw om in te loggen. Regels worden niet overgenomen.

## Glas (Liquid Glass)
Naast Licht/Donker is er een glasstijl (Instellingen > Glas, of **Ctrl+Shift+G**): *Getint* of *Helder*. Vlakken worden doorschijnend (acryl-achtergrond van Windows 11), randen krijgen een lichtgevende rand en alles past zich aan licht/donker aan. Vereist Windows 11 (22H2 of nieuwer); op oudere systemen blijft het een gewoon vlak ontwerp.

## Foto's en Google Drive (aparte onderdelen)
Rechtsboven in de werkbalk staan de knoppen **Foto's** en **Drive**. Ze openen elk een eigen venster, los van de mailtabs.
- **Foto's** (Ctrl+Shift+P): iCloud Foto's. Klik opent een foto, dubbelklik selecteert, tijdens een selectie schakelt klikken de selectie om; Ctrl/Shift-klik selecteert meerdere. De rasterweergave wordt per rij direct getekend en scrollt met een frame-gesynchroniseerde versnelling.
- **Drive**: bladeren met miniaturen (tegels of lijst, knop in de werkbalk), openen, downloaden, uploaden, nieuwe map en als bijlage mailen. Vereist een Google OAuth client-ID (Instellingen > Algemeen).

### Google Drive geeft 403?
SleekMail toont nu de reden van Google. De meeste gevallen:
1. **De Drive API staat niet aan**: Google Cloud Console > APIs & Services > Library > *Google Drive API* > Inschakelen, in hetzelfde project als je client-ID.
2. **Onvoldoende rechten**: SleekMail vraagt nu één recht (`drive`) in plaats van twee en begint zelf opnieuw met inloggen als Google een rechtenfout geeft. Vink bij het inloggen alle rechten aan.
3. **Toestemmingsscherm in testmodus**: voeg je Google-account toe onder *Test users* (OAuth consent screen / Audience).

## Scherpte (4K), scrollbalken en badges
- **4K / hoge DPI**: de app is per-monitor DPI-bewust (app.manifest), gebruikt hoogwaardige beeldschaling, pixel-uitgelijnde lay-out en een app-icoon van 512 px. iCloud-miniaturen en de volledige foto worden in hogere resolutie geladen op schermen met een grotere schaal (tot 4K/5K). Vensters openen bewust klein (maximaal ~70-80% van het werkgebied).
- **Scrollbalken**: elke scrollbare plek heeft een slanke, afgeronde scrollbalk die vanzelf verdwijnt en verschijnt bij scrollen of als je met de muis in de rand komt (ook in de leesweergave). Instellingen, lijsten, mappen, Foto's en Drive gebruiken dezelfde stijl.
- **Ongelezen**: een rode badge zonder cijfer in de tabs, de mappenlijst en de taakbalk.

## Extra's (4.6)
- **Hogere resolutie**: iCloud-miniaturen tot 640 px en Drive-miniaturen tot 640 px op schermen met een grote schaal (4K), foto's in de viewer tot 7680 px breed gedecodeerd, JPEG-cache op kwaliteit 93, app-icoon van 1024 px.
- **Kleine interacties**: hover op een foto tilt hem licht op en toont een hartje (klik = favoriet); Ctrl + wiel in Foto's wijzigt de grootte van de miniaturen en houdt je scrollpositie vast; in de foto-viewer zoomt het wiel naar de muisaanwijzer met een vloeiende animatie en dubbelklik zoomt naar het aangeklikte punt; Esc sluit het Foto's-venster als er niets geselecteerd is; dubbelklik op de lege tabbalk opent een nieuw tabblad; tabs faden uit bij sluiten; bestanden die je op het hoofdvenster sleept worden bijlagen van een nieuw bericht; kleine meldingen onderaan voor *Inbox zero* en *Alles als gelezen*.

## Experimenteel (Instellingen > Algemeen > Experimenteel)
39 schakelaars voor kleine extra's, elk los aan/uit, met knoppen *Alles aan*, *Alles uit* en *Standaard herstellen*.
- **Foto's**: optillen en rand bij hover, snel-favoriet hartje, datum/bestandsnaam bij hover, fade-in, afgeronde hoeken, video- en wolkbadge, Ctrl+wiel-zoom, spatie = snel bekijken, vloeiend zoomen en fade in de viewer, selectieteller in de titel, map automatisch volgen.
- **E-mail**: rij schuift op bij hover, voorbeeldtekst als tooltip, rijen faden in, kop schuift in, melding na acties, ongelezen in de venstertitel, Inbox zero (melding, confetti, geluid), begroeting in de lege leesweergave.
- **Algemeen**: vloeiend scrollen, scrollbalken automatisch verbergen, zijbalk-animatie, melding bij thema-wissel, bestanden slepen = nieuw bericht, laatste mailbox onthouden, tab-animaties, dubbelklik op tabbalk, vensters faden in, thema-overgang, miniaturen in hoge resolutie, tot 120 fps (herstart nodig).
- **Drive**: miniaturen aan/uit.
Opmerking: de leesweergave is een native WebView2-venster dat altijd boven WPF-onderdelen tekent. Meldingen verschijnen daarom linksonder boven de zijbalk en confetti is alleen zichtbaar buiten de leesruit.

## Instellingen (nieuw ingedeeld)
Zijbalk met iconen en groepen: **Algemeen** (Uiterlijk, Taal en regio, Meldingen en achtergrond), **E-mail** (Lezen en lijst, Accounts, Regels, Synchronisatie en cache), **Media** (Foto's en Drive), **Geavanceerd** (Experimenteel met zoekveld, Verbindingen (OAuth), Onderhoud en info met back-up/herstel van instellingen). Nieuw: eigen accentkleur, animatiesnelheid, tooltip-vertraging, scrollsnelheid en -zachtheid, altijd bovenop, foto-afstand en -hoeken, diavoorstelling-interval, duur van meldingen, miniatuurcache wissen, 46 experimentele schakelaars.

## Installeren op een tweede computer
Start `build-setup.bat`. Daarna staat er één bestand, `SleekMail-Setup.exe`, in de projectmap. Kopieer alleen dat bestand naar de andere computer en dubbelklik: het kiest een map (standaard `%LocalAppData%\Programs\SleekMail`), maakt snelkoppelingen, registreert een verwijderprogramma (Instellingen > Apps) en installeert WebView2 als die ontbreekt. Accounts moeten op de nieuwe computer opnieuw worden toegevoegd (inloggegevens zijn per gebruiker versleuteld).

## Foto-hover instellen
Instellingen > Algemeen > Foto-hover: schuifjes voor snelheid, sterkte en dekking, een kleurkeuze en een live voorbeeld.

## Taal (Instellingen > Algemeen > Taal)
Nederlands, English en Français. De taal wisselt meteen in alle open vensters; daarna kun je kiezen om te herstarten zodat ook alles dat bij het opstarten wordt opgebouwd (datums in lijsten, enz.) wisselt; vaste teksten (knoppen, menu's, tooltips, instellingen, Foto's) en datumnotatie volgen de taal. Foutmeldingen en berichtinhoud blijven zoals ze zijn.

## Foto's (iCloud)
Leest de map van iCloud voor Windows (`Afbeeldingen\iCloud Photos`) of een map naar keuze; Apple biedt geen openbare API voor iCloud Photos. Jaren/Maanden/Dagen/Alles, albums, favorieten (alleen lokaal), video's, zoeken, selecteren, mailen als bijlage, exporteren, verwijderen (Prullenbak) en een viewer met zoom, rotatie, info, diavoorstelling en video. Miniaturen worden gecachet. Voor HEIC/HEVC zijn de gratis Microsoft-extensies *HEIF-afbeeldingsextensies* en *HEVC-video-extensies* nodig.

## Snelheid
Berichten worden bij het opstarten uit de lokale cache voorbereid in het geheugen, de nieuwste mails van elke inbox worden op de achtergrond opgehaald, nieuwe mail is meteen klaar en leesacties wachten niet op schrijfacties.

## Bouwen
1. Installeer de .NET 8 SDK (x64).
2. Dubbelklik `build.bat` (internet nodig voor NuGet-pakketten).
3. Resultaat: `publish\SleekMail.exe`. Vereist de WebView2 Runtime (standaard op Windows 11).
`build.bat` schrijft alles naar `build-log.txt` en blijft open.

## Gegevens
Alles staat in `%AppData%\SleekMail`: `data.json` (instellingen, wachtwoorden en tokens met DPAPI versleuteld), `cache.db`, `folders.json`, `thumbs`, `crash.log`.

## Eenmalige installatie per aanmeldtype
Zie de instellingen en de beschrijving in de eerdere README: iCloud (app-specifiek wachtwoord of eigen OAuth-gegevens), Google (OAuth-client-ID of app-wachtwoord), Microsoft 365 (Azure-app met IMAP/SMTP-rechten), Yahoo (app-wachtwoord).

## Beperkingen
- Deze broncode is niet gecompileerd of op een echte mailserver getest.
- Mica, hoog contrast en "animaties verminderen" worden na een herstart toegepast; thema en accentkleur direct.
- Een Windows 11-vergrendelschermwidget is niet mogelijk voor Win32-apps; er is een bureaubladwidget.

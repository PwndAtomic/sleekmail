# SleekMail

Snelle, moderne mailapp voor Windows (WPF, .NET 8).

## Bouwen
- `build.bat` bouwt `publish\SleekMail.exe`.
- `build-setup.bat` maakt daarnaast `SleekMail-Setup.exe`: één installatiebestand voor een tweede computer.
- GitHub Actions (`.github/workflows/build.yml`) bouwt op een Windows-machine en bewaart `SleekMail.exe` als artifact.

## Functies
- Meerdere accounts (iCloud, Gmail, Microsoft 365, Yahoo, eigen IMAP/SMTP), tabbladen per postvak en per bericht.
- Berichtenlijst gegroepeerd op datum (Vandaag, Gisteren, Deze week, ...), teller met aantal en ongelezen, snelle filters, zoeken in alle mappen.
- Leesvenster met afzender, ontvangers (Aan/Cc), leestijd, bijlagen en een knop om het afzenderadres te kopiëren.
- Regels, automatisch antwoord, uitgesteld verzenden met ongedaan maken, commandopalet (Ctrl+K), sneltoetsen (F1).
- Thema's, Liquid Glass, accentkleur, Nederlands / English / Français.
- Instellingen in categorieën, met experimentele schakelaars, back-up en herstel van instellingen.

## Taal
Kies de taal onder Instellingen > Taal en regio. De knop "Taaldiagnose" laat zien wat er vertaald is.

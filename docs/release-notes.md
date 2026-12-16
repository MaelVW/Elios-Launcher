**Elios Launcher**: ein kostenloser Spiele-Launcher für Windows und macOS. Er holt, installiert, aktualisiert und startet die Spiele von Xiruprojekts (The Evolutionary Warpath, Floppy Hub, KI-Nexus, weitere folgen), mit Bibliothek, Shop, Gemeinschaft (Diskussionen, Werke, Gefährten), Modding und Kommandozeile `elios`. Pakete werden über HTTPS geladen und mit SHA-256 geprüft, installiert wird ohne Adminrechte. Ein kostenloses Konto ist freiwillig: Als Gast spielst du alle kostenlosen Spiele, ohne dass Elios Daten über dich an einen Server sendet.

**Herunterladen:**
- Windows: `EliosSetup-<version>.exe` (Setup, empfohlen) oder `Elios-<version>-win-x64.zip` (ohne Installation).
- Mac mit Apple-Chip (M1 und neuer): `Elios-<version>-macos-arm64.zip`, Mac mit Intel-Chip: `Elios-<version>-macos-x64.zip`. «Elios Launcher» in Programme ziehen und beim ersten Start mit Rechtsklick → «Öffnen» starten (noch nicht von Apple beglaubigt).

**Neu in 0.2.0:**
- Elios läuft jetzt auch auf dem Mac (Apple-Chip und Intel). Die Oberfläche ist neu mit Avalonia gebaut, im gleichen Schwarz-Weiss-Design.
- Der Shop zeigt nur Spiele, die es für dein System gibt.
- Beta-Test: Anmeldung mit Formular in der Bibliothek (mit Konto).
- Datenschutz ergänzt (Mac, Beta-Angaben); Elios fragt deshalb einmal neu nach deiner Zustimmung.

**Deinstallieren:** Windows-Einstellungen → Apps → «Elios Launcher». Einstellungen, Konto und Spiele in `%LOCALAPPDATA%\Elios` bleiben und lassen sich von Hand löschen. Mac: App in den Papierkorb; Daten liegen in `~/Library/Application Support/Elios`.

## Code signing policy

Noch unsigniert: Windows zeigt beim ersten Start eine SmartScreen-Warnung. Die Signierung über SignPath ist beantragt; Regeln siehe [Code signing policy](https://github.com/MaelVW/Elios-Launcher#code-signing-policy).

Datenschutz: [legal/datenschutz.md](https://github.com/MaelVW/Elios-Launcher/blob/main/legal/datenschutz.md)

# Nexus

Ein Spiele-Launcher für Maels eigene Spiele. Spieler installieren **einmal Nexus**, danach lädt, prüft, installiert, aktualisiert und startet Nexus die Spiele selbst: im Fenster oder über die Kommandozeile `nexus`. Erstes Spiel: **Lost in Space**.

![Bibliothek](docs/bilder/installiert.png)

| Download mit Tempo und Restzeit | Einstellungen |
|---|---|
| ![Download](docs/bilder/download.png) | ![Einstellungen](docs/bilder/einstellungen.png) |

## Warum keine SmartScreen-Warnung pro Spiel?

Windows SmartScreen prüft Programme, die eine **Herkunftsmarke** tragen (Mark of the Web, ein unsichtbarer Zusatz `Zone.Identifier`). Diese Marke setzen Browser, Mailprogramme und Chat-Apps auf Dateien, die sie herunterladen. Darum warnt Windows bei jedem `setup.exe` aus dem Browser.

Nexus macht es wie Steam, auf dem normalen Weg:

1. Der Spieler lädt und installiert **nur Nexus**. Dabei kommt (noch) **eine** SmartScreen-Warnung, siehe [Code-Signierung](#code-signierung-die-eine-warnung-für-nexus-selbst).
2. Nexus lädt die Spielpakete (zip) selbst über **HTTPS**, prüft jede Datei mit **SHA-256** aus dem Katalog und entpackt sie in einen Ordner des Benutzers. **Keine Adminrechte, kein Installer pro Spiel.**
3. Dateien, die Nexus selbst schreibt, bekommen keine Herkunftsmarke. Also fragt SmartScreen beim Spielstart nicht nach (geprüft: `Lost-in-Space.exe` hat nach der Installation nur den normalen Datenstrom).

Was Nexus **nicht** macht: SmartScreen abschalten, Herkunftsmarken von Dateien entfernen, die der Spieler anderswo geladen hat, oder sonstige Tricks.

**Ehrlich zu wissen:**

- Auf PCs mit eingeschaltetem **Smart App Control** (Windows 11, meist nur bei Neuinstallationen aktiv) kann Windows unsignierte Programme trotzdem blockieren, egal woher sie kommen. Dagegen hilft nur Signieren (Nexus **und** die Spiele).
- Windows Defender scannt die Dateien wie immer, das ist gewollt.

## Bauen und starten

Voraussetzung: .NET 11 SDK (ist installiert).

```powershell
dotnet build Nexus.slnx
```

- Fenster: `src\Nexus.App\bin\Debug\net11.0-windows\NexusLauncher.exe`
- Kommandozeile: `src\Nexus.Cli\bin\Debug\net11.0\nexus.exe`

Zum Weitergeben (eigenständig, Spieler brauchen kein .NET):

```powershell
.\tools\publish.ps1
```

Ergibt `dist\Nexus\` (Fenster `NexusLauncher.exe` und `nexus.exe` im selben Ordner) und `dist\Nexus-0.1.0-win-x64.zip`.

Desktop-Verknüpfung «Nexus» zu diesem Build (baut ihn, falls er fehlt; `-Katalog` stellt gleich einen Katalog ein):

```powershell
.\tools\desktop-verknuepfung.ps1 -Katalog testdata\katalog\katalog.json
```

## Kommandozeile

```text
nexus list                          Spiele im Katalog und ihr Status
nexus info <spiel>                  Beschreibung, Grösse, Extras
nexus install <spiel>               installieren (mit empfohlenen Extras)
      --extras a,b                  nur diese optionalen Extras
      --alle-extras / --keine-extras
nexus update [<spiel>]              alle (oder ein) installierte Spiele aktualisieren
nexus launch <spiel>                Spiel starten
nexus uninstall <spiel> [--ja]      Spiel entfernen
      --extra <id>                  nur ein Extra entfernen
nexus config                        Einstellungen zeigen
nexus config catalog <url|datei>    Katalog-Quelle setzen
nexus config installdir <ordner>    Installationsordner setzen
nexus config limit <KB/s>           Download-Limit (0 = unbegrenzt)

Für Spieleentwickler:
nexus pack <ordner> <ziel.zip> [--ohne a,b] [--in pfad]   Paket bauen, Katalog-Eintrag ausgeben
nexus hash <datei> [--ziel pfad] [--teile MB --aus ordner]
```

`<spiel>` darf die ID (`lost-in-space`), der Titel oder ein eindeutiger Anfang (`lost`) sein. Fenster und Kommandozeile benutzen dieselbe Bibliothek (`src\Nexus.Core`) und dieselben Daten; während einer Installation sperrt Nexus, damit nicht beide gleichzeitig schreiben.

## So funktioniert es

- **Daten:** `%LOCALAPPDATA%\Nexus\` mit `settings.json`, `installed.json` und einer Kopie des letzten Katalogs (Spielen geht auch offline). Zum Testen kann die Umgebungsvariable `NEXUS_HOME` einen anderen Ordner setzen.
- **Spiele:** standardmässig `%LOCALAPPDATA%\Nexus\Spiele\<id>\`, in den Einstellungen änderbar.
- **Download:** HTTPS (http nur für `localhost` zum Testen), oder lokale Dateien. Abgebrochene Downloads setzen beim nächsten Versuch fort. Grosse Dateien dürfen in Teilen vorliegen (GitHub Releases erlauben höchstens 2 GB pro Datei).
- **Update:** Die neue Version wird ganz geladen, geprüft und entpackt, erst dann wird die alte ersetzt. Extras (z.B. Sprachmodelle) und eigene Dateien im Spielordner bleiben erhalten. Läuft das Spiel noch, bricht Nexus sauber ab, ohne etwas kaputtzumachen.
- **Deinstallieren:** löscht nur den Spielordner, und nur, wenn er wie ein Nexus-Spielordner aussieht.

## Katalog

Der Katalog ist eine JSON-Datei, z.B. `https://…/katalog.json`. Relative Adressen gelten ab dem Ort des Katalogs. Vorlage für Lost in Space: [katalog/lost-in-space.beispiel.json](katalog/lost-in-space.beispiel.json).

```jsonc
{
  "format": 1,
  "name": "Mael Games",
  "games": [{
    "id": "lost-in-space",            // a-z, 0-9, Bindestrich; wird zum Ordnernamen
    "title": "Lost in Space",
    "developer": "Mael",
    "description": "…",               // \n für neue Absätze
    "tags": ["Mech", "Sci-Fi"],
    "version": "0.4.0",               // jede Änderung gilt als Update
    "released": "2026-12-13",
    "banner": "bilder/banner.png",    // optional, breit (ca. 1600×600)
    "icon": "bilder/icon.png",        // optional, quadratisch
    "exe": "Lost-in-Space.exe",       // relativ zum Spielordner
    "arguments": "",                  // optional
    "notes": "Was ist neu …",         // optional
    "package": { "type": "zip", "url": "…zip", "size": 46627884, "sha256": "…", "installedSize": 129568930 },
    "extras": [{
      "id": "modell-klein", "title": "Sprachmodell Qwen3 0.6B", "description": "…",
      "optional": true,               // false = wird immer installiert
      "recommended": true,            // vorausgewählt
      "version": "1",
      "package": { "type": "file", "url": "…gguf", "size": 804753344, "sha256": "…",
                   "target": "models/qwen3-0.6b-q8_0.gguf" }
    }]
  }]
}
```

- `type: "zip"` wird entpackt, `type: "file"` landet als einzelne Datei unter `target`.
- Statt `url` geht auch `parts: [{ "url": …, "size": … }, …]`; `sha256` und `size` gelten dann für die zusammengesetzte Datei.
- Extras dürfen keine Dateien des Hauptpakets überschreiben.

## Ein Spiel hinzufügen

1. **Build ohne Extras packen** (Beispiel Lost in Space, Modelle und Engine kommen als Extras):

   ```powershell
   nexus pack C:\Users\mael\ki\Lost-in-Space\Build\LostInSpace lost-in-space-0.4.0.zip --ohne engines,models
   ```

   Nexus gibt den fertigen `package`-Eintrag mit Grösse und SHA-256 aus.
2. **Extras packen**, z.B. die KI-Engine mit ihrem Pfad im Spielordner, und Modelle als Einzeldatei:

   ```powershell
   nexus pack ...\LostInSpace\engines\llama.cpp ki-engine-b11960.zip --in engines/llama.cpp
   nexus hash ...\LostInSpace\models\qwen3-0.6b-q8_0.gguf --ziel models/qwen3-0.6b-q8_0.gguf
   nexus hash ...\LostInSpace\models\qwen3-1.7b-q8_0.gguf --ziel models/qwen3-1.7b-q8_0.gguf --teile 1900 --aus teile
   ```

3. **Dateien hochladen** (z.B. als Assets eines GitHub Release) und die Adressen in den Katalog eintragen.
4. **Katalog hochladen.** Spieler sehen das Spiel beim nächsten Start von Nexus; `nexus update` holt neue Versionen.

Für ein Update: neue Version packen, `version`, `package` (und `notes`) im Katalog ersetzen, hochladen. Fertig.

## Testen

```powershell
.\tools\make-testcatalog.ps1                  # Dummy-Spiel 1.0.0/1.1.0 mit zwei Extras
.\tools\make-testcatalog.ps1 -MitLostInSpace  # zusätzlich Lost in Space aus dem echten Build (~630 MB Pakete)
$env:NEXUS_HOME = "$PWD\testdata\home"        # Testdaten getrennt von den echten
nexus config catalog testdata\katalog\katalog.json
nexus install dummy
nexus launch dummy
nexus config catalog testdata\katalog\katalog-v2.json
nexus update
nexus uninstall dummy --ja
```

Geprüft (14.12.2026): Installieren, Extra nachladen, Starten, Update mit Übernahme eigener Dateien, Abbruch bei laufendem Spiel, falsche Prüfsumme wird erkannt und verworfen, Fortsetzen eines abgebrochenen Downloads über HTTP, unsichere `http://`-Quelle wird abgelehnt, Deinstallieren (Kommandozeile und Fenster). Lost in Space über das Fenster installiert (Spiel, KI-Engine, kleines Modell) und gestartet: Spiel und `llama-server` liefen aus dem Nexus-Ordner mit dem installierten Modell.

Bilder fürs README: `.\tools\screenshot.ps1 docs\bilder\name.png` (nimmt das Nexus-Fenster auf, auch wenn es verdeckt ist).

## Code-Signierung (die eine Warnung für Nexus selbst)

Solange `NexusLauncher.exe` und `nexus.exe` nicht signiert sind, zeigt Windows beim ersten Start des heruntergeladenen Nexus «Der Computer wurde durch Windows geschützt» (weiter über «Weitere Informationen» → «Trotzdem ausführen»). Möglichkeiten, nichts davon ist gekauft:

- **Azure Artifact Signing** (früher «Trusted Signing»): Microsofts Signierdienst, rund 10 USD pro Monat, sehr bequem in einem Build-Skript. Stand 2025 nur für Firmen in einigen Ländern und Einzelpersonen in USA/Kanada; ob das für die Schweiz inzwischen geht, vorher prüfen.
- **Klassisches Code-Signing-Zertifikat** (OV) einer Zertifizierungsstelle, etwa 100 bis 400 CHF pro Jahr, heute nur noch mit Hardware-Token oder Cloud-Schlüssel. Auch signierte Programme brauchen anfangs etwas «Ruf» bei SmartScreen, die Warnung verschwindet aber viel schneller und Smart App Control lässt sie zu.
- **SignPath Foundation**: kostenloses Signieren für Open-Source-Projekte (nur wenn der Code öffentlich ist).
- **Microsoft Store**: Für Einzelpersonen ist das Konto inzwischen gratis, Store-Apps signiert Microsoft. Für einen Launcher, der andere Programme lädt, gelten aber Store-Regeln; das müsste man genauer anschauen.

Wichtig: Signieren ist nötig für **Nexus selbst**. Die Spiele kommen dank Nexus ohne Warnung an; signiert man sie trotzdem, laufen sie auch auf PCs mit Smart App Control.

## Noch offen

- **Setup für Nexus selbst** (Startmenü-Eintrag, `nexus` im PATH, Eintrag unter «Apps»): z.B. mit Inno Setup oder als MSIX. Bis dahin: zip entpacken und `NexusLauncher.exe` starten.
- **Selbst-Update von Nexus**: später gleich wie bei Spielen (Katalog-Eintrag `launcher`, neue Version laden, prüfen, beim nächsten Start austauschen).
- **Katalog signieren** (z.B. Ed25519-Schlüssel fest in Nexus): Dann könnte auch ein gehackter Webspace keine fremden Pakete unterschieben. Heute schützt HTTPS den Katalog, SHA-256 die Pakete.
- Delta-Updates (nur geänderte Dateien laden), Programm-Icon, Spielzeit-Statistik.

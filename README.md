# Elios Launcher

<img src="docs/bilder/icon.png" width="120" align="right" alt="Elios-Icon: Seraph mit sechs Flügeln, Augenringen und einem Auge in der Mitte">

Ein Spiele-Launcher für die Spiele von Xiruprojekts. Spieler installieren **einmal Elios**, danach holt, prüft, installiert, aktualisiert und startet Elios die Spiele selbst: im Fenster oder über die Kommandozeile `elios`. Erstes Spiel: **Lost in Space**. Elios läuft auf **Windows** und **macOS** (Oberfläche mit [Avalonia](https://avaloniaui.net/)).

## Herunterladen

Auf der [Release-Seite](https://github.com/MaelVW/Elios-Launcher/releases/latest) die Datei für dein System wählen:

| System | Datei | |
|---|---|---|
| Windows 10/11 | `EliosSetup-<version>.exe` | Setup, empfohlen |
| Windows 10/11 | `Elios-<version>-win-x64.zip` | ohne Installation |
| macOS 12+ mit Apple-Chip (M1 und neuer) | `Elios-<version>-macos-arm64.zip` | |
| macOS 12+ mit Intel-Chip | `Elios-<version>-macos-x64.zip` | |

**Mac:** zip öffnen und «Elios Launcher» in den Ordner Programme ziehen. Die App ist noch nicht von Apple beglaubigt. Darum beim **ersten Start** mit der rechten Maustaste (oder Ctrl-Klick) auf die App → «Öffnen» → nochmals «Öffnen». Zeigt macOS nur «beschädigt» oder lässt sich nicht öffnen: Systemeinstellungen → Datenschutz & Sicherheit → «Dennoch öffnen», oder im Terminal einmal `xattr -dr com.apple.quarantine "/Applications/Elios Launcher.app"`. Die Kommandozeile liegt in der App: `"/Applications/Elios Launcher.app/Contents/MacOS/elios"`. Auf dem Mac zeigt der Shop nur Spiele, die eine Mac-Fassung haben (siehe [Katalog](#katalog)).

![Bibliothek](docs/bilder/bibliothek.png)

| Shop | Ablauf einer Installation |
|---|---|
| ![Shop](docs/bilder/shop.png) | ![Installation läuft](docs/bilder/ablauf-laeuft.png) |
| ![Gemeinschaft](docs/bilder/gemeinschaft.png) | ![Vorbereiten](docs/bilder/ablauf-vorbereiten.png) |

## Was Elios kann

- **Shop:** alle Spiele aus dem Katalog, ein Spiel im Fokus. «Holen» legt ein Spiel in die eigene Sammlung (kostenlos) und fragt gleich, ob es installiert werden soll.
- **Bibliothek:** nur die geholten Spiele. Grosses Bild, Spielen, Aktualisieren, Ordner, Deinstallieren, Zusätze (z.B. Sprachmodelle) einzeln laden oder entfernen.
- **Abläufe statt Knopfdruck:** Installieren, Aktualisieren, Deinstallieren und Zusätze laufen als Dialog mit Stufen (I Vorbereiten, II Herunterladen, III Prüfen, IV Entpacken, V Vollendet). Vorher sieht man, was mitkommt, wie gross es ist und wie viel Platz frei ist; währenddessen Tempo und Restzeit; ein Ablauf kann im Hintergrund weiterlaufen.
- **Desktop-Verknüpfung pro Spiel:** Beim Installieren fragt Elios, ob eine Verknüpfung angelegt werden soll (Häkchen im Dialog, in der Kommandozeile eine Rückfrage). Beim Deinstallieren verschwindet sie wieder.
- **Beta-Test:** Jedes Spiel hat in der Bibliothek einen Bereich, um sich für Testversionen anzumelden. Noch ohne Funktion (Knopf «Anmelden» gesperrt, «bald»).
- **Konto (freiwillig) oder Gast:** Nach den Nutzungsbedingungen wählt man Anmelden, Registrieren oder «Als Gast fortfahren». Als Gast gehen alle kostenlosen Spiele und Modding, ohne Daten an den Konto-Server (Kommandozeile: `elios gast`). Gemeinschaft und Profil brauchen ein Konto. Angemeldete Geräte funktionieren auch offline. Konto-Seite über den Knopf oben rechts: Anzeigename, Profilbild, Zwei-Faktor mit Authenticator-App (freiwillig, mit QR-Code), Liste der Geräte mit einzeln abmelden, Konto löschen. Läuft über Supabase (Server in Frankfurt); die Datenbank-Einrichtung steht in [server/supabase.sql](server/supabase.sql). Supabase ist Open Source und kann später auf einem eigenen Server laufen: dann ändert sich nur die Adresse.
- **Nutzungsbedingungen:** Beim ersten Start (und bei jeder neuen Fassung) muss man sie akzeptieren; in der Kommandozeile `elios terms` und `elios terms accept`. Texte als Entwurf in [legal/](legal/), vor dem Release prüfen lassen. Unten im Fenster: Copyright, Version, Links zu Nutzungsbedingungen, Datenschutz, Quellcode und Kontakt.
- **Gemeinschaft:** Diskussionen (Themen pro Spiel mit Antworten), Werke der Spieler (Bilder teilen), Gefährten (Freunde suchen, Anfragen annehmen, sehen wer gerade was spielt) und Neuigkeiten aus dem Katalog. Läuft über Supabase, Einrichtung in [server/gemeinschaft.sql](server/gemeinschaft.sql). Beta-Anmeldung ist in der Datenbank vorbereitet, im Fenster noch gesperrt.
- **Modding:** eigener Reiter. Mods als zip installieren, ein- und ausschalten, entfernen, neue Mods mit Vorlage anlegen. Spiele brauchen dafür `modding` im Katalog, siehe [docs/modding.md](docs/modding.md).
- **Spiele mit eigenem Installer:** Pakettyp `setup` (z.B. Inno-Setup-exe) oder `script` (PowerShell). Elios lädt und prüft den Installer, startet ihn und startet danach das Spiel; den Ordner löscht Elios bei solchen Spielen nie selbst.
- **Gestaltung:** Schwarz-Weiss wie ein Kupferstich, passend zum Icon: Antiqua für Titel, Garamond für Text, Schreibmaschinenschrift für technische Angaben, Eckmarken wie auf einer Druckplatte, fast eckige Knöpfe. Nur die Spielbilder sind farbig, damit man sieht, wie ein Spiel aussieht. Nur Zerstörerisches ist gedämpft rot.

Das Icon (ein «biblisch akkurater» Seraph: sechs Flügel, zwei Ringe voller Augen, ein Auge in der Mitte) zeichnet `tools\make-icon.ps1`; es lässt sich dort anpassen.

## Warum keine SmartScreen-Warnung pro Spiel?

Windows SmartScreen prüft Programme, die eine **Herkunftsmarke** tragen (Mark of the Web, ein unsichtbarer Zusatz `Zone.Identifier`). Diese Marke setzen Browser, Mailprogramme und Chat-Apps auf Dateien, die sie herunterladen. Darum warnt Windows bei jedem `setup.exe` aus dem Browser.

Elios macht es wie Steam, auf dem normalen Weg:

1. Der Spieler lädt und installiert **nur Elios**. Dabei kommt (noch) **eine** SmartScreen-Warnung, siehe [Code-Signierung](#code-signierung-die-eine-warnung-für-elios-selbst).
2. Elios lädt die Spielpakete (zip) selbst über **HTTPS**, prüft jede Datei mit **SHA-256** aus dem Katalog und entpackt sie in einen Ordner des Benutzers. **Keine Adminrechte, kein Installer pro Spiel.**
3. Dateien, die Elios selbst schreibt, bekommen keine Herkunftsmarke. Also fragt SmartScreen beim Spielstart nicht nach (geprüft: `Lost-in-Space.exe` hat nach der Installation nur den normalen Datenstrom).

Was Elios **nicht** macht: SmartScreen abschalten, Herkunftsmarken von Dateien entfernen, die der Spieler anderswo geladen hat, oder sonstige Tricks.

**Ehrlich zu wissen:**

- Auf PCs mit eingeschaltetem **Smart App Control** (Windows 11, meist nur bei Neuinstallationen aktiv) kann Windows unsignierte Programme trotzdem blockieren, egal woher sie kommen. Dagegen hilft nur Signieren (Elios **und** die Spiele).
- Windows Defender scannt die Dateien wie immer, das ist gewollt.

## Bauen und starten

Voraussetzung: .NET SDK 10 oder neuer (Elios zielt auf .NET 10, C# 14; das SDK 11 baut es ebenfalls). Spieler brauchen kein .NET, Setup und zip bringen es mit.

```powershell
dotnet build Elios.slnx
```

- Fenster: `src\Elios.Desktop\bin\Debug\net10.0\EliosLauncher.exe` (auf dem Mac `dotnet run --project src/Elios.Desktop`)
- Kommandozeile: `src\Elios.Cli\bin\Debug\net10.0\elios.exe`

**Setup für Spieler** (Inno Setup 6, ohne Adminrechte):

```powershell
.\tools\make-setup.ps1
```

Ergibt `dist\EliosSetup-<version>.exe`. Es installiert nach `%LOCALAPPDATA%\Programs\Elios`, legt einen Startmenü-Eintrag an, auf Wunsch eine Desktop-Verknüpfung und `elios` im PATH, und erscheint unter «Apps» zum Deinstallieren. Beim Deinstallieren bleiben Einstellungen, Konto und installierte Spiele in `%LOCALAPPDATA%\Elios`. Ein Release auf GitHub (Tag `v…`) enthält Setup und zip automatisch.

![Setup](docs/bilder/setup.png)

Nur den Programmordner bauen (eigenständig, Spieler brauchen kein .NET):

```powershell
.\tools\publish.ps1
```

Ergibt `dist\Elios\` (Fenster `EliosLauncher.exe` und `elios.exe` im selben Ordner) und `dist\Elios-0.2.0-win-x64.zip`.

Desktop-Verknüpfung «Elios Launcher» (mit Engel-Icon) zu diesem Build (baut ihn, falls er fehlt; `-Katalog` stellt gleich einen Katalog ein):

```powershell
.\tools\desktop-verknuepfung.ps1 -Katalog testdata\katalog\katalog.json
```

## Kommandozeile

```text
elios list                          Spiele im Katalog und ihr Status
elios info <spiel>                  Beschreibung, Grösse, Extras
elios add <spiel>                   Spiel aus dem Shop in die Sammlung holen
elios install <spiel>               installieren (mit empfohlenen Extras)
      --verknuepfung / --ohne-verknuepfung   Desktop-Verknüpfung (sonst Rückfrage)
      --extras a,b                  nur diese optionalen Extras
      --alle-extras / --keine-extras
elios update [<spiel>]              alle (oder ein) installierte Spiele aktualisieren
elios launch <spiel>                Spiel starten
elios uninstall <spiel> [--ja]      Spiel entfernen
      --extra <id>                  nur ein Extra entfernen
elios config                        Einstellungen zeigen
elios config catalog <url|datei>    Katalog-Quelle setzen
elios config installdir <ordner>    Installationsordner setzen
elios config limit <KB/s>           Download-Limit (0 = unbegrenzt)

Für Spieleentwickler:
elios pack <ordner> <ziel.zip> [--ohne a,b] [--in pfad]   Paket bauen, Katalog-Eintrag ausgeben
elios hash <datei> [--ziel pfad] [--teile MB --aus ordner]
```

`<spiel>` darf die ID (`lost-in-space`), der Titel oder ein eindeutiger Anfang (`lost`) sein. Fenster und Kommandozeile benutzen dieselbe Bibliothek (`src\Elios.Core`) und dieselben Daten; während einer Installation sperrt Elios, damit nicht beide gleichzeitig schreiben.

## So funktioniert es

- **Daten:** `%LOCALAPPDATA%\Elios\` mit `settings.json`, `installed.json` (Sammlung und Installationen) und einer Kopie des letzten Katalogs (Spielen geht auch offline). Zum Testen kann die Umgebungsvariable `ELIOS_HOME` einen anderen Ordner setzen.
- **Spiele:** standardmässig `%LOCALAPPDATA%\Elios\Spiele\<id>\`, in den Einstellungen änderbar.
- **Download:** HTTPS (http nur für `localhost` zum Testen), oder lokale Dateien. Abgebrochene Downloads setzen beim nächsten Versuch fort. Grosse Dateien dürfen in Teilen vorliegen (GitHub Releases erlauben höchstens 2 GB pro Datei).
- **Update:** Die neue Version wird ganz geladen, geprüft und entpackt, erst dann wird die alte ersetzt. Extras (z.B. Sprachmodelle) und eigene Dateien im Spielordner bleiben erhalten. Läuft das Spiel noch, bricht Elios sauber ab, ohne etwas kaputtzumachen.
- **Deinstallieren:** löscht nur den Spielordner, und nur, wenn er wie ein Elios-Spielordner aussieht.

## Katalog

Der öffentliche Katalog liegt in diesem Repo: [katalog/katalog.json](katalog/katalog.json) (Standard in Elios, über `raw.githubusercontent.com`). Darin: Lost in Space (zip plus Zusätze KI-Engine, zwei Sprachmodelle, das grosse in zwei Teilen, und Bordstimme, alle aus dem Repo `MaelVW/Releases`), The Evolutionary Warpath (zip aus seinem Release), Floppy Hub (Inno-Setup) und KI-Nexus (Installationsskript). Bilder liegen in `katalog/bilder/`. Der Katalog ist eine JSON-Datei, z.B. `https://…/katalog.json`. Relative Adressen gelten ab dem Ort des Katalogs. Der Eintrag von Lost in Space ist zugleich das vollständigste Beispiel.

```jsonc
{
  "format": 1,
  "name": "Xiruprojekts",
  "games": [{
    "id": "lost-in-space",            // a-z, 0-9, Bindestrich; wird zum Ordnernamen
    "title": "Lost in Space",
    "developer": "Xiruprojekts",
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

**Mac-Fassung:** Die Felder oben gelten für Windows. Ein Block `macos` macht ein Spiel auch auf dem Mac verfügbar; darin stehen nur die Felder, die sich unterscheiden (`version`, `exe`, `arguments`, `package`, `extras`, `installPath`, `setupArguments`, `uninstaller`). `"windows": false` blendet ein Spiel unter Windows aus (nur Mac).

```jsonc
"macos": {
  "exe": "KI-Nexus.app",              // eine .app startet Elios mit «open», sonst die Datei direkt
  "package": { "type": "zip", "url": "…-macos.zip", "size": 1234, "sha256": "…" },
  "extras": []                        // ohne Angabe: keine Zusätze auf dem Mac
}
```

- `type: "zip"` behält die Unix-Rechte aus dem zip (ausführbare Dateien bleiben ausführbar).
- `type: "script"` mit einer `.sh`-Adresse führt Elios auf dem Mac mit `bash` aus; Windows-Setups (`type: "setup"`) gibt es auf dem Mac nicht.
- `installPath` darf `~/…` enthalten (Benutzerordner).

## Ein Spiel hinzufügen

1. **Build ohne Extras packen** (Beispiel Lost in Space, Modelle und Engine kommen als Extras):

   ```powershell
   elios pack C:\Users\mael\ki\Lost-in-Space\Build\LostInSpace lost-in-space-0.4.0.zip --ohne engines,models
   ```

   Elios gibt den fertigen `package`-Eintrag mit Grösse und SHA-256 aus.
2. **Extras packen**, z.B. die KI-Engine mit ihrem Pfad im Spielordner, und Modelle als Einzeldatei:

   ```powershell
   elios pack ...\LostInSpace\engines\llama.cpp ki-engine-b11960.zip --in engines/llama.cpp
   elios hash ...\LostInSpace\models\qwen3-0.6b-q8_0.gguf --ziel models/qwen3-0.6b-q8_0.gguf
   elios hash ...\LostInSpace\models\qwen3-1.7b-q8_0.gguf --ziel models/qwen3-1.7b-q8_0.gguf --teile 1900 --aus teile
   ```

3. **Dateien hochladen** (z.B. als Assets eines GitHub Release) und die Adressen in den Katalog eintragen.
4. **Katalog hochladen.** Spieler sehen das Spiel beim nächsten Start von Elios; `elios update` holt neue Versionen.

Für ein Update: neue Version packen, `version`, `package` (und `notes`) im Katalog ersetzen, hochladen. Fertig.

## Testen

```powershell
.\tools\make-testcatalog.ps1                  # Dummy-Spiel 1.0.0/1.1.0 mit zwei Extras
.\tools\make-testcatalog.ps1 -MitLostInSpace  # zusätzlich Lost in Space aus dem echten Build (~630 MB Pakete)
$env:ELIOS_HOME = "$PWD\testdata\home"        # Testdaten getrennt von den echten
elios config catalog testdata\katalog\katalog.json
elios install dummy
elios launch dummy
elios config catalog testdata\katalog\katalog-v2.json
elios update
elios uninstall dummy --ja
```

Geprüft (14.12.2026): Installieren, Extra nachladen, Starten, Update mit Übernahme eigener Dateien, Abbruch bei laufendem Spiel, falsche Prüfsumme wird erkannt und verworfen, Fortsetzen eines abgebrochenen Downloads über HTTP, unsichere `http://`-Quelle wird abgelehnt, Deinstallieren (Kommandozeile und Fenster), Holen aus dem Shop, Abläufe mit Stufen im Fenster, Desktop-Verknüpfung wird angelegt und beim Deinstallieren entfernt. Lost in Space über das Fenster installiert (Spiel, KI-Engine, kleines Modell) und gestartet: Spiel und `llama-server` liefen aus dem Elios-Ordner mit dem installierten Modell.

Bilder fürs README: `.\tools\screenshot.ps1 docs\bilder\name.png` (nimmt das Elios-Fenster auf, auch wenn es verdeckt ist).

## Code signing policy

Elios soll kostenlos über die SignPath Foundation signiert werden (beantragt am 14.12.2026, Stand: [docs/signierung.md](docs/signierung.md)). Bis dahin sind die Dateien unsigniert, und Windows zeigt beim ersten Start des Setups eine SmartScreen-Warnung («Weitere Informationen» → «Trotzdem ausführen»).

Sobald die Signierung aktiv ist, gilt:

- Free code signing provided by [SignPath.io](https://about.signpath.io), certificate by [SignPath Foundation](https://signpath.org).
- Committers and reviewers: [MaelVW](https://github.com/MaelVW)
- Approvers: [MaelVW](https://github.com/MaelVW)
- Signiert werden nur Dateien, die GitHub Actions aus diesem Repo baut (`EliosLauncher.exe`, `elios.exe`, die eigenen DLLs und das Setup). Jedes Release gibt der Entwickler einzeln frei.

**Privacy policy:** [legal/datenschutz.md](legal/datenschutz.md). Elios überträgt Daten nur an den Katalog und die Download-Adressen der Spiele sowie, nur mit Konto, für Konto und Gemeinschaft an Supabase (Server in Frankfurt). Als Gast geht nichts an den Konto-Server. Der Datenschutz wird während der Installation angezeigt; «spielt gerade» ist ab Werk aus und lässt sich im Setup und in den Einstellungen einschalten.

## Noch offen

- **Signierung** über SignPath (Antrag offen, siehe oben). Auf dem Mac: Beglaubigung (Notarisierung) über ein Apple-Entwicklerkonto (99 USD im Jahr), dann entfällt der Rechtsklick beim ersten Start.
- **Mac-Fassungen der Spiele**: Im Katalog hat noch kein Spiel einen `macos`-Block.
- **Selbst-Update von Elios**: später gleich wie bei Spielen (Katalog-Eintrag `launcher`, neue Version laden, prüfen, beim nächsten Start austauschen).
- **Katalog signieren** (z.B. Ed25519-Schlüssel fest in Elios): Dann könnte auch ein gehackter Webspace keine fremden Pakete unterschieben. Heute schützt HTTPS den Katalog, SHA-256 die Pakete.
- Delta-Updates (nur geänderte Dateien laden), Programm-Icon, Spielzeit-Statistik.

## Lizenz

MIT, siehe [LICENSE](LICENSE). Die Spiele haben ihre eigenen Lizenzen.

# Elios-Erweiterungen (Format 1): Vorgabe für Spiele und Apps

Elios soll Spiele und Apps von Xiruprojekts leicht erweiterbar machen. Spieler wählen im Reiter **Modding** ein Spiel und sehen dort, welche Arten von Erweiterungen es gibt. Diese Seite ist der gemeinsame Vertrag: Jedes Spiel baut einen Lader dafür, Elios kümmert sich um Installieren, Ein- und Ausschalten und Teilen.

## Zwei Arten

| Art (`kind`) | Wofür | Beispiel |
|---|---|---|
| `tab` | Ein **zusätzlicher Reiter** in einer App, die selbst Reiter hat | Floppy Hub, KI-Nexus: neuer Reiter «Notizen», «Wetter», «Mein Werkzeug» |
| `mod` | **Verändert das Spiel**: Inhalte, Regeln, Aussehen, Optionen | Lost in Space: neue Mech-Farben, andere Gegnerwerte, neue Welt |

Ein Spiel sagt im Katalog, welche Arten es kann (`modding.kinds`).

## Ordner

- Aktive Erweiterungen: `<Spielordner>/mods/<id>/`, ausgeschaltete: `<Spielordner>/mods.aus/<id>/`. Elios verschiebt beim Ein- und Ausschalten; das Spiel liest **nur** `mods/`.
- Ein Spiel, das seine Daten anderswo hat, darf im Katalog einen anderen Ordner nennen (`modding.folder`, relativ zum Spielordner).
- Jede Erweiterung bleibt in ihrem eigenen Ordner: Sie liest und schreibt nur dort (und in den Schnittstellen, die das Spiel ihr gibt).

## mod.json

```json
{
  "format": 1,
  "id": "notizen",
  "name": "Notizen",
  "version": "1.0.0",
  "author": "Name",
  "description": "Ein Reiter für schnelle Notizen.",
  "game": "ki-nexus",
  "gameVersion": "1.22.0",
  "kind": "tab",
  "entry": "index.html",
  "icon": "icon.png",
  "options": [
    { "id": "farbe", "label": "Farbe", "type": "choice", "choices": ["hell", "dunkel"], "default": "dunkel" },
    { "id": "anzahl", "label": "Anzahl", "type": "number", "min": 1, "max": 50, "default": 10 },
    { "id": "aktiv", "label": "Beim Start öffnen", "type": "bool", "default": false }
  ],
  "permissions": []
}
```

- `id`: a–z, 0–9, Bindestrich; gleich dem Ordnernamen.
- `gameVersion`: kleinste Spielversion, mit der die Erweiterung läuft.
- `entry`: Einstiegsdatei, relativ zum Erweiterungsordner. Was darin steht, legt das Spiel fest (z.B. eine HTML-Seite für einen Reiter, eine JSON-Datei mit Werten oder ein Skript für ein Unity-Spiel). Das Spiel beschreibt das in seiner Modding-Anleitung.
- `options`: Einstellungen, die der Spieler wählen kann (`bool`, `number`, `choice`, `text`). Die gewählten Werte stehen in `<Erweiterung>/einstellungen.json` (`{ "farbe": "hell" }`); fehlt die Datei, gelten die `default`-Werte. Elios zeigt die Optionen später im Modding-Reiter; das Spiel darf sie auch selbst anzeigen.
- `permissions`: was die Erweiterung über ihren Ordner hinaus braucht, z.B. `"netz"`, `"ki"`, `"dateien"`. Das Spiel gibt nur frei, was hier steht. Elios zeigt die Liste vor dem Installieren an.

## Was jedes Spiel liefern muss

1. **Lader:** Beim Start alle `mods/*/mod.json` lesen, nur `format: 1`, passende `game` und `gameVersion` laden. Ungültige oder fehlerhafte Erweiterungen überspringen und melden (Log oder Hinweis), **nie** das Spiel abstürzen lassen.
2. **Arten umsetzen:** `tab` als eigener Reiter mit `name` und `icon`; `mod` über klar beschriebene Stellen (Werte, Inhalte, Ereignisse).
3. **Anleitung:** `docs/modding.md` im Spiel-Repo mit Schnittstelle, Einstiegsdatei und Beispiel.
4. **Beispiel-Erweiterung** im Repo (Ordner `beispiel-mod/` mit `mod.json`), die man als zip in Elios installieren kann.
5. **Katalog-Eintrag** für Elios:
   ```json
   "modding": { "folder": "mods", "docs": "https://github.com/…/docs/modding.md", "kinds": ["tab"] }
   ```

## Privat und öffentlich

- **Privat:** Eine Erweiterung, die jemand als zip installiert oder in Elios selbst anlegt, gilt nur auf seinem Rechner.
- **Öffentlich:** Über die Gemeinschaft in Elios teilen. Jede geteilte Erweiterung prüft Xiruprojekts, bevor andere sie laden können; Elios lädt sie dann mit Prüfsumme (SHA-256) herunter. Für das Spiel ist das gleich: Es liest nur den Ordner.

Elios-Seite (kommt nach): Art und Optionen im Modding-Reiter, Teilen in der Gemeinschaft, Prüfung im Admin-Bereich.

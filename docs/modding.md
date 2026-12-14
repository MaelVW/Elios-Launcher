# Modding mit Elios

Elios macht es Spielern leicht, Spiele zu verändern. Ein **Mod** ist ein Ordner mit einer `mod.json`.

## Für Spieler

Im Reiter **Modding** von Elios:

- **Mod installieren (zip):** zip-Datei wählen, Elios entpackt sie sicher in den Mod-Ordner des Spiels und schaltet sie ein.
- **Ein- und ausschalten:** aktive Mods liegen in `<Spiel>\mods`, ausgeschaltete in `<Spiel>\mods.aus`. Das Spiel liest nur den aktiven Ordner.
- **Eigenes Mod anlegen:** Name eingeben, «Anlegen». Elios erstellt den Ordner mit `mod.json` und `LIESMICH.txt` und öffnet ihn.
- **Weitergeben:** den Mod-Ordner als zip packen.

## mod.json

```json
{
  "id": "schoene-farben",
  "name": "Schöne Farben",
  "version": "1.0",
  "author": "Dein Name",
  "description": "Was dieses Mod verändert.",
  "game": "lost-in-space",
  "gameVersion": "0.4.0"
}
```

## Für Spieleentwickler (Mael)

1. Im Katalog beim Spiel eintragen:

   ```json
   "modding": { "folder": "mods", "docs": "https://…/anleitung" }
   ```

   Erst dann zeigt Elios das Spiel unter «Modding».
2. Im Spiel beim Start alle Unterordner von `mods` lesen (neben der Startdatei), jeweils `mod.json` auswerten und die Dateien des Mods laden, zum Beispiel:
   - Unity: `Path.Combine(Application.dataPath, "..", "mods")`, Texturen mit `ImageConversion.LoadImage`, Einstellungen als JSON, Lua- oder C#-Skripte nur, wenn du das bewusst erlauben willst.
   - Reihenfolge: alphabetisch nach Ordnername, spätere überschreiben frühere.
3. In der Anleitung (`docs`) beschreiben, welche Dateien ein Mod mitbringen darf (z.B. `textures/`, `config/*.json`, `sounds/`).
4. `mods.aus` nie lesen: dort liegen ausgeschaltete Mods.

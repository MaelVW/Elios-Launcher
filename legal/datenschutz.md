# Datenschutz

Fassung vom 14. Dezember 2026. Entwurf, vor dem ersten Release rechtlich prüfen lassen.

## Wer verantwortlich ist

Mael (Name und Kontaktadresse vor dem Release ergänzen). Kontakt vorerst über GitHub: MaelVW.

## Ohne Konto

Ohne Konto speichert Elios nur auf deinem Computer: Einstellungen, die Liste deiner Spiele und eine Kopie des Katalogs (Ordner `%LOCALAPPDATA%\Elios`). Nichts davon wird an Mael gesendet.

## Was beim Herunterladen passiert

Elios lädt den Katalog und die Spielpakete von den Adressen, die im Katalog stehen (zum Beispiel GitHub). Dabei sieht der jeweilige Anbieter wie bei jedem Download deine IP-Adresse und die Uhrzeit. Für diese Daten gelten die Datenschutzregeln des Anbieters.

## Keine Auswertung

Elios sendet keine Nutzungsstatistiken, keine Absturzberichte und keine Werbe-Kennungen.

## Mit Konto

Ein Konto ist freiwillig. Spiele holen und spielen geht auch ohne.

Wenn du ein Konto anlegst, wird gespeichert:

- deine E-Mail-Adresse (zum Anmelden und für Bestätigungs-Mails),
- dein Passwort, aber nur als sicherer Hash, nie im Klartext,
- dein Anzeigename und dein Profilbild (das Bild ist über seine Adresse öffentlich abrufbar),
- das Geheimnis für die Zwei-Faktor-Anmeldung, falls du sie einschaltest,
- deine Anmeldungen pro Gerät: Zeitpunkt, Name des Computers und IP-Adresse, damit du unter «Geräte» siehst, wo du angemeldet bist,
- wann das Konto erstellt wurde und wann du dich zuletzt angemeldet hast.

**Wo:** bei Supabase (Supabase Inc., USA) auf Servern in Frankfurt (EU). Supabase verarbeitet die Daten nur in Maels Auftrag. Bestätigungs-Mails verschickt vorerst ebenfalls Supabase. Später sollen die Konten auf einen eigenen Server umziehen; das wird hier vorher angekündigt.

**Wozu:** nur für die Anmeldung und dein Profil, später für Gemeinschaft und Beta-Test. Keine Werbung, kein Verkauf, keine Weitergabe.

**Wie lange:** bis du das Konto löschst. «Konto löschen» in Elios entfernt Konto, Profil und Profilbild sofort. Technische Protokolle beim Anbieter werden nach kurzer Zeit automatisch gelöscht.

**Auf deinem Computer:** Die Anmeldung liegt verschlüsselt in `%LOCALAPPDATA%\Elios\konto.dat`, lesbar nur für deinen Windows-Benutzer. Abmelden löscht sie.

## Deine Rechte

Du kannst Auskunft, Berichtigung und Löschung deiner Daten verlangen. Ohne Konto genügt es, Elios und den Ordner `%LOCALAPPDATA%\Elios` zu löschen. Mit Konto kannst du es in Elios selbst löschen oder dich über «Kontakt» melden.

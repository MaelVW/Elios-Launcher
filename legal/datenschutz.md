# Datenschutz

Fassung vom 14. Dezember 2026. Entwurf, vor dem ersten Release rechtlich prüfen lassen.

## Wer verantwortlich ist

Xiruprojekts (Kontaktadresse vor dem Release ergänzen). Kontakt vorerst über GitHub: MaelVW.

## Auf deinem Computer

Auf deinem Computer speichert Elios: Einstellungen, die Liste deiner Spiele und eine Kopie des Katalogs (Ordner `%LOCALAPPDATA%\Elios`, auf dem Mac `~/Library/Application Support/Elios`). Nichts davon wird an den Entwickler gesendet.

## Was beim Herunterladen passiert

Elios lädt den Katalog und die Spielpakete von den Adressen, die im Katalog stehen (zum Beispiel GitHub). Dabei sieht der jeweilige Anbieter wie bei jedem Download deine IP-Adresse und die Uhrzeit. Für diese Daten gelten die Datenschutzregeln des Anbieters.

## Keine Auswertung

Elios sendet keine Nutzungsstatistiken, keine Absturzberichte und keine Werbe-Kennungen.

## Mit Konto

Ein Konto ist freiwillig. Als **Gast** nutzt du alle kostenlosen Spiele, ohne dass Elios Daten über dich an einen Server sendet (nur der Katalog und die Spiele werden geladen, siehe oben). Für Gemeinschaft und Profil brauchst du ein Konto.

Wenn du ein Konto anlegst, wird gespeichert:

- deine E-Mail-Adresse (zum Anmelden und für Bestätigungs-Mails),
- dein Passwort, aber nur als sicherer Hash, nie im Klartext,
- dein Anzeigename und dein Profilbild (das Bild ist über seine Adresse öffentlich abrufbar),
- das Geheimnis für die Zwei-Faktor-Anmeldung, falls du sie einschaltest,
- deine Anmeldungen pro Gerät: Zeitpunkt, Name des Computers und IP-Adresse, damit du unter «Geräte» siehst, wo du angemeldet bist,
- wann das Konto erstellt wurde und wann du dich zuletzt angemeldet hast.

**In der Gemeinschaft:** Dein Anzeigename und dein Profilbild sind für alle angemeldeten Spieler sichtbar, ebenso deine Themen, Antworten und geteilten Werke (die Bilder der Werke sind über ihre Adresse öffentlich abrufbar). Deine Gefährten sehen zusätzlich, welches Spiel du gerade spielst und seit wann, aber nur wenn du das im Setup oder in den Einstellungen («Privatsphäre») einschaltest; ab Werk ist es aus. Freundschaftsanfragen sehen nur die beiden Beteiligten. Meldest du dich für den Beta-Test eines Spiels an, speichert Elios dazu dein System (Windows oder macOS) und, falls du sie angibst, Angaben zum Rechner und eine Bemerkung. Das sieht nur Xiruprojekts, um Testversionen zu verteilen; «Abmelden» beim Beta-Test löscht diese Angaben.

**Wo:** bei Supabase (Supabase Inc., USA) auf Servern in Frankfurt (EU). Supabase verarbeitet die Daten nur im Auftrag von Xiruprojekts. Bestätigungs-Mails verschickt vorerst ebenfalls Supabase. Später sollen die Konten auf einen eigenen Server umziehen; das wird hier vorher angekündigt.

**Wozu:** nur für die Anmeldung und dein Profil, später für Gemeinschaft und Beta-Test. Keine Werbung, kein Verkauf, keine Weitergabe.

**Wie lange:** bis du das Konto löschst. «Konto löschen» in Elios entfernt Konto, Profil, Profilbild, Themen, Antworten, Werke und Freundschaften sofort. Einzelne Beiträge und Werke kannst du jederzeit selbst löschen. Technische Protokolle beim Anbieter werden nach kurzer Zeit automatisch gelöscht.

**Auf deinem Computer:** Die Anmeldung liegt in `konto.dat` im Elios-Ordner: unter Windows verschlüsselt und nur für deinen Windows-Benutzer lesbar, auf dem Mac als Datei, die nur dein Benutzer lesen darf. Abmelden löscht sie.

## Deine Rechte

Du kannst Auskunft, Berichtigung und Löschung deiner Daten verlangen. Dein Konto kannst du in Elios selbst löschen («Konto» → «Konto löschen») oder dich über «Kontakt» melden. Danach genügt es, Elios und den Ordner `%LOCALAPPDATA%\Elios` zu löschen.

# Signierung mit SignPath Foundation

Entscheid (14.12.2026): Elios wird Open Source (MIT) und über die **SignPath Foundation** kostenlos signiert.
Das Zertifikat lautet dann auf «SignPath Foundation», nicht auf Mael. Signiert wird nur, was GitHub Actions
aus diesem öffentlichen Repo baut, und erst, nachdem Mael jede Signierung freigegeben hat.

## Ablauf

1. Repo öffentlich auf GitHub, Build mit GitHub Actions läuft (`.github/workflows/build.yml`), Setup wird mitgebaut. ✓
2. Bedingungen von SignPath (signpath.org/terms) erfüllt:
   - OSI-Lizenz MIT, kein fremder geschlossener Code ✓
   - Datenschutz wird im Setup angezeigt, «spielt gerade» ist abschaltbar (ab Werk aus) ✓
   - PATH-Änderung nur als ausdrücklich gewählte Option, Deinstallation über «Apps» ✓
   - Abschnitt «Code signing policy» im README und in den Release-Notizen ✓
   - Produktname «Elios Launcher» und dieselbe Version in allen eigenen Dateien ✓ (Directory.Build.props)
3. **Mael:** Zwei-Faktor-Anmeldung auf GitHub einschalten (Pflicht für alle Teammitglieder, auch später bei SignPath).
4. **Mael:** erstes Release `v0.1.0` (unsigniert) setzen. SignPath signiert nur Projekte, die schon veröffentlicht sind.
5. **Mael:** Antrag stellen auf <https://signpath.org> unter «Apply» (Text unten). SignPath prüft den Ruf des Projekts von Hand; Dauer und Zusage offen.
6. Nach der Zusage: SignPath-Projekt einrichten (Organisation, Projekt `elios-launcher`, Signier-Richtlinie `release-signing`, Artefakt-Konfiguration für die exe/dll im zip und das Setup), in GitHub das Secret `SIGNPATH_API_TOKEN` anlegen, Workflow um `signpath/github-action-submit-signing-request` ergänzen, «Code signing policy» im README auf «aktiv» stellen.
7. Jedes Release bei SignPath freigeben.

**Konto und Datenschutz:** Ein Konto ist freiwillig. Beim ersten Start wählt man Anmelden, Registrieren oder «Als Gast fortfahren»; als Gast sendet Elios keine Daten über den Nutzer an einen Server (nur Katalog und Spiele werden geladen). Damit gibt es für jede Datenübertragung an Supabase eine Möglichkeit, sie zu vermeiden, wie SignPath es verlangt. Der Datenschutz wird bei der Installation gezeigt, «spielt gerade» ist ab Werk aus.

Die Spiele (z.B. Lost in Space) brauchen einen eigenen Antrag, falls sie auch signiert werden sollen
(nur sinnvoll, wenn ihr Code ebenfalls öffentlich ist).

## Antragstext (Entwurf, Englisch)

- **Project name:** Elios Launcher
- **Repository:** https://github.com/MaelVW/Elios-Launcher
- **License:** MIT
- **Description:** A free game launcher for Windows (WPF desktop app plus command line tool `elios`, .NET 11).
  It installs, updates and starts the games of an independent developer: downloads packages over HTTPS, verifies
  SHA-256 checksums from a public catalog and installs per user without admin rights. It also offers a small
  community (discussions, shared screenshots, friends) and a mod manager. Accounts and community data are stored
  in Supabase (EU, Frankfurt) and only for users who create an account; a guest mode works without any account and
  sends no user data. The privacy policy is shown during setup and in the app; the "currently playing" status is
  off by default and can be changed in setup and settings.
- **Download page:** https://github.com/MaelVW/Elios-Launcher/releases (setup `EliosSetup-<version>.exe` and zip)
- **Why signing:** Players install only the launcher; an unsigned launcher triggers SmartScreen and may be blocked
  by Smart App Control. Signing lets players verify that the binary was built from this repository.
- **Build:** GitHub Actions on `windows-latest` (`.github/workflows/build.yml`), output `dist/Elios-<version>-win-x64.zip`.
- **Maintainer:** Mael (GitHub: MaelVW), sole author, reviews and approves every release.

## Code signing policy (steht schon im README; nach der Zusage nur noch auf «aktiv» stellen)

> Free code signing provided by [SignPath.io](https://about.signpath.io), certificate by [SignPath Foundation](https://signpath.org).
>
> - Committers and reviewers: [MaelVW](https://github.com/MaelVW)
> - Approvers: [MaelVW](https://github.com/MaelVW)
>
> Privacy: Elios only contacts the catalog address configured by the user and the download addresses listed in that catalog. It sends no telemetry.

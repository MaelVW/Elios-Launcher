# Signierung mit SignPath Foundation

Entscheid (14.12.2026): Elios wird Open Source (MIT) und über die **SignPath Foundation** kostenlos signiert.
Das Zertifikat lautet dann auf «SignPath Foundation», nicht auf Mael. Signiert wird nur, was GitHub Actions
aus diesem öffentlichen Repo baut, und erst, nachdem Mael jede Signierung freigegeben hat.

## Ablauf

1. Repo öffentlich auf GitHub, Build mit GitHub Actions läuft (`.github/workflows/build.yml`). ✓
2. **Antrag stellen** (Mael): Formular auf <https://signpath.org> unter «Apply». Text unten.
3. Nach der Zusage: SignPath-Projekt einrichten (Organisation, Projekt `elios-launcher`, Signier-Richtlinie `release-signing`),
   in GitHub das Secret `SIGNPATH_API_TOKEN` anlegen, Workflow um den Schritt `signpath/github-action-submit-signing-request` ergänzen.
4. Den Abschnitt «Code signing policy» unten ins README übernehmen (verlangt SignPath).
5. Signieren: `EliosLauncher.exe`, `elios.exe`, `Elios.Core.dll`, `EliosLauncher.dll`, `elios.dll`; später auch das Setup.

Die Spiele (z.B. Lost in Space) brauchen einen eigenen Antrag, falls sie auch signiert werden sollen
(nur sinnvoll, wenn ihr Code ebenfalls öffentlich ist).

## Antragstext (Entwurf, Englisch)

- **Project name:** Elios Launcher
- **Repository:** https://github.com/MaelVW/Elios-Launcher
- **License:** MIT
- **Description:** A small, free game launcher for Windows. It installs, updates and starts the games of an
  independent developer: downloads packages over HTTPS, verifies SHA-256 checksums from a catalog and installs
  per user without admin rights. WPF desktop app plus a command line tool (`elios`), built with .NET 11.
- **Why signing:** Players install only the launcher; an unsigned launcher triggers SmartScreen and may be blocked
  by Smart App Control. Signing lets players verify that the binary was built from this repository.
- **Build:** GitHub Actions on `windows-latest` (`.github/workflows/build.yml`), output `dist/Elios-<version>-win-x64.zip`.
- **Maintainer:** Mael (GitHub: MaelVW), sole author, reviews and approves every release.

## Code signing policy (für das README, nach der Zusage)

> Free code signing provided by [SignPath.io](https://about.signpath.io), certificate by [SignPath Foundation](https://signpath.org).
>
> - Committers and reviewers: [MaelVW](https://github.com/MaelVW)
> - Approvers: [MaelVW](https://github.com/MaelVW)
>
> Privacy: Elios only contacts the catalog address configured by the user and the download addresses listed in that catalog. It sends no telemetry.

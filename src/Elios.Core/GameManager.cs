using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Elios.Core;

public enum GameStatus { NotInstalled, Installed, UpdateAvailable }

/// <summary>
/// Herzstück von Elios: Katalog laden, Spiele installieren, aktualisieren, starten, entfernen.
/// Fenster und Kommandozeile benutzen beide diese Klasse.
/// </summary>
public sealed class GameManager(Settings settings)
{
    public Settings Settings { get; } = settings;
    public InstallState State { get; private set; } = InstallState.Load();
    public Catalog? Catalog { get; private set; }

    static string CachePath => Path.Combine(Settings.DataDir, "catalog-cache.json");
    static string CacheSourcePath => Path.Combine(Settings.DataDir, "catalog-cache.source");
    DateTime stateStamp = StateStamp();

    static DateTime StateStamp() => File.Exists(InstallState.FilePath) ? File.GetLastWriteTimeUtc(InstallState.FilePath) : DateTime.MinValue;

    public void ReloadState() { State = InstallState.Load(); stateStamp = StateStamp(); }

    /// <summary>True, wenn ein anderer Prozess (z.B. die Kommandozeile) installed.json geändert hat.</summary>
    public bool StateChangedOnDisk() => StateStamp() != stateStamp;

    void SaveState() { State.Save(); stateStamp = StateStamp(); }

    // ---------------------------------------------------------------- Katalog

    public async Task<Catalog> LoadCatalogAsync(CancellationToken ct = default)
    {
        var src = Settings.CatalogSource?.Trim() ?? "";
        if (src.Length == 0)
            throw new EliosException("Kein Katalog eingestellt. In den Einstellungen (oder mit 'elios config catalog <quelle>') eine Katalog-Adresse eintragen.");
        var uri = Sources.ToUri(src);
        Sources.EnsureAllowed(uri);
        string text;
        try { text = await Sources.ReadTextAsync(uri, ct); }
        catch (Exception e) when (e is IOException or HttpRequestException or EliosException or UnauthorizedAccessException
                                  || (e is OperationCanceledException && !ct.IsCancellationRequested))
        {
            if (File.Exists(CachePath) && File.Exists(CacheSourcePath) && File.ReadAllText(CacheSourcePath) == uri.AbsoluteUri)
            {
                var cached = Parse(File.ReadAllText(CachePath), uri);
                cached.Offline = true;
                return Catalog = cached;
            }
            throw new EliosException($"Katalog nicht erreichbar ({uri}): {e.Message}", e);
        }
        var cat = Parse(text, uri);
        File.WriteAllText(CachePath, text);
        File.WriteAllText(CacheSourcePath, uri.AbsoluteUri);
        return Catalog = cat;
    }

    static Catalog Parse(string text, Uri uri)
    {
        var cat = Json.Parse<Catalog>(text, "Der Katalog");
        cat.Validate();
        // Nur Spiele für dieses System; auf dem Mac gilt die Mac-Fassung.
        cat.Games = OperatingSystem.IsWindows()
            ? cat.Games.Where(g => g.Windows).ToList()
            : cat.Games.Where(g => g.Macos != null).Select(g => g.ForMac()).ToList();
        cat.Source = uri.AbsoluteUri;
        return cat;
    }

    Catalog RequireCatalog() => Catalog ?? throw new EliosException("Katalog nicht geladen.");

    public Uri? ResolveAsset(string? reference) =>
        string.IsNullOrWhiteSpace(reference) || Catalog == null ? null : Sources.Resolve(Catalog.Source, reference);

    // ---------------------------------------------------------------- Status

    public InstalledGame? Installed(string id)
    {
        var i = State.Find(id);
        return i is { IsPresent: true } ? i : null;
    }

    public GameStatus GetStatus(GameEntry g)
    {
        var i = Installed(g.Id);
        if (i == null) return GameStatus.NotInstalled;
        if (i.Version != g.Version) return GameStatus.UpdateAvailable;
        foreach (var x in g.Extras)
        {
            if (i.Extras.TryGetValue(x.Id, out var ie) ? ie.Version != x.Version : !x.Optional)
                return GameStatus.UpdateAvailable;
        }
        return GameStatus.Installed;
    }

    /// <summary>Gehört das Spiel zur Sammlung (geholt oder installiert)?</summary>
    public bool InLibrary(string id) =>
        State.Library.Contains(id, StringComparer.OrdinalIgnoreCase) || Installed(id) != null;

    /// <summary>Holt ein Spiel aus dem Shop in die Sammlung, ohne etwas zu laden.</summary>
    public void AddToLibrary(string id)
    {
        using var _ = OperationLock.Acquire();
        ReloadState();
        if (!State.Library.Contains(id, StringComparer.OrdinalIgnoreCase)) State.Library.Add(id);
        SaveState();
    }

    /// <summary>Welche Extras werden installiert? null = Pflicht + empfohlene, leer = nur Pflicht.</summary>
    public static List<ExtraEntry> SelectExtras(GameEntry g, IEnumerable<string>? ids)
    {
        var result = g.Extras.Where(x => !x.Optional || (ids == null && x.Recommended)).ToList();
        if (ids == null) return result;
        foreach (var id in ids)
        {
            var x = g.FindExtra(id) ?? throw new EliosException($"{g.Title} hat kein Extra '{id}'. Vorhanden: {string.Join(", ", g.Extras.Select(e => e.Id))}");
            if (!result.Contains(x)) result.Add(x);
        }
        return result;
    }

    // ---------------------------------------------------------------- Installieren

    /// <summary>Installiert ein Spiel samt Extras. Ist es schon installiert, werden nur fehlende Extras nachgeladen.</summary>
    public async Task InstallAsync(GameEntry g, IEnumerable<string>? extraIds, IReporter r, CancellationToken ct = default)
    {
        using var _ = OperationLock.Acquire();
        ReloadState();
        if (g.Package.IsExternal) { await InstallExternalAsync(g, false, r, ct); return; }
        var extras = SelectExtras(g, extraIds);

        var existing = State.Find(g.Id);
        if (existing is { IsPresent: true })
        {
            var missing = extras.Where(x => !existing.Extras.ContainsKey(x.Id)).ToList();
            if (missing.Count == 0) { r.Log($"{g.Title} ist schon installiert."); return; }
            CheckSpace(existing.Path, missing.Sum(x => x.Package.DiskNeed));
            foreach (var x in missing) await InstallExtraCoreAsync(g, existing, x, r, ct);
            return;
        }
        if (existing != null) { State.Games.Remove(existing); SaveState(); }

        var dir = Path.Combine(Path.GetFullPath(Settings.InstallDir), g.Id);
        if (Directory.Exists(dir) && Directory.EnumerateFileSystemEntries(dir).Any())
            throw new EliosException($"Der Ordner {dir} existiert schon und ist nicht leer. Bitte leeren oder einen anderen Installationsordner wählen.");
        Directory.CreateDirectory(Settings.InstallDir);
        CheckSpace(Settings.InstallDir, g.Package.DiskNeed + extras.Sum(x => x.Package.DiskNeed));

        r.Log($"installiere {g.Id} {g.Version} nach {dir}");
        var tmp = TempDirFor(dir);
        var zip = Path.Combine(tmp, $"{g.Id}-{g.Version}.zip");
        await new Downloader(Settings.MaxDownloadKBps).FetchAsync(RequireCatalog().Source, g.Package, zip, g.Title, r, ct);
        var staging = Path.Combine(tmp, g.Id + ".neu");
        Paths.DeleteDir(staging);
        var files = await Task.Run(() => Archive.Extract(zip, staging, g.Title, r, ct), ct);
        EnsureExe(staging, g);
        if (Directory.Exists(dir)) Directory.Delete(dir);
        Directory.Move(staging, dir);
        File.Delete(zip);

        var inst = new InstalledGame
        {
            Id = g.Id, Title = g.Title, Version = g.Version, Path = dir, Exe = g.Exe, Arguments = g.Arguments,
            InstalledAt = DateTime.Now, Files = files,
        };
        State.Games.Add(inst);
        if (!State.Library.Contains(g.Id, StringComparer.OrdinalIgnoreCase)) State.Library.Add(g.Id);
        SaveState();
        r.Log($"{g.Title} {g.Version} installiert ({files.Count} Dateien)");

        foreach (var x in extras) await InstallExtraCoreAsync(g, inst, x, r, ct);
    }

    async Task InstallExtraCoreAsync(GameEntry g, InstalledGame inst, ExtraEntry x, IReporter r, CancellationToken ct)
    {
        var tmp = TempDirFor(inst.Path);
        var label = $"{g.Title}: {x.Title}";
        var dl = Path.Combine(tmp, $"{g.Id}.{x.Id}-{x.Version}{(x.Package.IsFile ? ".bin" : ".zip")}");
        r.Log($"extra {x.Id} {x.Version}");
        await new Downloader(Settings.MaxDownloadKBps).FetchAsync(RequireCatalog().Source, x.Package, dl, label, r, ct);

        var main = new HashSet<string>(inst.Files, StringComparer.OrdinalIgnoreCase);
        inst.Extras.TryGetValue(x.Id, out var old);
        List<string> files;
        if (x.Package.IsFile)
        {
            var rel = Paths.Normalize(x.Package.Target!);
            if (main.Contains(rel)) throw new EliosException($"Extra {x.Id} würde eine Datei des Spiels überschreiben ({rel}).");
            if (old != null) RemoveFiles(inst, old.Files);
            var dst = Paths.Inside(inst.Path, rel);
            Directory.CreateDirectory(Path.GetDirectoryName(dst)!);
            File.Move(dl, dst, true);
            files = [rel];
        }
        else
        {
            var staging = Path.Combine(tmp, $"{g.Id}.{x.Id}.neu");
            Paths.DeleteDir(staging);
            files = await Task.Run(() => Archive.Extract(dl, staging, label, r, ct), ct);
            var clash = files.FirstOrDefault(main.Contains);
            if (clash != null)
            {
                Paths.DeleteDir(staging, true);
                throw new EliosException($"Extra {x.Id} würde eine Datei des Spiels überschreiben ({clash}).");
            }
            if (old != null) RemoveFiles(inst, old.Files);
            foreach (var rel in files)
            {
                var dst = Paths.Inside(inst.Path, rel);
                Directory.CreateDirectory(Path.GetDirectoryName(dst)!);
                File.Move(Paths.Inside(staging, rel), dst, true);
            }
            Paths.DeleteDir(staging, true);
            File.Delete(dl);
        }
        inst.Extras[x.Id] = new InstalledExtra { Version = x.Version, Files = files };
        SaveState();
        r.Log($"{x.Title} {x.Version} installiert");
    }

    // ---------------------------------------------------------------- Aktualisieren

    /// <summary>Bringt ein installiertes Spiel auf den Stand des Katalogs. Gibt false zurück, wenn nichts zu tun war.</summary>
    public async Task<bool> UpdateAsync(GameEntry g, IReporter r, CancellationToken ct = default)
    {
        using var _ = OperationLock.Acquire();
        ReloadState();
        var inst = Installed(g.Id) ?? throw new EliosException($"{g.Title} ist nicht installiert.");
        if (inst.External || g.Package.IsExternal)
        {
            if (inst.Version == g.Version) { r.Log($"{g.Title} ist aktuell ({g.Version})."); return false; }
            await InstallExternalAsync(g, true, r, ct);
            return true;
        }
        bool changed = false;
        if (inst.Version != g.Version)
        {
            await UpdateMainAsync(g, inst, r, ct);
            changed = true;
        }
        foreach (var x in g.Extras)
        {
            bool has = inst.Extras.TryGetValue(x.Id, out var ie);
            if ((has && ie!.Version != x.Version) || (!has && !x.Optional))
            {
                await InstallExtraCoreAsync(g, inst, x, r, ct);
                changed = true;
            }
        }
        if (!changed) r.Log($"{g.Title} ist aktuell ({g.Version}).");
        return changed;
    }

    async Task UpdateMainAsync(GameEntry g, InstalledGame inst, IReporter r, CancellationToken ct)
    {
        r.Log($"update {g.Id} {inst.Version} -> {g.Version}");
        CheckSpace(inst.Path, g.Package.DiskNeed);
        var tmp = TempDirFor(inst.Path);
        var zip = Path.Combine(tmp, $"{g.Id}-{g.Version}.zip");
        await new Downloader(Settings.MaxDownloadKBps).FetchAsync(RequireCatalog().Source, g.Package, zip, g.Title, r, ct);
        var staging = Path.Combine(tmp, g.Id + ".neu");
        Paths.DeleteDir(staging);
        var files = await Task.Run(() => Archive.Extract(zip, staging, g.Title, r, ct), ct);
        EnsureExe(staging, g);

        // Erst jetzt, nach Prüfsumme und Entpacken, wird die alte Version ersetzt.
        var backup = Path.Combine(tmp, g.Id + ".alt");
        Paths.DeleteDir(backup);
        try { Directory.Move(inst.Path, backup); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new EliosException($"{inst.Path} ist gesperrt. Läuft das Spiel noch? Die neue Version liegt bereit, nochmals versuchen. ({e.Message})");
        }
        try { Directory.Move(staging, inst.Path); }
        catch { Directory.Move(backup, inst.Path); throw; }

        // Extras und eigene Dateien (z.B. Einstellungen) aus der alten Version übernehmen.
        var oldMain = new HashSet<string>(inst.Files, StringComparer.OrdinalIgnoreCase);
        int kept = 0;
        foreach (var f in Directory.EnumerateFiles(backup, "*", SearchOption.AllDirectories))
        {
            var rel = Paths.Normalize(Path.GetRelativePath(backup, f));
            if (oldMain.Contains(rel)) continue;
            var dst = Paths.Inside(inst.Path, rel);
            if (File.Exists(dst)) continue;
            Directory.CreateDirectory(Path.GetDirectoryName(dst)!);
            File.Move(f, dst);
            kept++;
        }
        Paths.DeleteDir(backup, true);
        File.Delete(zip);

        inst.Version = g.Version;
        inst.Title = g.Title;
        inst.Exe = g.Exe;
        inst.Arguments = g.Arguments;
        inst.Files = files;
        SaveState();
        r.Log($"{g.Title} ist jetzt auf {g.Version} ({kept} eigene Dateien/Extras übernommen)");
    }

    // ---------------------------------------------------------------- Entfernen

    public Task UninstallAsync(string id, IReporter r)
    {
        using var _ = OperationLock.Acquire();
        ReloadState();
        var inst = State.Find(id) ?? throw new EliosException($"'{id}' ist nicht installiert.");
        if (inst.External)
        {
            // Spiele mit eigenem Installer: dessen Deinstallation starten, den Ordner nie selbst löschen.
            var un = inst.Uninstaller == null ? null : Paths.Inside(inst.Path, inst.Uninstaller);
            if (un != null && File.Exists(un))
            {
                r.Log($"starte Deinstallation von {inst.Title}");
                using var p = Process.Start(new ProcessStartInfo(un) { UseShellExecute = true, WorkingDirectory = inst.Path });
                p?.WaitForExit();
            }
            else r.Log($"Der Ordner {inst.Path} bleibt bestehen; bei Bedarf von Hand löschen.");
        }
        else if (Directory.Exists(inst.Path))
        {
            var full = Path.GetFullPath(inst.Path).TrimEnd(Path.DirectorySeparatorChar);
            if (!Path.GetFileName(full).Equals(inst.Id, StringComparison.OrdinalIgnoreCase) || Path.GetPathRoot(full) == full)
                throw new EliosException($"Sicherheitsstopp: {full} sieht nicht wie ein Elios-Spielordner aus. Bitte von Hand löschen.");
            // Erst umbenennen (scheitert sauber, wenn das Spiel läuft), dann löschen.
            var trash = Path.Combine(TempDirFor(full), inst.Id + ".weg");
            Paths.DeleteDir(trash, true);
            try { Directory.Move(full, trash); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                throw new EliosException($"{full} ist gesperrt. Läuft das Spiel noch? ({e.Message})");
            }
            Paths.DeleteDir(trash, true);
        }
        if (inst.Shortcut is { } lnk && lnk.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) && File.Exists(lnk))
        {
            try { File.Delete(lnk); r.Log("Desktop-Verknüpfung entfernt"); } catch (IOException) { }
        }
        State.Games.Remove(inst);
        SaveState();
        r.Log($"{inst.Title} deinstalliert");
        return Task.CompletedTask;
    }

    public Task RemoveExtraAsync(string gameId, string extraId, IReporter r)
    {
        using var _ = OperationLock.Acquire();
        ReloadState();
        var inst = Installed(gameId) ?? throw new EliosException($"'{gameId}' ist nicht installiert.");
        if (!inst.Extras.Remove(extraId, out var ie)) throw new EliosException($"Extra '{extraId}' ist nicht installiert.");
        RemoveFiles(inst, ie.Files);
        SaveState();
        r.Log($"extra {extraId} entfernt");
        return Task.CompletedTask;
    }

    static void RemoveFiles(InstalledGame inst, IEnumerable<string> files)
    {
        var main = new HashSet<string>(inst.Files, StringComparer.OrdinalIgnoreCase);
        var list = files.Where(f => !main.Contains(f)).ToList();
        foreach (var rel in list)
        {
            var p = Paths.Inside(inst.Path, rel);
            if (File.Exists(p)) { File.SetAttributes(p, FileAttributes.Normal); File.Delete(p); }
        }
        Paths.PruneEmptyDirs(inst.Path, list);
    }

    // ---------------------------------------------------------------- Starten

    public Process Launch(string id)
    {
        ReloadState();
        var inst = Installed(id) ?? throw new EliosException($"'{id}' ist nicht installiert.");
        var exe = Paths.Inside(inst.Path, inst.Exe);
        bool app = IsApp(exe);
        if (!ExeExists(exe)) throw new EliosException($"Startdatei fehlt: {exe}. Bitte neu installieren.");
        ProcessStartInfo psi;
        if (OperatingSystem.IsWindows())
            psi = new ProcessStartInfo(exe) { WorkingDirectory = Path.GetDirectoryName(exe)!, UseShellExecute = true, Arguments = inst.Arguments ?? "" };
        else if (app)
        {
            // Mac-App: ausführbare Dateien sicherstellen, dann über "open" starten (wartet, bis die App beendet ist)
            foreach (var f in Directory.EnumerateFiles(Path.Combine(exe, "Contents", "MacOS"))) MakeExecutable(f);
            psi = new ProcessStartInfo("open", $"-W -a \"{exe}\"" + (string.IsNullOrWhiteSpace(inst.Arguments) ? "" : $" --args {inst.Arguments}")) { UseShellExecute = false };
        }
        else
        {
            MakeExecutable(exe);
            psi = new ProcessStartInfo(exe) { WorkingDirectory = Path.GetDirectoryName(exe)!, UseShellExecute = false, Arguments = inst.Arguments ?? "" };
        }
        return Process.Start(psi) ?? throw new EliosException($"{inst.Title} konnte nicht gestartet werden.");
    }

    /// <summary>Legt eine Desktop-Verknüpfung zum Spiel an (zeigt direkt auf die Startdatei).</summary>
    [SupportedOSPlatform("windows")]
    public string CreateDesktopShortcut(string id)
    {
        using var _ = OperationLock.Acquire();
        ReloadState();
        var inst = Installed(id) ?? throw new EliosException($"'{id}' ist nicht installiert.");
        var exe = Paths.Inside(inst.Path, inst.Exe);
        var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        var name = string.Concat(inst.Title.Split(Path.GetInvalidFileNameChars())).Trim();
        var file = Path.Combine(desktop, (name.Length > 0 ? name : inst.Id) + ".lnk");
        var type = Type.GetTypeFromProgID("WScript.Shell") ?? throw new EliosException("Verknüpfungen werden hier nicht unterstützt.");
        dynamic shell = Activator.CreateInstance(type)!;
        try
        {
            dynamic link = shell.CreateShortcut(file);
            link.TargetPath = exe;
            link.WorkingDirectory = Path.GetDirectoryName(exe)!;
            link.Arguments = inst.Arguments ?? "";
            link.IconLocation = exe + ",0";
            link.Description = $"{inst.Title} (Elios Launcher)";
            link.Save();
            Marshal.FinalReleaseComObject(link);
        }
        finally { Marshal.FinalReleaseComObject(shell); }
        inst.Shortcut = file;
        SaveState();
        return file;
    }

    // ---------------------------------------------------------------- Spiele mit eigenem Installer

    public static string ExternalDir(GameEntry g) => Paths.Expand(g.InstallPath!);

    static void MakeExecutable(string file)
    {
        if (OperatingSystem.IsWindows() || !File.Exists(file)) return;
        var m = File.GetUnixFileMode(file);
        File.SetUnixFileMode(file, m | UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute);
    }

    /// <summary>Lädt den Installer des Spiels, prüft ihn und führt ihn aus. Ist das Spiel schon da (und force false), wird es nur übernommen.</summary>
    async Task InstallExternalAsync(GameEntry g, bool force, IReporter r, CancellationToken ct)
    {
        var dir = ExternalDir(g);
        var exe = Paths.Inside(dir, g.Exe);
        if (force || !ExeExists(exe))
        {
            var tmp = Path.Combine(Settings.DataDir, "downloads");
            Directory.CreateDirectory(tmp);
            bool shell = g.Package.IsScript && !(g.Package.Url ?? "").EndsWith(".ps1", StringComparison.OrdinalIgnoreCase);
            if (!g.Package.IsScript && !OperatingSystem.IsWindows()) throw new EliosException($"Der Installer von {g.Title} läuft nur unter Windows.");
            var file = Path.Combine(tmp, $"{g.Id}-{g.Version}{(!g.Package.IsScript ? ".exe" : shell ? ".sh" : ".ps1")}");
            await new Downloader(Settings.MaxDownloadKBps).FetchAsync(RequireCatalog().Source, g.Package, file, g.Title, r, ct);
            r.Log($"starte den Installer von {g.Title}");
            r.Transfer(new TransferStatus(g.Title, "Installieren", 0, 1));
            var psi = shell
                ? new ProcessStartInfo("/bin/bash", $"\"{file}\" {g.SetupArguments}") { UseShellExecute = false }
                : g.Package.IsScript
                ? new ProcessStartInfo("powershell.exe", $"-NoProfile -ExecutionPolicy Bypass -File \"{file}\" {g.SetupArguments}") { UseShellExecute = true }
                : new ProcessStartInfo(file, g.SetupArguments ?? "") { UseShellExecute = true };
            using (var p = Process.Start(psi) ?? throw new EliosException($"Der Installer von {g.Title} liess sich nicht starten."))
            {
                await p.WaitForExitAsync(ct);
                if (p.ExitCode != 0) throw new EliosException($"Der Installer von {g.Title} meldet Fehler {p.ExitCode}.");
            }
            try { File.Delete(file); } catch (IOException) { }
            if (!ExeExists(exe)) throw new EliosException($"Der Installer ist fertig, aber {exe} fehlt. Wurde ein anderer Ordner gewählt?");
        }
        else r.Log($"{g.Title} ist schon installiert, Elios übernimmt es.");

        var inst = State.Find(g.Id);
        if (inst == null) { inst = new InstalledGame { Id = g.Id }; State.Games.Add(inst); }
        inst.Title = g.Title; inst.Version = g.Version; inst.Path = dir; inst.Exe = g.Exe; inst.Arguments = g.Arguments;
        inst.External = true; inst.Uninstaller = g.Uninstaller; inst.InstalledAt = DateTime.Now; inst.Files = [];
        if (!State.Library.Contains(g.Id, StringComparer.OrdinalIgnoreCase)) State.Library.Add(g.Id);
        SaveState();
        r.Transfer(new TransferStatus(g.Title, "Installieren", 1, 1));
        r.Log($"{g.Title} {g.Version} bereit");
    }

    // ---------------------------------------------------------------- Hilfen

    static string TempDirFor(string gameDir)
    {
        var parent = Path.GetDirectoryName(Path.GetFullPath(gameDir).TrimEnd(Path.DirectorySeparatorChar))!;
        var tmp = Path.Combine(parent, ".elios-tmp");
        Directory.CreateDirectory(tmp);
        File.SetAttributes(tmp, File.GetAttributes(tmp) | FileAttributes.Hidden);
        return tmp;
    }

    /// <summary>Mac-Apps (.app) sind Ordner, alles andere eine Datei.</summary>
    static bool IsApp(string path) => path.TrimEnd('/', '\\').EndsWith(".app", StringComparison.OrdinalIgnoreCase);
    static bool ExeExists(string path) => IsApp(path) ? Directory.Exists(path) : File.Exists(path);

    static void EnsureExe(string dir, GameEntry g)
    {
        if (!ExeExists(Paths.Inside(dir, g.Exe)))
        {
            Paths.DeleteDir(dir, true);
            throw new EliosException($"Das Paket von {g.Title} enthält die Startdatei '{g.Exe}' nicht. Katalog prüfen.");
        }
    }

    static void CheckSpace(string dir, long needed)
    {
        var root = Path.GetPathRoot(Path.GetFullPath(dir));
        if (string.IsNullOrEmpty(root)) return;
        var free = new DriveInfo(root).AvailableFreeSpace;
        if (free < needed + 256L * 1024 * 1024)
            throw new EliosException($"Zu wenig Platz auf {root}: nötig etwa {Format.Size(needed)}, frei {Format.Size(free)}.");
    }
}

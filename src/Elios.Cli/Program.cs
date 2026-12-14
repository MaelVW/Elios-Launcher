using System.Text;
using System.Text.Json;
using Elios.Core;

Console.OutputEncoding = Encoding.UTF8;
using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; cts.Cancel(); };
try
{
    return await Cli.RunAsync(args, cts.Token);
}
catch (OperationCanceledException)
{
    ConsoleReporter.ClearLine();
    Cli.Warn("abgebrochen. Ein erneuter Aufruf setzt den Download fort.");
    return 130;
}
catch (Exception e) when (e is EliosException or IOException or UnauthorizedAccessException or HttpRequestException or InvalidDataException)
{
    ConsoleReporter.ClearLine();
    Cli.Error(e.Message);
    return 1;
}

static class Cli
{
    public static async Task<int> RunAsync(string[] args, CancellationToken ct)
    {
        if (args.Length == 0 || args[0] is "help" or "hilfe" or "-h" or "--help" or "/?") { Help(); return 0; }
        var cmd = args[0].ToLowerInvariant();
        var opts = Options.Parse(args[1..]);
        var mgr = new GameManager(Settings.Load());
        var r = new ConsoleReporter();

        if (cmd is "terms" or "bedingungen")
        {
            if (opts.Positional.FirstOrDefault() is "accept" or "akzeptieren")
            {
                mgr.Settings.TermsAccepted = Legal.Version;
                mgr.Settings.Save();
                Ok($"Nutzungsbedingungen (Fassung {Legal.Version}) akzeptiert.");
                return 0;
            }
            Console.WriteLine(opts.Has("datenschutz") ? Legal.Privacy : Legal.Terms);
            Info($"Akzeptieren mit: elios terms accept   ·   Datenschutz: elios terms --datenschutz   ·   {Legal.RepoUrl}");
            return 0;
        }
        var account = new AccountClient(mgr.Settings);
        if (cmd is "login" or "anmelden") return await Login(account, ct);
        if (cmd is "logout" or "abmelden")
        {
            await account.SignOutAsync();
            Ok("abgemeldet.");
            return 0;
        }
        if (cmd is "gast" or "guest")
        {
            mgr.Settings.GuestMode = true;
            mgr.Settings.Save();
            Ok("Elios läuft als Gast: alle kostenlosen Spiele, ohne Konto. Anmelden geht jederzeit mit: elios login");
            return 0;
        }
        // Angemeldet oder als Gast (Ausnahmen: Hilfe, Bedingungen, Einstellungen und die Werkzeuge für Entwickler)
        if (cmd is not ("config" or "pack" or "hash" or "version" or "--version") && !account.SignedIn && !mgr.Settings.GuestMode)
            throw new EliosException("Bitte anmelden (elios login) oder als Gast weiter (elios gast).");

        if (cmd is "install" or "update" or "upgrade" or "add" or "holen" && !mgr.Settings.TermsOk)
        {
            if (Console.IsInputRedirected || !Confirm($"Bitte zuerst die Nutzungsbedingungen akzeptieren (lesen: elios terms). Jetzt akzeptieren?"))
                throw new EliosException("Ohne akzeptierte Nutzungsbedingungen installiert Elios nichts. Lesen: elios terms, akzeptieren: elios terms accept");
            mgr.Settings.TermsAccepted = Legal.Version;
            mgr.Settings.Save();
        }

        switch (cmd)
        {
            case "list":
            case "ls":
                await LoadCatalog(mgr, ct, optional: true);
                List(mgr);
                return 0;

            case "install":
            {
                var g = await Game(mgr, opts, ct);
                IEnumerable<string>? extras = opts.Has("keine-extras") ? [] : opts.Has("alle-extras") ? g.Extras.Select(x => x.Id) : opts.List("extras");
                var sel = GameManager.SelectExtras(g, extras);
                Info($"{g.Title} {g.Version}  ·  {Format.Size(g.Package.Size + sel.Sum(x => x.Package.Size))} Download"
                     + (sel.Count > 0 ? $"  ·  Extras: {string.Join(", ", sel.Select(x => x.Id))}" : ""));
                await mgr.InstallAsync(g, extras, r, ct);
                ConsoleReporter.ClearLine();
                bool wantLink = opts.Has("verknuepfung") || (!opts.Has("ohne-verknuepfung") && !Console.IsInputRedirected
                                && mgr.Installed(g.Id)?.Shortcut == null && Confirm("Desktop-Verknüpfung erstellen?"));
                if (wantLink && OperatingSystem.IsWindows()) Info($"Verknüpfung: {mgr.CreateDesktopShortcut(g.Id)}");
                Ok($"fertig. Starten mit: elios launch {g.Id}");
                return 0;
            }

            case "add":
            case "holen":
            {
                var g = await Game(mgr, opts, ct);
                mgr.AddToLibrary(g.Id);
                Ok($"{g.Title} ist in deiner Sammlung. Installieren mit: elios install {g.Id}");
                return 0;
            }

            case "update":
            case "upgrade":
            {
                await LoadCatalog(mgr, ct);
                var targets = opts.Positional.Count > 0
                    ? [await Game(mgr, opts, ct)]
                    : mgr.Catalog!.Games.Where(g => mgr.Installed(g.Id) != null).ToList();
                if (targets.Count == 0) { Info("Keine installierten Spiele."); return 0; }
                int n = 0;
                foreach (var g in targets)
                    if (await mgr.UpdateAsync(g, r, ct)) n++;
                ConsoleReporter.ClearLine();
                Ok(n == 0 ? "alles aktuell." : $"{n} Spiel(e) aktualisiert.");
                return 0;
            }

            case "launch":
            case "start":
            case "play":
            {
                var id = Need(opts, "elios launch <spiel>");
                var inst = mgr.State.Find(id) ?? mgr.State.Games.FirstOrDefault(i => i.Title.StartsWith(id, StringComparison.OrdinalIgnoreCase))
                           ?? throw new EliosException($"'{id}' ist nicht installiert. 'elios list' zeigt alle Spiele.");
                var p = mgr.Launch(inst.Id);
                Ok($"{inst.Title} gestartet (PID {p.Id}).");
                return 0;
            }

            case "uninstall":
            case "remove":
            {
                var id = Need(opts, "elios uninstall <spiel> [--extra <id>] [--ja]");
                var inst = mgr.State.Find(id) ?? mgr.State.Games.FirstOrDefault(i => i.Title.StartsWith(id, StringComparison.OrdinalIgnoreCase))
                           ?? throw new EliosException($"'{id}' ist nicht installiert.");
                if (opts.Value("extra") is { } extra)
                {
                    await mgr.RemoveExtraAsync(inst.Id, extra, r);
                    Ok($"Extra {extra} entfernt.");
                    return 0;
                }
                if (!opts.Has("ja") && !opts.Has("y") && !Confirm($"{inst.Title} deinstallieren? Der Ordner {inst.Path} wird gelöscht."))
                {
                    Info("nichts geändert.");
                    return 0;
                }
                await mgr.UninstallAsync(inst.Id, r);
                Ok($"{inst.Title} deinstalliert.");
                return 0;
            }

            case "info":
            {
                var g = await Game(mgr, opts, ct);
                ShowInfo(mgr, g);
                return 0;
            }

            case "config":
                return Config(mgr, opts);

            case "pack":
            {
                if (opts.Positional.Count < 2) return Usage("elios pack <ordner> <ziel.zip> [--ohne engines,models] [--in pfad/im/paket]");
                var res = await Task.Run(() => Packer.PackFolder(opts.Positional[0], opts.Positional[1], opts.List("ohne") ?? [], r, opts.Value("in"), ct), ct);
                ConsoleReporter.ClearLine();
                Ok($"{res.FileCount} Dateien, {Format.Size(res.InstalledSize)} -> {Format.Size(res.Size)}");
                PrintJson(new PackageInfo { Url = Path.GetFileName(res.File), Size = res.Size, Sha256 = res.Sha256, InstalledSize = res.InstalledSize });
                return 0;
            }

            case "hash":
            {
                if (opts.Positional.Count < 1) return Usage("elios hash <datei> [--ziel <pfad/im/spiel>] [--teile <MB> --aus <ordner>]");
                var file = opts.Positional[0];
                var (size, sha) = Packer.HashFile(file, ct);
                var pkg = new PackageInfo { Type = "file", Url = Path.GetFileName(file), Size = size, Sha256 = sha, Target = opts.Value("ziel") ?? "models/" + Path.GetFileName(file) };
                if (opts.Value("teile") is { } mb)
                {
                    var parts = Packer.Split(file, long.Parse(mb) * 1024 * 1024, opts.Value("aus") ?? ".");
                    pkg.Url = null;
                    pkg.Parts = parts.Select(p => new PackagePart { Url = Path.GetFileName(p.File), Size = p.Size }).ToList();
                    Ok($"{parts.Count} Teile geschrieben.");
                }
                PrintJson(pkg);
                return 0;
            }

            case "version":
            case "--version":
                Console.WriteLine($"elios {AppInfo.Version}");
                return 0;

            default:
                Error($"Unbekannter Befehl '{args[0]}'. 'elios help' zeigt alle Befehle.");
                return 2;
        }
    }

    // ------------------------------------------------------------ Befehle

    static async Task<int> Login(AccountClient account, CancellationToken ct)
    {
        if (Console.IsInputRedirected) throw new EliosException("Anmelden geht nur in einem Terminal (Passwort wird verdeckt abgefragt).");
        Console.Write("E-Mail: ");
        var email = Console.ReadLine()?.Trim() ?? "";
        Console.Write("Passwort: ");
        var pw = ReadHidden();
        if (await account.SignInAsync(email, pw, ct))
        {
            Console.Write("Zwei-Faktor-Code: ");
            await account.VerifySignInCodeAsync(Console.ReadLine() ?? "", ct);
        }
        Ok($"angemeldet als {account.Session!.Email}.");
        return 0;
    }

    static string ReadHidden()
    {
        var sb = new StringBuilder();
        while (true)
        {
            var k = Console.ReadKey(intercept: true);
            if (k.Key == ConsoleKey.Enter) { Console.WriteLine(); return sb.ToString(); }
            if (k.Key == ConsoleKey.Backspace) { if (sb.Length > 0) { sb.Length--; Console.Write("\b \b"); } continue; }
            if (!char.IsControl(k.KeyChar)) { sb.Append(k.KeyChar); Console.Write('*'); }
        }
    }

    static void List(GameManager mgr)
    {
        var cat = mgr.Catalog;
        var games = cat?.Games ?? [];
        Head($"ELIOS // {cat?.Name ?? "kein Katalog"}{(cat?.Offline == true ? " (offline)" : "")}  ·  {games.Count} Spiele");
        Console.WriteLine($"  {"ID",-20} {"TITEL",-24} {"VERSION",-10} {"GRÖSSE",-9} STATUS");
        foreach (var g in games)
        {
            var st = mgr.GetStatus(g);
            var inst = mgr.Installed(g.Id);
            Console.Write($"  {Cut(g.Id, 20),-20} {Cut(g.Title, 24),-24} {Cut(g.Version, 10),-10} {Format.Size(g.Package.Size),-9} ");
            switch (st)
            {
                case GameStatus.Installed: Color(ConsoleColor.Green, "installiert"); break;
                case GameStatus.UpdateAvailable: Color(ConsoleColor.Cyan, $"update verfügbar (installiert: {inst!.Version})"); break;
                default: Color(ConsoleColor.DarkGray, mgr.InLibrary(g.Id) ? "in der Sammlung, nicht installiert" : "im Shop"); break;
            }
        }
        foreach (var i in mgr.State.Games.Where(i => i.IsPresent && games.All(g => g.Id != i.Id)))
        {
            Console.Write($"  {Cut(i.Id, 20),-20} {Cut(i.Title, 24),-24} {Cut(i.Version, 10),-10} {"",-9} ");
            Color(ConsoleColor.Yellow, "installiert, nicht mehr im Katalog");
        }
    }

    static void ShowInfo(GameManager mgr, GameEntry g)
    {
        var inst = mgr.Installed(g.Id);
        Head($"{g.Title}  ·  {g.Version}");
        if (!string.IsNullOrEmpty(g.Developer)) Console.WriteLine($"  von {g.Developer}");
        if (g.Tags.Count > 0) Console.WriteLine($"  {string.Join(" · ", g.Tags)}");
        Console.WriteLine();
        Console.WriteLine("  " + g.Description.Replace("\n", "\n  "));
        Console.WriteLine();
        Console.WriteLine($"  Paket       {Format.Size(g.Package.Size)}{(g.Package.InstalledSize > 0 ? $" (entpackt {Format.Size(g.Package.InstalledSize)})" : "")}");
        Console.WriteLine($"  Status      {(inst == null ? "nicht installiert" : $"installiert {inst.Version} in {inst.Path}")}");
        if (g.Extras.Count > 0)
        {
            Console.WriteLine("  Extras:");
            foreach (var x in g.Extras)
            {
                var tag = !x.Optional ? "pflicht" : x.Recommended ? "empfohlen" : "optional";
                var has = inst != null && inst.Extras.TryGetValue(x.Id, out var ie) ? $"installiert {ie.Version}" : "";
                Console.WriteLine($"    {x.Id,-18} {Format.Size(x.Package.Size),-9} {tag,-10} {has}");
                Console.WriteLine($"    {"",-18} {x.Title}");
            }
        }
    }

    static int Config(GameManager mgr, Options opts)
    {
        var s = mgr.Settings;
        if (opts.Positional.Count >= 2)
        {
            var key = opts.Positional[0].ToLowerInvariant();
            var val = string.Join(' ', opts.Positional.Skip(1));
            switch (key)
            {
                case "catalog": case "katalog":
                    if (!val.StartsWith("http", StringComparison.OrdinalIgnoreCase)) val = Path.GetFullPath(val);
                    Sources.EnsureAllowed(Sources.ToUri(val));
                    s.CatalogSource = val; break;
                case "installdir": case "ordner":
                    s.InstallDir = Path.GetFullPath(val); break;
                case "limit":
                    s.MaxDownloadKBps = int.Parse(val); break;
                default: return Usage("elios config [catalog <quelle> | installdir <ordner> | limit <KB/s>]");
            }
            s.Save();
            Ok("gespeichert.");
        }
        Console.WriteLine($"  catalog     {(s.CatalogSource.Length > 0 ? s.CatalogSource : "(leer)")}");
        Console.WriteLine($"  installdir  {s.InstallDir}");
        Console.WriteLine($"  limit       {(s.MaxDownloadKBps > 0 ? $"{s.MaxDownloadKBps} KB/s" : "unbegrenzt")}");
        Console.WriteLine($"  daten       {Settings.DataDir}");
        return 0;
    }

    static void Help()
    {
        Head($"ELIOS {AppInfo.Version}  ·  Spiele-Launcher");
        Console.WriteLine("""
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
          elios login / elios logout          anmelden / abmelden
          elios gast                          ohne Konto weiter (alle kostenlosen Spiele)
          elios terms [accept]                Nutzungsbedingungen lesen oder akzeptieren
          elios config                        Einstellungen zeigen
          elios config catalog <url|datei>    Katalog-Quelle setzen
          elios config installdir <ordner>    Installationsordner setzen
          elios config limit <KB/s>           Download-Limit (0 = unbegrenzt)

        Für Spieleentwickler:
          elios pack <ordner> <ziel.zip> [--ohne a,b] [--in pfad]   Paket bauen, Katalog-Eintrag ausgeben
          elios hash <datei> [--ziel pfad] [--teile MB --aus ordner]
        """);
    }

    // ------------------------------------------------------------ Hilfen

    static async Task LoadCatalog(GameManager mgr, CancellationToken ct, bool optional = false)
    {
        try
        {
            var cat = await mgr.LoadCatalogAsync(ct);
            if (cat.Offline) Warn("Katalog nicht erreichbar, zeige zwischengespeicherte Version.");
        }
        catch (EliosException e) when (optional)
        {
            Warn(e.Message);
        }
    }

    static async Task<GameEntry> Game(GameManager mgr, Options opts, CancellationToken ct)
    {
        var q = Need(opts, "elios <befehl> <spiel>");
        if (mgr.Catalog == null) await LoadCatalog(mgr, ct);
        return mgr.Catalog!.Find(q) ?? throw new EliosException($"Kein Spiel '{q}' im Katalog. 'elios list' zeigt alle.");
    }

    static string Need(Options o, string usage) =>
        o.Positional.Count > 0 ? o.Positional[0] : throw new EliosException($"Aufruf: {usage}");

    static bool Confirm(string question)
    {
        if (Console.IsInputRedirected) throw new EliosException("Bitte mit --ja bestätigen.");
        Console.Write($"{question} [j/N] ");
        var a = Console.ReadLine()?.Trim().ToLowerInvariant();
        return a is "j" or "ja" or "y" or "yes";
    }

    static void PrintJson(object o) => Console.WriteLine(JsonSerializer.Serialize(o, Json.Options));
    static string Cut(string s, int n) => s.Length <= n ? s : s[..(n - 1)] + "…";
    static int Usage(string u) { Error($"Aufruf: {u}"); return 2; }

    static void Color(ConsoleColor c, string text) { Console.ForegroundColor = c; Console.WriteLine(text); Console.ResetColor(); }
    static void Head(string t) { Console.ForegroundColor = ConsoleColor.Green; Console.WriteLine($"> {t}"); Console.ResetColor(); }
    public static void Info(string t) => Console.WriteLine($"  {t}");
    public static void Ok(string t) => Color(ConsoleColor.Green, $"✓ {t}");
    public static void Warn(string t) { Console.ForegroundColor = ConsoleColor.Yellow; Console.Error.WriteLine($"! {t}"); Console.ResetColor(); }
    public static void Error(string t) { Console.ForegroundColor = ConsoleColor.Red; Console.Error.WriteLine($"✗ {t}"); Console.ResetColor(); }
}

sealed class Options
{
    public List<string> Positional { get; } = [];
    readonly Dictionary<string, string?> named = new(StringComparer.OrdinalIgnoreCase);

    public static Options Parse(string[] args)
    {
        var o = new Options();
        for (int i = 0; i < args.Length; i++)
        {
            var a = args[i];
            if (a.StartsWith('-') && a.Length > 1)
            {
                var key = a.TrimStart('-');
                string? val = null;
                var eq = key.IndexOf('=');
                if (eq >= 0) { val = key[(eq + 1)..]; key = key[..eq]; }
                else if (key is "extras" or "extra" or "ohne" or "ziel" or "teile" or "aus" or "in" && i + 1 < args.Length) val = args[++i];
                o.named[key] = val;
            }
            else o.Positional.Add(a);
        }
        return o;
    }

    public bool Has(string key) => named.ContainsKey(key);
    public string? Value(string key) => named.GetValueOrDefault(key);
    public List<string>? List(string key) =>
        Value(key) is { } v ? v.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList() : null;
}

/// <summary>Fortschrittsbalken in einer Zeile.</summary>
sealed class ConsoleReporter : IReporter
{
    static readonly bool Inline = !Console.IsOutputRedirected;
    static int lastLen;
    int lastTenth = -1;
    string lastPhase = "";

    public void Log(string message)
    {
        ClearLine();
        Console.ForegroundColor = ConsoleColor.DarkGray;
        Console.WriteLine($"> {message}");
        Console.ResetColor();
    }

    public void Transfer(TransferStatus s)
    {
        int pct = (int)(s.Fraction * 100);
        if (!Inline)
        {
            if (pct / 10 != lastTenth || s.Phase != lastPhase) Console.WriteLine($"  {s.Phase} {pct}%  {Format.Size(s.Done)}/{Format.Size(s.Total)}");
            lastTenth = pct / 10; lastPhase = s.Phase;
            return;
        }
        const int width = 24;
        int filled = (int)(s.Fraction * width);
        var line = $"  [{new string('#', filled)}{new string('-', width - filled)}] {pct,3}%  {Format.Size(s.Done)}/{Format.Size(s.Total)}";
        if (s.BytesPerSecond > 0) line += $"  {Format.Speed(s.BytesPerSecond)}";
        if (s.Eta is { } eta) line += $"  noch {Format.Eta(eta)}";
        line += $"  {s.Phase.ToLowerInvariant()}";
        int max = 119;
        try { max = Math.Max(20, Console.WindowWidth - 1); } catch { }
        if (line.Length > max) line = line[..max];
        Console.Write("\r" + line.PadRight(lastLen));
        lastLen = line.Length;
    }

    public static void ClearLine()
    {
        if (!Inline || lastLen == 0) return;
        Console.Write("\r" + new string(' ', lastLen) + "\r");
        lastLen = 0;
    }
}

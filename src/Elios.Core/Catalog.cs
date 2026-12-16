using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Elios.Core;

/// <summary>Spielekatalog (katalog.json). Relative Adressen gelten ab dem Ort des Katalogs.</summary>
public sealed class Catalog
{
    public int Format { get; set; } = 1;
    public string Name { get; set; } = "Elios";
    public List<GameEntry> Games { get; set; } = [];

    /// <summary>Absolute Adresse, von der der Katalog geladen wurde.</summary>
    [JsonIgnore] public string Source { get; set; } = "";
    /// <summary>True, wenn die Quelle nicht erreichbar war und die zwischengespeicherte Kopie gilt.</summary>
    [JsonIgnore] public bool Offline { get; set; }

    public GameEntry? Find(string query) => Lookup.Find(Games, query, g => g.Id, g => g.Title);

    public void Validate()
    {
        if (Format != 1) throw new EliosException($"Katalogformat {Format} wird von dieser Elios-Version nicht unterstützt. Bitte Elios aktualisieren.");
        var ids = new HashSet<string>();
        foreach (var g in Games)
        {
            g.Validate();
            if (!ids.Add(g.Id)) throw new EliosException($"Katalog: Spiel-ID '{g.Id}' kommt doppelt vor.");
        }
    }
}

public sealed class GameEntry
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string Developer { get; set; } = "";
    public string Description { get; set; } = "";
    public List<string> Tags { get; set; } = [];
    /// <summary>Bannerbild (relativ zum Katalog oder https).</summary>
    public string? Banner { get; set; }
    /// <summary>Kleines quadratisches Bild für die Liste.</summary>
    public string? Icon { get; set; }
    public string Version { get; set; } = "";
    public string? Released { get; set; }
    /// <summary>Startdatei relativ zum Spielordner.</summary>
    public string Exe { get; set; } = "";
    public string? Arguments { get; set; }
    /// <summary>Was ist neu in dieser Version.</summary>
    public string? Notes { get; set; }
    public PackageInfo Package { get; set; } = new();
    public List<ExtraEntry> Extras { get; set; } = [];
    /// <summary>Nur bei eigenem Installer (Pakettyp setup/script): wohin der Installer das Spiel legt, z.B. %LOCALAPPDATA%\Programs\Spiel.</summary>
    public string? InstallPath { get; set; }
    /// <summary>Argumente für den Installer (z.B. /SILENT bei Inno Setup).</summary>
    public string? SetupArguments { get; set; }
    /// <summary>Deinstallationsprogramm relativ zu InstallPath (z.B. unins000.exe), optional.</summary>
    public string? Uninstaller { get; set; }
    /// <summary>Mods: Ordner im Spiel und Anleitung. Fehlt = keine Mod-Unterstützung.</summary>
    public ModdingInfo? Modding { get; set; }
    /// <summary>Für Windows verfügbar (die Felder oben gelten für Windows). false = nur Mac.</summary>
    public bool Windows { get; set; } = true;
    /// <summary>Mac-Fassung: eigenes Paket, eigene Startdatei (z.B. "Spiel.app"). Fehlt = nicht für den Mac.</summary>
    public PlatformVariant? Macos { get; set; }

    /// <summary>Die Mac-Fassung als eigener Eintrag (Felder der Mac-Fassung ersetzen die Windows-Felder).</summary>
    public GameEntry ForMac() => new()
    {
        Id = Id, Title = Title, Developer = Developer, Description = Description, Tags = Tags, Banner = Banner, Icon = Icon,
        Version = Macos?.Version ?? Version, Released = Released, Notes = Notes, Modding = Modding,
        Exe = Macos?.Exe ?? Exe, Arguments = Macos?.Arguments ?? Arguments, Package = Macos?.Package ?? Package,
        Extras = Macos?.Extras ?? [], InstallPath = Macos?.InstallPath, SetupArguments = Macos?.SetupArguments, Uninstaller = Macos?.Uninstaller,
    };

    public ExtraEntry? FindExtra(string query) => Lookup.Find(Extras, query, x => x.Id, x => x.Title);

    internal void Validate()
    {
        if (string.IsNullOrWhiteSpace(Id) || !Paths.IsValidId(Id)) throw new EliosException($"Katalog: ungültige Spiel-ID '{Id}'.");
        if (Windows) ValidateCore();
        if (Macos != null) ForMac().ValidateCore();
        if (!Windows && Macos == null) throw new EliosException($"Katalog: {Id} ist für kein System verfügbar.");
    }

    internal void ValidateCore()
    {
        string who = string.IsNullOrEmpty(Id) ? Title : Id;
        if (!Paths.IsValidId(Id)) throw new EliosException($"Katalog: ungültige Spiel-ID '{Id}' (erlaubt: a-z, 0-9, Bindestrich).");
        if (string.IsNullOrWhiteSpace(Title)) throw new EliosException($"Katalog: {who} hat keinen Titel.");
        if (string.IsNullOrWhiteSpace(Version)) throw new EliosException($"Katalog: {who} hat keine Version.");
        if (!Paths.IsSafeRelative(Exe)) throw new EliosException($"Katalog: {who} hat einen ungültigen exe-Pfad '{Exe}'.");
        if (Package.IsFile) throw new EliosException($"Katalog: das Hauptpaket von {who} muss ein zip, setup oder script sein.");
        if (Package.IsExternal)
        {
            if (string.IsNullOrWhiteSpace(InstallPath)) throw new EliosException($"Katalog: {who} braucht installPath (Ziel des Installers).");
            if (Extras.Count > 0) throw new EliosException($"Katalog: {who}: Extras gehen nur bei zip-Paketen.");
            if (Uninstaller != null && !Paths.IsSafeRelative(Uninstaller)) throw new EliosException($"Katalog: {who}: ungültiger uninstaller.");
        }
        if (Modding != null && !Paths.IsSafeRelative(Modding.Folder)) throw new EliosException($"Katalog: {who}: ungültiger Mod-Ordner.");
        Package.Validate(who);
        var ids = new HashSet<string>();
        foreach (var x in Extras)
        {
            if (!Paths.IsValidId(x.Id)) throw new EliosException($"Katalog: {who} hat ein Extra mit ungültiger ID '{x.Id}'.");
            if (!ids.Add(x.Id)) throw new EliosException($"Katalog: {who} hat das Extra '{x.Id}' doppelt.");
            if (string.IsNullOrWhiteSpace(x.Version)) throw new EliosException($"Katalog: Extra {who}/{x.Id} hat keine Version.");
            x.Package.Validate($"{who}/{x.Id}");
        }
    }
}

/// <summary>Zusätzlicher, meist optionaler Download (z.B. Sprachmodell, KI-Engine, HD-Texturen).</summary>
public sealed class ExtraEntry
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    /// <summary>False = wird immer mitinstalliert.</summary>
    public bool Optional { get; set; } = true;
    /// <summary>Bei der Installation vorausgewählt.</summary>
    public bool Recommended { get; set; }
    public string Version { get; set; } = "";
    public PackageInfo Package { get; set; } = new();
}

public sealed class PackageInfo
{
    /// <summary>"zip" (wird entpackt), "file" (einzelne Datei unter <see cref="Target"/>), "setup" (eigener Installer, .exe)
    /// oder "script" (PowerShell-Installationsskript). Bei setup/script installiert das Spiel sich selbst.</summary>
    public string Type { get; set; } = "zip";
    public string? Url { get; set; }
    /// <summary>Optional: Datei in Teilen (z.B. wegen 2-GB-Grenze von GitHub Releases). Die Teile werden aneinandergehängt.</summary>
    public List<PackagePart>? Parts { get; set; }
    public long Size { get; set; }
    public string Sha256 { get; set; } = "";
    /// <summary>Nur bei Type "file": Zielpfad relativ zum Spielordner.</summary>
    public string? Target { get; set; }
    /// <summary>Grösse nach dem Entpacken (für die Platzprüfung, optional).</summary>
    public long InstalledSize { get; set; }

    [JsonIgnore] public bool IsFile => Type.Equals("file", StringComparison.OrdinalIgnoreCase);
    [JsonIgnore] public bool IsScript => Type.Equals("script", StringComparison.OrdinalIgnoreCase);
    [JsonIgnore] public bool IsExternal => IsScript || Type.Equals("setup", StringComparison.OrdinalIgnoreCase);
    [JsonIgnore] public long DiskNeed => IsFile ? Size : Size + (InstalledSize > 0 ? InstalledSize : Size * 3);

    internal void Validate(string who)
    {
        if (!Type.Equals("zip", StringComparison.OrdinalIgnoreCase) && !IsFile && !IsExternal)
            throw new EliosException($"Katalog: {who}: unbekannter Pakettyp '{Type}'.");
        bool hasParts = Parts is { Count: > 0 };
        if (string.IsNullOrWhiteSpace(Url) && !hasParts) throw new EliosException($"Katalog: {who}: Paket ohne url.");
        if (hasParts && Parts!.Sum(p => p.Size) != Size) throw new EliosException($"Katalog: {who}: die Teile ergeben nicht die angegebene Grösse.");
        if (Size <= 0) throw new EliosException($"Katalog: {who}: Paketgrösse fehlt.");
        if (!Regex.IsMatch(Sha256, "^[0-9a-fA-F]{64}$")) throw new EliosException($"Katalog: {who}: sha256 fehlt oder ist ungültig.");
        if (IsFile && !Paths.IsSafeRelative(Target)) throw new EliosException($"Katalog: {who}: ungültiges Ziel '{Target}'.");
    }
}

public sealed class PlatformVariant
{
    public string? Version { get; set; }
    public string? Exe { get; set; }
    public string? Arguments { get; set; }
    public PackageInfo? Package { get; set; }
    public List<ExtraEntry>? Extras { get; set; }
    public string? InstallPath { get; set; }
    public string? SetupArguments { get; set; }
    public string? Uninstaller { get; set; }
}

public sealed class ModdingInfo
{
    /// <summary>Ordner im Spielordner, aus dem das Spiel Mods lädt.</summary>
    public string Folder { get; set; } = "mods";
    /// <summary>Anleitung für Modder (Adresse).</summary>
    public string? Docs { get; set; }
    /// <summary>Arten von Erweiterungen, die das Spiel lädt: "tab" (zusätzlicher Reiter), "mod" (verändert das Spiel).</summary>
    public List<string> Kinds { get; set; } = [];
}

public sealed class PackagePart
{
    public string Url { get; set; } = "";
    public long Size { get; set; }
}

internal static class Lookup
{
    /// <summary>Sucht nach exakter ID, exaktem Titel oder eindeutigem Anfang.</summary>
    public static T? Find<T>(IEnumerable<T> items, string query, Func<T, string> id, Func<T, string> title) where T : class
    {
        var list = items.ToList();
        var q = query.Trim();
        var hit = list.FirstOrDefault(x => id(x).Equals(q, StringComparison.OrdinalIgnoreCase))
               ?? list.FirstOrDefault(x => title(x).Equals(q, StringComparison.OrdinalIgnoreCase));
        if (hit != null) return hit;
        var starts = list.Where(x => id(x).StartsWith(q, StringComparison.OrdinalIgnoreCase)
                                  || title(x).StartsWith(q, StringComparison.OrdinalIgnoreCase)).ToList();
        return starts.Count == 1 ? starts[0] : null;
    }
}

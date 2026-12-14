using System.Text.Json.Serialization;

namespace Elios.Core;

/// <summary>Einstellungen in %LOCALAPPDATA%\Elios\settings.json (oder im Ordner aus ELIOS_HOME).</summary>
public sealed class Settings
{
    /// <summary>Standard-Katalog: liegt im Elios-Repo, die Spiele selbst in den GitHub-Releases ihrer Repos.</summary>
    public const string DefaultCatalog = "https://raw.githubusercontent.com/MaelVW/Elios-Launcher/main/katalog/katalog.json";

    public string InstallDir { get; set; } = DefaultInstallDir;
    public string CatalogSource { get; set; } = DefaultCatalog;
    /// <summary>Download-Limit in KB/s, 0 = unbegrenzt.</summary>
    public int MaxDownloadKBps { get; set; }
    /// <summary>Fassung der Nutzungsbedingungen, die akzeptiert wurde (Datum), sonst leer.</summary>
    public string? TermsAccepted { get; set; }
    /// <summary>Elios ohne Konto nutzen: alle kostenlosen Spiele, keine Daten an den Konto-Server.</summary>
    public bool GuestMode { get; set; }

    /// <summary>Gefährten zeigen, welches Spiel läuft. null = Vorgabe aus dem Setup (Registry), sonst aus.</summary>
    public bool? SharePlaying { get; set; }

    [JsonIgnore] public bool SharePlayingEffective => SharePlaying ?? SetupDefault("SharePlaying");

    static bool SetupDefault(string name)
    {
        if (!OperatingSystem.IsWindows()) return false;
        using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Elios");
        return k?.GetValue(name) is int v && v == 1;
    }

    /// <summary>Konto-Server (Supabase-Adresse oder später der eigene Server); leer = Standard.</summary>
    public string? AccountServer { get; set; }
    /// <summary>Öffentlicher Schlüssel des Konto-Servers; leer = Standard.</summary>
    public string? AccountKey { get; set; }

    [System.Text.Json.Serialization.JsonIgnore] public bool TermsOk => TermsAccepted == Legal.Version;

    public static string DataDir { get; } = ResolveDataDir();
    public static string DefaultInstallDir => Path.Combine(DataDir, "Spiele");
    public static string FilePath => Path.Combine(DataDir, "settings.json");

    static string ResolveDataDir()
    {
        var env = Environment.GetEnvironmentVariable("ELIOS_HOME");
        var dir = !string.IsNullOrWhiteSpace(env)
            ? Path.GetFullPath(env)
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Elios");
        Directory.CreateDirectory(dir);
        return dir;
    }

    public static Settings Load() =>
        File.Exists(FilePath) ? Json.Parse<Settings>(File.ReadAllText(FilePath), "settings.json") : new Settings();

    public void Save() => Json.WriteAtomic(FilePath, this);
}

/// <summary>Was ist wo installiert (installed.json im Datenordner).</summary>
public sealed class InstallState
{
    public List<InstalledGame> Games { get; set; } = [];
    /// <summary>Spiele, die der Spieler im Shop geholt hat (auch wenn sie nicht installiert sind).</summary>
    public List<string> Library { get; set; } = [];

    public static string FilePath => Path.Combine(Settings.DataDir, "installed.json");

    public static InstallState Load() =>
        File.Exists(FilePath) ? Json.Parse<InstallState>(File.ReadAllText(FilePath), "installed.json") : new InstallState();

    public void Save() => Json.WriteAtomic(FilePath, this);

    public InstalledGame? Find(string id) => Games.FirstOrDefault(g => g.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
}

public sealed class InstalledGame
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string Version { get; set; } = "";
    public string Path { get; set; } = "";
    public string Exe { get; set; } = "";
    public string? Arguments { get; set; }
    public DateTime InstalledAt { get; set; }
    /// <summary>Dateien des Hauptpakets (relativ, mit /).</summary>
    public List<string> Files { get; set; } = [];
    public Dictionary<string, InstalledExtra> Extras { get; set; } = [];
    /// <summary>Mit eigenem Installer installiert: Elios löscht den Ordner nie selbst.</summary>
    public bool External { get; set; }
    /// <summary>Deinstallationsprogramm relativ zum Spielordner (nur External).</summary>
    public string? Uninstaller { get; set; }
    /// <summary>Desktop-Verknüpfung, falls beim Installieren gewünscht.</summary>
    public string? Shortcut { get; set; }

    [JsonIgnore] public bool IsPresent => Directory.Exists(Path);
}

public sealed class InstalledExtra
{
    public string Version { get; set; } = "";
    public List<string> Files { get; set; } = [];
}

/// <summary>Verhindert, dass Fenster und Kommandozeile gleichzeitig installieren.</summary>
public sealed class OperationLock : IDisposable
{
    readonly FileStream stream;
    OperationLock(FileStream s) => stream = s;

    public static OperationLock Acquire()
    {
        try
        {
            return new OperationLock(new FileStream(Path.Combine(Settings.DataDir, "elios.lock"),
                FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose));
        }
        catch (IOException)
        {
            throw new EliosException("Elios ist gerade anderswo beschäftigt (Fenster oder Kommandozeile installiert etwas). Bitte warten.");
        }
    }

    public void Dispose() => stream.Dispose();
}

using System.Text.Json.Serialization;

namespace Nexus.Core;

/// <summary>Einstellungen in %LOCALAPPDATA%\Nexus\settings.json (oder im Ordner aus NEXUS_HOME).</summary>
public sealed class Settings
{
    /// <summary>Standard-Katalog, solange keiner eingestellt ist. Leer, bis das Hosting entschieden ist.</summary>
    public const string DefaultCatalog = "";

    public string InstallDir { get; set; } = DefaultInstallDir;
    public string CatalogSource { get; set; } = DefaultCatalog;
    /// <summary>Download-Limit in KB/s, 0 = unbegrenzt.</summary>
    public int MaxDownloadKBps { get; set; }

    public static string DataDir { get; } = ResolveDataDir();
    public static string DefaultInstallDir => Path.Combine(DataDir, "Spiele");
    public static string FilePath => Path.Combine(DataDir, "settings.json");

    static string ResolveDataDir()
    {
        var env = Environment.GetEnvironmentVariable("NEXUS_HOME");
        var dir = !string.IsNullOrWhiteSpace(env)
            ? Path.GetFullPath(env)
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Nexus");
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
            return new OperationLock(new FileStream(Path.Combine(Settings.DataDir, "nexus.lock"),
                FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose));
        }
        catch (IOException)
        {
            throw new NexusException("Nexus ist gerade anderswo beschäftigt (Fenster oder Kommandozeile installiert etwas). Bitte warten.");
        }
    }

    public void Dispose() => stream.Dispose();
}

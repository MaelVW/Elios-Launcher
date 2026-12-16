using System.Globalization;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Elios.Core;

/// <summary>Fehler mit einer Meldung, die man dem Spieler so zeigen kann.</summary>
public sealed class EliosException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>Rückmeldungen einer laufenden Aktion (Konsole oder Fenster).</summary>
public interface IReporter
{
    void Log(string message);
    void Transfer(TransferStatus status);
}

public sealed record TransferStatus(string Label, string Phase, long Done, long Total, double BytesPerSecond = 0, TimeSpan? Eta = null)
{
    public double Fraction => Total > 0 ? Math.Clamp((double)Done / Total, 0, 1) : 0;
}

public sealed class NullReporter : IReporter
{
    public void Log(string message) { }
    public void Transfer(TransferStatus status) { }
}

public static class AppInfo
{
    public static string Version { get; } =
        typeof(AppInfo).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "0.0.0";
}

public static class Json
{
    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static T Parse<T>(string text, string what)
    {
        try { return JsonSerializer.Deserialize<T>(text, Options) ?? throw new EliosException($"{what} ist leer."); }
        catch (JsonException e) { throw new EliosException($"{what} ist kein gültiges JSON: {e.Message}", e); }
    }

    public static void WriteAtomic(string path, object value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(value, value.GetType(), Options));
        File.Move(tmp, path, true);
    }
}

public static class Format
{
    static readonly CultureInfo C = CultureInfo.InvariantCulture;

    public static string Size(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        double v = bytes / 1024.0;
        string[] units = ["KB", "MB", "GB", "TB"];
        int i = 0;
        while (v >= 1024 && i < units.Length - 1) { v /= 1024; i++; }
        return v.ToString(v >= 100 ? "0" : "0.0", C) + " " + units[i];
    }

    public static string Speed(double bytesPerSecond) => Size((long)bytesPerSecond) + "/s";

    public static string Eta(TimeSpan t) => t.TotalHours >= 1
        ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}"
        : $"{t.Minutes}:{t.Seconds:00}";
}

public static class Paths
{
    static readonly Regex IdRx = new("^[a-z0-9][a-z0-9-]{0,63}$");

    public static bool IsValidId(string? id) => id != null && IdRx.IsMatch(id);

    /// <summary>Relativer Pfad ohne Laufwerk, ohne "..", ohne ungültige Zeichen.</summary>
    public static bool IsSafeRelative(string? p)
    {
        if (string.IsNullOrWhiteSpace(p)) return false;
        if (Path.IsPathRooted(p) || p.Contains(':')) return false;
        if (p.IndexOfAny(Path.GetInvalidPathChars()) >= 0) return false;
        return p.Split('/', '\\').All(s => s.Length > 0 && s != "." && s != "..");
    }

    /// <summary>Verbindet root und rel und stellt sicher, dass das Ergebnis in root liegt.</summary>
    public static string Inside(string root, string rel)
    {
        var baseDir = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var full = Path.GetFullPath(Path.Combine(baseDir, rel));
        if (!full.StartsWith(baseDir, StringComparison.OrdinalIgnoreCase))
            throw new EliosException($"Ungültiger Pfad ausserhalb des Spielordners: {rel}");
        return full;
    }

    public static string Normalize(string rel) => rel.Replace('\\', '/');

    /// <summary>Umgebungsvariablen (%VAR%) und ~ (Benutzerordner) auflösen.</summary>
    public static string Expand(string path)
    {
        var p = Environment.ExpandEnvironmentVariables(path);
        if (p == "~" || p.StartsWith("~/")) p = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), p.TrimStart('~', '/'));
        return Path.GetFullPath(p);
    }

    /// <summary>Löscht einen Ordner, auch mit schreibgeschützten Dateien. Fehler werden ignoriert, wenn quiet.</summary>
    public static void DeleteDir(string dir, bool quiet = false)
    {
        try
        {
            if (!Directory.Exists(dir)) return;
            foreach (var f in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories))
                File.SetAttributes(f, FileAttributes.Normal);
            Directory.Delete(dir, true);
        }
        catch when (quiet) { }
    }

    /// <summary>Entfernt leere Unterordner (von unten nach oben) bis zum Wurzelordner.</summary>
    public static void PruneEmptyDirs(string root, IEnumerable<string> relFiles)
    {
        var dirs = relFiles.Select(f => Path.GetDirectoryName(Inside(root, f))!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(d => d.Length);
        var rootFull = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar);
        foreach (var d in dirs)
        {
            var cur = d;
            while (cur.Length > rootFull.Length && Directory.Exists(cur) && !Directory.EnumerateFileSystemEntries(cur).Any())
            {
                Directory.Delete(cur);
                cur = Path.GetDirectoryName(cur)!;
            }
        }
    }
}

using System.Text.Json.Nodes;

namespace Elios.Core;

public sealed record ModInfo(string Folder, string Name, string Version, string Author, string Description, bool Enabled, string Path);

/// <summary>
/// Mods eines installierten Spiels: aktive Mods liegen in &lt;Spiel&gt;\mods, ausgeschaltete in &lt;Spiel&gt;\mods.aus.
/// Jedes Mod ist ein Ordner mit einer mod.json (Name, Version, Autor, Beschreibung). Das Spiel liest nur den aktiven Ordner.
/// </summary>
public static class Mods
{
    public static string ActiveDir(InstalledGame inst, ModdingInfo m) => Paths.Inside(inst.Path, m.Folder);
    public static string OffDir(InstalledGame inst, ModdingInfo m) => Paths.Inside(inst.Path, m.Folder.TrimEnd('/', '\\') + ".aus");

    public static List<ModInfo> List(InstalledGame inst, ModdingInfo m)
    {
        var list = new List<ModInfo>();
        foreach (var (dir, on) in new[] { (ActiveDir(inst, m), true), (OffDir(inst, m), false) })
        {
            if (!Directory.Exists(dir)) continue;
            foreach (var d in Directory.GetDirectories(dir).OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
            {
                JsonNode? j = null;
                try { var f = System.IO.Path.Combine(d, "mod.json"); if (File.Exists(f)) j = JsonNode.Parse(File.ReadAllText(f)); } catch { }
                var folder = System.IO.Path.GetFileName(d);
                list.Add(new ModInfo(folder, j?["name"]?.ToString() ?? folder, j?["version"]?.ToString() ?? "", j?["author"]?.ToString() ?? "",
                    j?["description"]?.ToString() ?? "", on, d));
            }
        }
        return list;
    }

    /// <summary>Installiert ein Mod aus einer zip-Datei (sicher entpackt). Rückgabe: Ordnername.</summary>
    public static string InstallZip(InstalledGame inst, ModdingInfo m, string zip, IReporter r, CancellationToken ct = default)
    {
        var name = SafeName(System.IO.Path.GetFileNameWithoutExtension(zip));
        var target = System.IO.Path.Combine(ActiveDir(inst, m), name);
        if (Directory.Exists(target) || Directory.Exists(System.IO.Path.Combine(OffDir(inst, m), name)))
            throw new EliosException($"Ein Mod namens «{name}» gibt es schon. Zuerst entfernen oder die zip-Datei umbenennen.");
        var staging = target + ".neu";
        Paths.DeleteDir(staging, true);
        var files = Archive.Extract(zip, staging, name, r, ct);
        // Liegt alles in einem einzigen Oberordner, diesen weglassen.
        var tops = files.Select(f => f.Split('/')[0]).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var source = tops.Count == 1 && files.All(f => f.Contains('/')) ? System.IO.Path.Combine(staging, tops[0]) : staging;
        Directory.CreateDirectory(ActiveDir(inst, m));
        Directory.Move(source, target);
        Paths.DeleteDir(staging, true);
        r.Log($"Mod {name} installiert");
        return name;
    }

    public static void SetEnabled(InstalledGame inst, ModdingInfo m, string folder, bool on)
    {
        var from = System.IO.Path.Combine(on ? OffDir(inst, m) : ActiveDir(inst, m), SafeName(folder));
        var to = System.IO.Path.Combine(on ? ActiveDir(inst, m) : OffDir(inst, m), SafeName(folder));
        if (!Directory.Exists(from)) throw new EliosException($"Mod «{folder}» nicht gefunden.");
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(to)!);
        Directory.Move(from, to);
    }

    public static void Remove(InstalledGame inst, ModdingInfo m, string folder)
    {
        foreach (var dir in new[] { ActiveDir(inst, m), OffDir(inst, m) })
            Paths.DeleteDir(System.IO.Path.Combine(dir, SafeName(folder)));
    }

    /// <summary>Legt ein leeres Mod mit mod.json und Anleitung an. Rückgabe: Ordner.</summary>
    public static string CreateTemplate(InstalledGame inst, ModdingInfo m, string name, string author)
    {
        var folder = SafeName(name);
        var dir = System.IO.Path.Combine(ActiveDir(inst, m), folder);
        if (Directory.Exists(dir)) throw new EliosException($"Ein Mod namens «{folder}» gibt es schon.");
        Directory.CreateDirectory(dir);
        var json = new JsonObject
        {
            ["id"] = folder.ToLowerInvariant(), ["name"] = name.Trim(), ["version"] = "1.0", ["author"] = author,
            ["description"] = "Was dieses Mod verändert.", ["game"] = inst.Id, ["gameVersion"] = inst.Version,
        };
        File.WriteAllText(System.IO.Path.Combine(dir, "mod.json"), json.ToJsonString(Json.Options));
        File.WriteAllText(System.IO.Path.Combine(dir, "LIESMICH.txt"),
            $"Mod «{name.Trim()}» für {inst.Title}\r\n\r\n" +
            "1. In mod.json Name, Version, Autor und Beschreibung anpassen.\r\n" +
            "2. Die Dateien des Mods in diesen Ordner legen (Aufbau siehe Anleitung des Spiels).\r\n" +
            "3. In Elios unter «Modding» ein- und ausschalten. Weitergeben: Ordner als zip packen.\r\n");
        return dir;
    }

    static string SafeName(string name)
    {
        var s = new string(name.Trim().Select(c => char.IsLetterOrDigit(c) || c is '-' or '_' or ' ' or '.' ? c : '_').ToArray()).Trim(' ', '.');
        if (s.Length == 0 || s is "." or "..") throw new EliosException("Ungültiger Mod-Name.");
        return s.Length > 60 ? s[..60] : s;
    }
}

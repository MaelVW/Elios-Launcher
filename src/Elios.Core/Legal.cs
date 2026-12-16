using System.Reflection;

namespace Elios.Core;

/// <summary>Nutzungsbedingungen, Datenschutz und Links. Neue Fassung = neues Datum in <see cref="Version"/>.</summary>
public static class Legal
{
    public const string Version = "2026-12-16-1";
    public const string Copyright = "© 2026 Xiruprojekts";
    public const string RepoUrl = "https://github.com/MaelVW/Elios-Launcher";
    public const string ContactUrl = RepoUrl + "/issues";

    public static string Terms => Read("nutzungsbedingungen");
    public static string Privacy => Read("datenschutz");

    static string Read(string name)
    {
        using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream($"legal.{name}.md")
                      ?? throw new EliosException($"Text '{name}' fehlt im Programm.");
        using var r = new StreamReader(s);
        return r.ReadToEnd();
    }
}

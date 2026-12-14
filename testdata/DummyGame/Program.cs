// Kleines Testspiel fuer den Nexus-Testkatalog: schreibt beim Start eine Datei neben sich und wartet kurz.
var dir = AppContext.BaseDirectory;
var version = File.Exists(Path.Combine(dir, "version.txt")) ? File.ReadAllText(Path.Combine(dir, "version.txt")).Trim() : "?";
File.WriteAllText(Path.Combine(dir, "letzter-start.txt"), $"{DateTime.Now:O} v{version} {string.Join(' ', args)}");
Console.WriteLine($"DUMMY-SPIEL v{version} laeuft ({dir})");
Thread.Sleep(args.Contains("--kurz") ? 500 : 4000);

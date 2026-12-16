using System.Diagnostics;
using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;

namespace Elios.Core;

/// <summary>Adressen auflösen und prüfen: erlaubt sind https://, lokale Dateien und http nur für localhost (Tests).</summary>
public static class Sources
{
    public static Uri ToUri(string source)
    {
        if (Uri.TryCreate(source, UriKind.Absolute, out var u) && u.Scheme is "http" or "https" or "file") return u;
        return new Uri(Path.GetFullPath(source));
    }

    public static Uri Resolve(string baseSource, string reference)
    {
        if (Uri.TryCreate(reference, UriKind.Absolute, out var abs) && abs.Scheme is "http" or "https" or "file") return abs;
        return new Uri(ToUri(baseSource), reference.Replace('\\', '/'));
    }

    public static void EnsureAllowed(Uri u)
    {
        if (u.Scheme == Uri.UriSchemeHttps || u.IsFile) return;
        if (u.Scheme == Uri.UriSchemeHttp && u.IsLoopback) return;
        throw new EliosException($"Unsichere Quelle abgelehnt: {u}. Erlaubt sind nur https:// und lokale Dateien.");
    }

    internal static readonly HttpClient Http = CreateHttp();

    static HttpClient CreateHttp()
    {
        var handler = new SocketsHttpHandler
        {
            AutomaticDecompression = DecompressionMethods.None,
            AllowAutoRedirect = true,
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            ConnectTimeout = TimeSpan.FromSeconds(20),
        };
        var c = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
        c.DefaultRequestHeaders.UserAgent.ParseAdd($"Elios-Launcher/{AppInfo.Version}");
        return c;
    }

    public static async Task<string> ReadTextAsync(Uri uri, CancellationToken ct)
    {
        EnsureAllowed(uri);
        if (uri.IsFile) return await File.ReadAllTextAsync(uri.LocalPath, ct);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        using var resp = await Http.GetAsync(uri, timeout.Token);
        if (!resp.IsSuccessStatusCode) throw new EliosException($"HTTP {(int)resp.StatusCode} beim Laden von {uri}");
        return await resp.Content.ReadAsStringAsync(timeout.Token);
    }
}

/// <summary>Lädt ein Paket (auch in Teilen), setzt abgebrochene Downloads fort und prüft SHA-256.</summary>
public sealed class Downloader(int maxKBps)
{
    const int Buffer = 1 << 17;
    static readonly TimeSpan Stall = TimeSpan.FromSeconds(30);

    public async Task FetchAsync(string catalogSource, PackageInfo pkg, string destFile, string label, IReporter r, CancellationToken ct)
    {
        var parts = pkg.Parts is { Count: > 0 }
            ? pkg.Parts.Select(p => (Uri: Sources.Resolve(catalogSource, p.Url), p.Size)).ToList()
            : [(Sources.Resolve(catalogSource, pkg.Url!), pkg.Size)];
        foreach (var p in parts) Sources.EnsureAllowed(p.Uri);

        // Schon vollständig geladen (z.B. Update scheiterte, weil das Spiel lief)? Dann nicht nochmals laden.
        if (File.Exists(destFile))
        {
            if (new FileInfo(destFile).Length == pkg.Size && Packer.HashFile(destFile, ct).Sha256.Equals(pkg.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                r.Log($"{Path.GetFileName(destFile)} liegt schon geprüft bereit");
                return;
            }
            File.Delete(destFile);
        }

        var partFile = destFile + ".part";
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        long done = 0;
        if (File.Exists(partFile))
        {
            if (new FileInfo(partFile).Length > pkg.Size) File.Delete(partFile);
            else
            {
                done = await HashExistingAsync(partFile, hash, ct);
                if (done > 0) r.Log($"setze download fort bei {Format.Size(done)}");
            }
        }

        var meter = new SpeedMeter();
        var throttleClock = Stopwatch.StartNew();
        long sessionBytes = 0;
        var lastReport = Stopwatch.StartNew();

        await using (var fs = new FileStream(partFile, FileMode.Append, FileAccess.Write, FileShare.None, Buffer, true))
        {
            long offset = 0;
            foreach (var (uri, size) in parts)
            {
                if (done >= offset + size) { offset += size; continue; }
                long got = done - offset;
                r.Log($"download {uri.Segments.LastOrDefault() ?? uri.ToString()} ({Format.Size(size)})");
                await using var src = await OpenAsync(uri, got, ct);
                var buf = new byte[Buffer];
                using var stall = CancellationTokenSource.CreateLinkedTokenSource(ct);
                while (got < size)
                {
                    stall.CancelAfter(Stall);
                    int n;
                    try { n = await src.ReadAsync(buf.AsMemory(0, (int)Math.Min(buf.Length, size - got)), stall.Token); }
                    catch (OperationCanceledException) when (!ct.IsCancellationRequested)
                    { throw new EliosException("Die Verbindung hängt seit 30 Sekunden. Nochmals versuchen setzt den Download fort."); }
                    if (n == 0) throw new EliosException("Verbindung abgebrochen, Download unvollständig. Nochmals versuchen setzt ihn fort.");
                    hash.AppendData(buf, 0, n);
                    await fs.WriteAsync(buf.AsMemory(0, n), ct);
                    got += n; done += n; sessionBytes += n;
                    meter.Add(n);

                    if (maxKBps > 0)
                    {
                        var due = TimeSpan.FromSeconds(sessionBytes / (maxKBps * 1024.0)) - throttleClock.Elapsed;
                        if (due > TimeSpan.Zero) await Task.Delay(due, ct);
                    }
                    if (lastReport.ElapsedMilliseconds >= 150 || done == pkg.Size)
                    {
                        lastReport.Restart();
                        var speed = meter.BytesPerSecond;
                        TimeSpan? eta = speed > 1 ? TimeSpan.FromSeconds((pkg.Size - done) / speed) : null;
                        r.Transfer(new TransferStatus(label, "Download", done, pkg.Size, speed, eta));
                    }
                }
                offset += size;
            }
        }

        r.Transfer(new TransferStatus(label, "Prüfen", done, pkg.Size));
        var actual = Convert.ToHexStringLower(hash.GetHashAndReset());
        if (!actual.Equals(pkg.Sha256, StringComparison.OrdinalIgnoreCase))
        {
            File.Delete(partFile);
            throw new EliosException($"Prüfsumme falsch für {label}: erwartet {pkg.Sha256[..12]}…, erhalten {actual[..12]}…. Die Datei wurde verworfen.");
        }
        r.Log($"sha256 ok {actual[..16]}…");
        File.Move(partFile, destFile, true);
    }

    static async Task<long> HashExistingAsync(string file, IncrementalHash hash, CancellationToken ct)
    {
        await using var fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read, Buffer, true);
        var buf = new byte[Buffer];
        long total = 0;
        int n;
        while ((n = await fs.ReadAsync(buf, ct)) > 0) { hash.AppendData(buf, 0, n); total += n; }
        return total;
    }

    static async Task<Stream> OpenAsync(Uri uri, long offset, CancellationToken ct)
    {
        if (uri.IsFile)
        {
            if (!File.Exists(uri.LocalPath)) throw new EliosException($"Paket nicht gefunden: {uri.LocalPath}");
            var fs = new FileStream(uri.LocalPath, FileMode.Open, FileAccess.Read, FileShare.Read, Buffer, true);
            fs.Seek(offset, SeekOrigin.Begin);
            return fs;
        }
        var req = new HttpRequestMessage(HttpMethod.Get, uri);
        if (offset > 0) req.Headers.Range = new RangeHeaderValue(offset, null);
        var resp = await Sources.Http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
        if (!resp.IsSuccessStatusCode)
        {
            resp.Dispose();
            throw new EliosException($"Download fehlgeschlagen: HTTP {(int)resp.StatusCode} bei {uri}");
        }
        var s = await resp.Content.ReadAsStreamAsync(ct);
        if (offset > 0 && resp.StatusCode != HttpStatusCode.PartialContent)
        {
            // Server kann nicht fortsetzen: Anfang überspringen.
            var skip = new byte[Buffer];
            long left = offset;
            while (left > 0)
            {
                int n = await s.ReadAsync(skip.AsMemory(0, (int)Math.Min(skip.Length, left)), ct);
                if (n == 0) throw new EliosException("Verbindung abgebrochen.");
                left -= n;
            }
        }
        return s;
    }

    sealed class SpeedMeter
    {
        readonly Stopwatch sw = Stopwatch.StartNew();
        readonly Queue<(double T, long B)> samples = new();
        long total;

        public void Add(long n)
        {
            total += n;
            var t = sw.Elapsed.TotalSeconds;
            samples.Enqueue((t, total));
            while (samples.Count > 2 && t - samples.Peek().T > 3) samples.Dequeue();
        }

        public double BytesPerSecond
        {
            get
            {
                if (samples.Count < 2) return 0;
                var (t0, b0) = samples.Peek();
                var dt = sw.Elapsed.TotalSeconds - t0;
                return dt < 0.2 ? 0 : (total - b0) / dt;
            }
        }
    }
}

/// <summary>Zip-Pakete sicher entpacken und erstellen.</summary>
public static class Archive
{
    public static List<string> Extract(string zipPath, string destDir, string label, IReporter r, CancellationToken ct)
    {
        using var zip = ZipFile.OpenRead(zipPath);
        var entries = zip.Entries.Where(e => e.Name.Length > 0).ToList();
        long total = entries.Sum(e => e.Length), done = 0;
        var files = new List<string>(entries.Count);
        var buf = new byte[1 << 17];
        var last = Stopwatch.StartNew();
        Directory.CreateDirectory(destDir);
        foreach (var e in entries)
        {
            ct.ThrowIfCancellationRequested();
            var rel = Paths.Normalize(e.FullName);
            if (!Paths.IsSafeRelative(rel)) throw new EliosException($"Ungültiger Pfad im Paket: {e.FullName}");
            var target = Paths.Inside(destDir, rel);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            using (var src = e.Open())
            using (var dst = new FileStream(target, FileMode.Create, FileAccess.Write, FileShare.None, buf.Length))
            {
                int n;
                while ((n = src.Read(buf, 0, buf.Length)) > 0)
                {
                    ct.ThrowIfCancellationRequested();
                    dst.Write(buf, 0, n);
                    done += n;
                    if (last.ElapsedMilliseconds >= 150) { last.Restart(); r.Transfer(new TransferStatus(label, "Entpacken", done, total)); }
                }
            }
            File.SetLastWriteTime(target, e.LastWriteTime.DateTime);
            if (!OperatingSystem.IsWindows() && (e.ExternalAttributes >> 16) is var mode and > 0)
                File.SetUnixFileMode(target, (UnixFileMode)(mode & 0x1FF));
            files.Add(rel);
        }
        r.Transfer(new TransferStatus(label, "Entpacken", total, total));
        return files;
    }
}

public sealed record PackResult(string File, long Size, string Sha256, long InstalledSize, int FileCount);

/// <summary>Werkzeuge für Spieleentwickler: Pakete bauen und Prüfsummen rechnen.</summary>
public static class Packer
{
    public static PackResult PackFolder(string folder, string zipPath, IEnumerable<string> exclude, IReporter r, string? prefix = null, CancellationToken ct = default)
    {
        folder = Path.GetFullPath(folder);
        prefix = string.IsNullOrWhiteSpace(prefix) ? "" : Paths.Normalize(prefix).Trim('/') + "/";
        if (prefix.Length > 0 && !Paths.IsSafeRelative(prefix.TrimEnd('/'))) throw new EliosException($"Ungültiger Pfad: {prefix}");
        if (!Directory.Exists(folder)) throw new EliosException($"Ordner nicht gefunden: {folder}");
        var ex = exclude.Select(x => Paths.Normalize(x).Trim('/')).Where(x => x.Length > 0).ToList();
        var files = Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
            .Select(f => (Full: f, Rel: Paths.Normalize(Path.GetRelativePath(folder, f))))
            .Where(f => !ex.Any(x => f.Rel.Equals(x, StringComparison.OrdinalIgnoreCase) || f.Rel.StartsWith(x + "/", StringComparison.OrdinalIgnoreCase)))
            .OrderBy(f => f.Rel, StringComparer.Ordinal)
            .ToList();
        long total = files.Sum(f => new FileInfo(f.Full).Length), done = 0;
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(zipPath))!);
        var last = Stopwatch.StartNew();
        using (var zip = ZipFile.Open(zipPath, ZipArchiveMode.Create))
        {
            foreach (var f in files)
            {
                ct.ThrowIfCancellationRequested();
                zip.CreateEntryFromFile(f.Full, prefix + f.Rel, CompressionLevel.Optimal);
                done += new FileInfo(f.Full).Length;
                if (last.ElapsedMilliseconds >= 200) { last.Restart(); r.Transfer(new TransferStatus(Path.GetFileName(zipPath), "Packen", done, total)); }
            }
        }
        r.Transfer(new TransferStatus(Path.GetFileName(zipPath), "Packen", total, total));
        var (size, sha) = HashFile(zipPath, ct);
        return new PackResult(zipPath, size, sha, total, files.Count);
    }

    public static (long Size, string Sha256) HashFile(string file, CancellationToken ct = default)
    {
        using var fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20);
        using var sha = SHA256.Create();
        var hash = sha.ComputeHash(fs);
        return (fs.Length, Convert.ToHexStringLower(hash));
    }

    /// <summary>Teilt eine Datei in Stücke von höchstens partBytes (für Hoster mit Grössengrenze).</summary>
    public static List<(string File, long Size)> Split(string file, long partBytes, string outDir)
    {
        Directory.CreateDirectory(outDir);
        var result = new List<(string, long)>();
        using var src = File.OpenRead(file);
        var buf = new byte[1 << 20];
        int index = 1;
        while (src.Position < src.Length)
        {
            var name = Path.Combine(outDir, $"{Path.GetFileName(file)}.{index:000}");
            long written = 0;
            using (var dst = File.Create(name))
            {
                while (written < partBytes)
                {
                    int n = src.Read(buf, 0, (int)Math.Min(buf.Length, partBytes - written));
                    if (n == 0) break;
                    dst.Write(buf, 0, n);
                    written += n;
                }
            }
            result.Add((name, written));
            index++;
        }
        return result;
    }
}

using System.Collections.Concurrent;
using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using SkiaSharp;

namespace Elios.App;

/// <summary>Ersatz für den WPF-CommandManager: Knöpfe prüfen ihren Zustand neu, wenn sich etwas ändert.</summary>
public static class CommandManager
{
    public static event EventHandler? RequerySuggested;
    static int pending;

    public static void InvalidateRequerySuggested()
    {
        if (Interlocked.Exchange(ref pending, 1) == 1) return;
        Dispatcher.UIThread.Post(() => { pending = 0; RequerySuggested?.Invoke(null, EventArgs.Empty); }, DispatcherPriority.Background);
    }
}

/// <summary>Plattform-Hilfen für Fenster, Dateiauswahl, Öffnen von Adressen und Bilder.</summary>
public static class Ui
{
    public static Window? MainWindow => (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow;

    public static void Post(Action a) => Dispatcher.UIThread.Post(a);

    public static void Shutdown() => (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.Shutdown();

    /// <summary>Adresse, Datei oder Ordner mit dem Standardprogramm des Systems öffnen.</summary>
    public static void Open(string target)
    {
        try
        {
            if (OperatingSystem.IsWindows()) Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
            else if (OperatingSystem.IsMacOS()) Process.Start("open", [target]);
            else Process.Start("xdg-open", [target]);
        }
        catch { }
    }

    /// <summary>Eine Datei wählen. Muster z.B. "*.png", "*.jpg".</summary>
    public static async Task<string?> PickFileAsync(string title, string kind, params string[] patterns)
    {
        if (MainWindow is not { } w) return null;
        var files = await w.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = title,
            AllowMultiple = false,
            FileTypeFilter = [new FilePickerFileType(kind) { Patterns = patterns }],
        });
        return files.Count == 0 ? null : files[0].TryGetLocalPath();
    }

    // ---------------------------------------------------------------- Bilder

    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(30) };
    static readonly ConcurrentDictionary<string, Task<Bitmap?>> Cache = new();

    /// <summary>Bild von einer Adresse oder Datei laden (zwischengespeichert). width = auf diese Breite verkleinern.</summary>
    public static Task<Bitmap?> LoadImageAsync(Uri? uri, int width = 0, bool fresh = false)
    {
        if (uri == null) return Task.FromResult<Bitmap?>(null);
        var key = uri.AbsoluteUri + "|" + width;
        if (fresh) Cache.TryRemove(key, out _);
        return Cache.GetOrAdd(key, _ => Load(uri, width));
    }

    static async Task<Bitmap?> Load(Uri uri, int width)
    {
        try
        {
            byte[] data = uri.IsFile ? await File.ReadAllBytesAsync(uri.LocalPath) : await Http.GetByteArrayAsync(uri);
            using var ms = new MemoryStream(data);
            return width > 0 ? Bitmap.DecodeToWidth(ms, width, BitmapInterpolationMode.HighQuality) : new Bitmap(ms);
        }
        catch { return null; }
    }

    /// <summary>Schneidet die Mitte quadratisch aus und verkleinert auf size×size (PNG).</summary>
    public static byte[] SquarePng(string file, int size)
    {
        using var src = SKBitmap.Decode(file) ?? throw new InvalidDataException("kein Bild");
        int side = Math.Min(src.Width, src.Height);
        using var crop = new SKBitmap(side, side);
        src.ExtractSubset(crop, SKRectI.Create((src.Width - side) / 2, (src.Height - side) / 2, side, side));
        using var scaled = crop.Resize(new SKImageInfo(size, size), SKFilterQuality.High);
        using var img = SKImage.FromBitmap(scaled);
        return img.Encode(SKEncodedImageFormat.Png, 100).ToArray();
    }

    /// <summary>Verkleinert auf höchstens maxWidth Pixel Breite und speichert als JPEG unter 3 MB.</summary>
    public static byte[] Jpeg(string file, int maxWidth)
    {
        using var src = SKBitmap.Decode(file) ?? throw new InvalidDataException("kein Bild");
        using var img0 = src.Width > maxWidth
            ? src.Resize(new SKImageInfo(maxWidth, (int)Math.Round((double)src.Height * maxWidth / src.Width)), SKFilterQuality.High)
            : src.Copy();
        using var img = SKImage.FromBitmap(img0);
        for (int q = 90; ; q -= 15)
        {
            var bytes = img.Encode(SKEncodedImageFormat.Jpeg, q).ToArray();
            if (bytes.Length < 3_000_000 || q <= 45) return bytes;
        }
    }
}

public static class UiFolders
{
    public static async Task<string?> PickFolderAsync(string title)
    {
        if (Ui.MainWindow is not { } w) return null;
        var r = await w.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = title, AllowMultiple = false });
        return r.Count == 0 ? null : r[0].TryGetLocalPath();
    }
}

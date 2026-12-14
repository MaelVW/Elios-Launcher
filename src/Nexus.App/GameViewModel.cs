using System.Collections.ObjectModel;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Nexus.Core;

namespace Nexus.App;

/// <summary>Ein Spiel in der Bibliothek: Momentaufnahme aus Katalog und Installationsstand.</summary>
public sealed class GameViewModel : ObservableObject
{
    static readonly Brush AccentBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x39, 0xF5, 0x9A)));
    static readonly Brush CyanBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x3F, 0xC8, 0xFF)));
    static readonly Brush MutedBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x6E, 0x80, 0x91)));
    static readonly Brush WarnBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xFF, 0xC2, 0x4B)));

    public GameEntry? Entry { get; }
    public InstalledGame? Installed { get; }
    public GameStatus Status { get; }
    public bool IsRunning { get; }

    public GameViewModel(GameEntry entry, GameManager mgr, bool running)
    {
        Entry = entry;
        Installed = mgr.Installed(entry.Id);
        Status = mgr.GetStatus(entry);
        IsRunning = running;
        Id = entry.Id;
        Title = entry.Title;
        BannerImage = LoadImage(mgr.ResolveAsset(entry.Banner));
        IconImage = LoadImage(mgr.ResolveAsset(entry.Icon)) ?? BannerImage;
        foreach (var x in entry.Extras)
            Extras.Add(new ExtraViewModel(x, Installed, Installed?.Extras.GetValueOrDefault(x.Id)));
    }

    /// <summary>Installiert, aber nicht (mehr) im Katalog.</summary>
    public GameViewModel(InstalledGame inst, bool running)
    {
        Installed = inst;
        Status = GameStatus.Installed;
        IsRunning = running;
        Id = inst.Id;
        Title = inst.Title;
    }

    public string Id { get; }
    public string Title { get; }
    public string Developer => Entry?.Developer is { Length: > 0 } d ? $"von {d}" : "";
    public string Description => Entry?.Description ?? "Dieses Spiel ist installiert, steht aber nicht (mehr) im Katalog.";
    public string TagLine => "// " + string.Join("  ·  ", (Entry?.Tags ?? []).Select(t => t.ToUpperInvariant()));
    public string? Notes => Entry?.Notes;
    public bool HasNotes => !string.IsNullOrWhiteSpace(Notes);
    public ImageSource? BannerImage { get; }
    public ImageSource? IconImage { get; }
    public ObservableCollection<ExtraViewModel> Extras { get; } = [];
    public bool HasExtras => Extras.Count > 0;

    public string Initials => string.Concat(Title.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(w => char.ToUpperInvariant(w[0])));

    public Brush TileBrush
    {
        get
        {
            // Farbe aus der ID, damit jedes Spiel ohne Bild trotzdem eigen aussieht.
            int h = Id.Aggregate(17, (a, c) => a * 31 + c) & 0x7fffffff;
            var hue = h % 360;
            var b = new LinearGradientBrush(Hsl(hue, 0.55, 0.22), Hsl((hue + 40) % 360, 0.6, 0.08), 45);
            b.Freeze();
            return b;
        }
    }

    public bool IsInstalled => Installed != null;
    public bool IsUpdate => Status == GameStatus.UpdateAvailable;
    public bool CanPlay => IsInstalled && !IsRunning;

    public string StatusText => IsRunning ? "läuft" : Status switch
    {
        GameStatus.Installed when Entry == null => "nicht mehr im Katalog",
        GameStatus.Installed => "installiert",
        GameStatus.UpdateAvailable => "update verfügbar",
        _ => "nicht installiert",
    };

    public Brush StatusBrush => IsRunning ? AccentBrush : Status switch
    {
        GameStatus.Installed when Entry == null => WarnBrush,
        GameStatus.Installed => AccentBrush,
        GameStatus.UpdateAvailable => CyanBrush,
        _ => MutedBrush,
    };

    public string PrimaryText => IsRunning ? "LÄUFT" : Status switch
    {
        GameStatus.NotInstalled => "INSTALLIEREN",
        GameStatus.UpdateAvailable => "AKTUALISIEREN",
        _ => "SPIELEN",
    };

    public Brush PrimaryBrush => Status is GameStatus.Installed || IsRunning ? AccentBrush : CyanBrush;
    public Color PrimaryColor => ((SolidColorBrush)PrimaryBrush).Color;

    public string VersionText => Installed != null && Entry != null && Installed.Version != Entry.Version
        ? $"{Installed.Version} → {Entry.Version}"
        : Entry?.Version ?? Installed?.Version ?? "";

    public string SizeText
    {
        get
        {
            if (Entry == null) return "–";
            long dl = Entry.Package.Size + Extras.Where(x => x.IsSelected && !x.IsInstalled).Sum(x => x.Extra.Package.Size);
            if (Installed == null) return $"{Format.Size(dl)} Download";
            static long OnDisk(PackageInfo p) => p.IsFile || p.InstalledSize <= 0 ? p.Size : p.InstalledSize;
            return Format.Size(OnDisk(Entry.Package) + Extras.Where(x => x.IsInstalled).Sum(x => OnDisk(x.Extra.Package)));
        }
    }

    public void RefreshSize() => Raise(nameof(SizeText));

    public IReadOnlyList<KeyValuePair<string, string>> Details
    {
        get
        {
            var list = new List<KeyValuePair<string, string>>();
            if (Entry?.Developer is { Length: > 0 } dev) list.Add(new("ENTWICKLER", dev));
            if (Entry?.Released is { Length: > 0 } rel) list.Add(new("ERSCHIENEN", rel));
            if (Entry != null) list.Add(new("KATALOG", Entry.Version));
            if (Installed != null)
            {
                list.Add(new("INSTALLIERT", $"{Installed.Version} · {Installed.InstalledAt:dd.MM.yyyy}"));
                list.Add(new("ORDNER", Installed.Path));
            }
            if (Entry != null) list.Add(new("SHA-256", Entry.Package.Sha256[..16] + "…"));
            return list;
        }
    }

    public IEnumerable<string> SelectedExtraIds() => Extras.Where(x => x.IsSelected).Select(x => x.Extra.Id);

    static ImageSource? LoadImage(Uri? uri)
    {
        if (uri == null) return null;
        try
        {
            var bi = new BitmapImage();
            bi.BeginInit();
            bi.UriSource = uri;
            bi.CacheOption = BitmapCacheOption.OnLoad;
            bi.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
            bi.EndInit();
            if (bi.CanFreeze && !bi.IsDownloading) bi.Freeze();
            return bi;
        }
        catch { return null; }
    }

    static Brush Freeze(Brush b) { b.Freeze(); return b; }

    static Color Hsl(double h, double s, double l)
    {
        double c = (1 - Math.Abs(2 * l - 1)) * s, x = c * (1 - Math.Abs(h / 60 % 2 - 1)), m = l - c / 2;
        var (r, g, b) = h switch { < 60 => (c, x, 0d), < 120 => (x, c, 0d), < 180 => (0d, c, x), < 240 => (0d, x, c), < 300 => (x, 0d, c), _ => (c, 0d, x) };
        return Color.FromRgb((byte)((r + m) * 255), (byte)((g + m) * 255), (byte)((b + m) * 255));
    }
}

public sealed class ExtraViewModel : ObservableObject
{
    public ExtraEntry Extra { get; }
    readonly InstalledExtra? installed;
    readonly bool gameInstalled;
    bool selected;

    public ExtraViewModel(ExtraEntry x, InstalledGame? game, InstalledExtra? inst)
    {
        Extra = x;
        installed = inst;
        gameInstalled = game != null;
        selected = !x.Optional || x.Recommended;
    }

    public string Title => Extra.Title;
    public string Description => Extra.Description;
    public bool IsInstalled => installed != null;
    public bool ShowCheck => !gameInstalled;
    public bool ShowAction => gameInstalled && (Extra.Optional || !IsInstalled);
    public bool CanSelect => Extra.Optional;
    public string ActionText => IsInstalled ? "ENTFERNEN" : "LADEN";

    public string Meta
    {
        get
        {
            var size = Format.Size(Extra.Package.Size);
            if (installed != null) return installed.Version != Extra.Version ? $"{size} · update {installed.Version} → {Extra.Version}" : $"{size} · installiert";
            return $"{size} · {(!Extra.Optional ? "pflicht" : Extra.Recommended ? "empfohlen" : "optional")}";
        }
    }

    public bool IsSelected
    {
        get => selected;
        set { if (Set(ref selected, value)) SelectionChanged?.Invoke(); }
    }

    public Action? SelectionChanged { get; set; }
}

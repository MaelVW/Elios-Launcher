using System.Collections.ObjectModel;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Elios.Core;

namespace Elios.App;

/// <summary>Ein Spiel: Momentaufnahme aus Katalog, Sammlung und Installationsstand.</summary>
public sealed class GameViewModel : ObservableObject
{
    internal static readonly Brush GoldBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xEC, 0xE9, 0xE2)));
    internal static readonly Brush EmberBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xFF, 0xFF, 0xFF)));
    internal static readonly Brush MutedBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x86, 0x83, 0x7D)));
    internal static readonly Brush CrimsonBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xD4, 0x7E, 0x77)));
    static readonly Brush Hatched = Freeze(new DrawingBrush(new DrawingGroup { Children =
    {
        new GeometryDrawing(new SolidColorBrush(Color.FromRgb(0x13, 0x13, 0x13)), null, new RectangleGeometry(new System.Windows.Rect(0, 0, 9, 9))),
        new GeometryDrawing(null, new Pen(new SolidColorBrush(Color.FromArgb(0x2A, 0xEC, 0xE9, 0xE2)), 1), new LineGeometry(new System.Windows.Point(0, 9), new System.Windows.Point(9, 0))),
    } }) { TileMode = TileMode.Tile, Viewport = new System.Windows.Rect(0, 0, 9, 9), ViewportUnits = BrushMappingMode.Absolute });

    public GameEntry? Entry { get; }
    public InstalledGame? Installed { get; }
    public GameStatus Status { get; }
    public bool IsRunning { get; }
    public bool InLibrary { get; }

    public GameViewModel(GameEntry entry, GameManager mgr, bool running)
    {
        Entry = entry;
        Installed = mgr.Installed(entry.Id);
        Status = mgr.GetStatus(entry);
        IsRunning = running;
        InLibrary = mgr.InLibrary(entry.Id);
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
        InLibrary = true;
        Id = inst.Id;
        Title = inst.Title;
    }

    public string Id { get; }
    public string Title { get; }
    public string Developer => Entry?.Developer is { Length: > 0 } d ? $"ein Werk von {d}" : "";
    public string Description => Entry?.Description ?? "Dieses Spiel ist installiert, steht aber nicht mehr im Katalog.";
    public string ShortDescription => Description.Split('\n', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";
    public string TagLine => string.Join("  ·  ", Entry?.Tags ?? []);
    public string? Notes => Entry?.Notes;
    public bool HasNotes => !string.IsNullOrWhiteSpace(Notes);
    public string Released => Entry?.Released ?? "";
    public ImageSource? BannerImage { get; }
    public ImageSource? IconImage { get; }
    public bool HasBanner => BannerImage != null;
    public ObservableCollection<ExtraViewModel> Extras { get; } = [];
    public bool HasExtras => Extras.Count > 0;
    public bool IsInCatalog => Entry != null;

    public string Initials => string.Concat(Title.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(w => char.ToUpperInvariant(w[0])));

    /// <summary>Schraffur wie im Holzschnitt, falls ein Spiel kein Bild hat.</summary>
    public Brush TileBrush => Hatched;

    public bool IsInstalled => Installed != null;
    public bool IsUpdate => Status == GameStatus.UpdateAvailable;
    public bool CanPlay => IsInstalled && !IsRunning;

    public string StatusText => IsRunning ? "läuft gerade" : Status switch
    {
        GameStatus.Installed when Entry == null => "nicht mehr im Katalog",
        GameStatus.Installed => "bereit",
        GameStatus.UpdateAvailable => "Update verfügbar",
        _ => "nicht installiert",
    };

    public Brush StatusBrush => IsRunning ? GoldBrush : Status switch
    {
        GameStatus.Installed when Entry == null => CrimsonBrush,
        GameStatus.Installed => GoldBrush,
        GameStatus.UpdateAvailable => EmberBrush,
        _ => MutedBrush,
    };

    public string PrimaryText => IsRunning ? "LÄUFT" : Status switch
    {
        GameStatus.NotInstalled => "INSTALLIEREN",
        GameStatus.UpdateAvailable => "AKTUALISIEREN",
        _ => "SPIELEN",
    };

    public string ShopButtonText => !InLibrary ? "HOLEN" : IsInstalled ? "IN DER SAMMLUNG" : "INSTALLIEREN";
    public bool ShopIsGet => !InLibrary;

    public string VersionText => Installed != null && Entry != null && Installed.Version != Entry.Version
        ? $"{Installed.Version} → {Entry.Version}"
        : Entry?.Version ?? Installed?.Version ?? "";

    public long DownloadSize => Entry == null ? 0 : Entry.Package.Size + Extras.Where(x => x.Extra.Recommended || !x.Extra.Optional).Sum(x => x.Extra.Package.Size);

    public string SizeText
    {
        get
        {
            if (Entry == null) return "–";
            if (Installed == null) return Format.Size(DownloadSize);
            static long OnDisk(PackageInfo p) => p.IsFile || p.InstalledSize <= 0 ? p.Size : p.InstalledSize;
            return Format.Size(OnDisk(Entry.Package) + Extras.Where(x => x.IsInstalled).Sum(x => OnDisk(x.Extra.Package)));
        }
    }

    public string SizeLabel => Installed == null ? "DOWNLOAD" : "AUF DER PLATTE";

    public IReadOnlyList<KeyValuePair<string, string>> Details
    {
        get
        {
            var list = new List<KeyValuePair<string, string>>();
            if (Entry?.Developer is { Length: > 0 } dev) list.Add(new("Entwickler", dev));
            if (Released.Length > 0) list.Add(new("Erschienen", Released));
            if (Entry != null) list.Add(new("Neueste Version", Entry.Version));
            if (Installed != null)
            {
                list.Add(new("Installiert", $"{Installed.Version}, am {Installed.InstalledAt:dd.MM.yyyy}"));
                list.Add(new("Ordner", Installed.Path));
            }
            if (Entry != null) list.Add(new("Prüfsumme", Entry.Package.Sha256[..16] + "…"));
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
            if (bi.IsDownloading) return bi;
            // Graustufen: die Bilder fügen sich in das Schwarz-Weiss von Elios.
            var gray = new FormatConvertedBitmap(bi, PixelFormats.Gray8, null, 0);
            gray.Freeze();
            return gray;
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
    public bool ShowAction => gameInstalled && (Extra.Optional || !IsInstalled);
    public bool CanSelect => Extra.Optional;
    public string ActionText => IsInstalled ? "ENTFERNEN" : "LADEN";

    public string Meta
    {
        get
        {
            var size = Format.Size(Extra.Package.Size);
            if (installed != null) return installed.Version != Extra.Version ? $"{size} · Update {installed.Version} → {Extra.Version}" : $"{size} · installiert";
            return $"{size} · {(!Extra.Optional ? "gehört dazu" : Extra.Recommended ? "empfohlen" : "freiwillig")}";
        }
    }

    public bool IsSelected
    {
        get => selected;
        set { if (Set(ref selected, value)) SelectionChanged?.Invoke(); }
    }

    public Action? SelectionChanged { get; set; }
}

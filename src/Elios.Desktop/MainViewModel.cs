using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows.Input;
using Avalonia;
using Elios.Core;

namespace Elios.App;

public sealed record NewsItem(string Game, string Version, string Date, string Text);
public sealed record DocBlock(string Text, double Size, bool Serif, Thickness Margin);

public sealed class MainViewModel : ObservableObject
{
    readonly GameManager mgr = new(Settings.Load());
    readonly Dictionary<string, System.Diagnostics.Process> running = [];

    public ObservableCollection<GameViewModel> Games { get; } = [];
    public ObservableCollection<GameViewModel> LibraryView { get; } = [];
    public ObservableCollection<GameViewModel> ShopGames { get; } = [];
    public ObservableCollection<NewsItem> News { get; } = [];

    public ICommand PrimaryCommand { get; }
    public ICommand PlayCommand { get; }
    public ICommand OpenFolderCommand { get; }
    public ICommand UninstallCommand { get; }
    public ICommand ExtraCommand { get; }
    public ICommand ShopCommand { get; }
    public ICommand ShowInLibraryCommand { get; }
    public ICommand GoShopCommand { get; }
    public ICommand ShowProcessCommand { get; }
    public ICommand DismissNoticeCommand { get; }
    public ICommand ReloadCommand { get; }
    public ICommand SaveSettingsCommand { get; }
    public ICommand BrowseInstallDirCommand { get; }
    public ICommand BrowseCatalogCommand { get; }
    public ICommand AcceptTermsCommand { get; }
    public ICommand QuitCommand { get; }
    public ICommand ShowDocCommand { get; }
    public ICommand CloseDocCommand { get; }
    public ICommand OpenUrlCommand { get; }
    public ICommand ShowAccountCommand { get; }
    public AccountViewModel Account { get; }
    public BetaViewModel Beta { get; }
    public CommunityViewModel Community { get; }
    public ModdingViewModel Modding { get; }
    readonly AccountClient accounts;
    public ObservableCollection<DocBlock> DocBlocks { get; } = [];

    public MainViewModel()
    {
        Games.CollectionChanged += (_, _) => RefreshLibraryView();

        bool Free() => Process is not { IsRunning: true };
        PrimaryCommand = new RelayCommand(Primary, () => Selected is { IsRunning: false } s && (s.IsInstalled || s.IsInCatalog) && (s.CanPlay && !s.IsUpdate || Free()));
        PlayCommand = new RelayCommand(() => PlayById(Selected!.Id), () => Selected is { CanPlay: true });
        OpenFolderCommand = new RelayCommand(OpenFolder, () => Selected is { IsInstalled: true });
        UninstallCommand = new RelayCommand(() => Open(ProcessKind.Uninstall, Selected!), () => Free() && Selected is { IsInstalled: true, IsRunning: false });
        ExtraCommand = new RelayCommand(p => OpenExtra((ExtraViewModel)p!), _ => Free() && Selected is { IsRunning: false, IsInCatalog: true });
        ShopCommand = new RelayCommand(p => Shop((GameViewModel)p!), _ => true);
        ShowInLibraryCommand = new RelayCommand(p => ShowInLibrary((GameViewModel)p!));
        GoShopCommand = new RelayCommand(() => Page = "shop");
        ShowProcessCommand = new RelayCommand(() => { if (Process != null) Process.IsOpen = true; });
        DismissNoticeCommand = new RelayCommand(() => Notice = "");
        ReloadCommand = new RelayCommand(() => _ = ReloadCatalogAsync(), Free);
        SaveSettingsCommand = new RelayCommand(SaveSettings, Free);
        BrowseInstallDirCommand = new RelayCommand(BrowseInstallDir);
        BrowseCatalogCommand = new RelayCommand(BrowseCatalog);
        AcceptTermsCommand = new RelayCommand(AcceptTerms, () => TermsChecked);
        QuitCommand = new RelayCommand(() => Ui.Shutdown());
        ShowDocCommand = new RelayCommand(p => ShowDoc((string)p!));
        CloseDocCommand = new RelayCommand(() => DocVisible = false);
        OpenUrlCommand = new RelayCommand(p => Ui.Open((string)p!));
        needsTerms = !mgr.Settings.TermsOk;
        accounts = new AccountClient(mgr.Settings);
        Account = new AccountViewModel(accounts);
        Community = new CommunityViewModel(accounts, () => Games, News);
        Modding = new ModdingViewModel(() => Games, () => Account.HeaderText);
        Beta = new BetaViewModel(accounts, () => Page = "account");
        Account.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName != nameof(AccountViewModel.SignedIn)) return;
            if (Account.SignedIn && mgr.Settings.GuestMode) { mgr.Settings.GuestMode = false; mgr.Settings.Save(); }
            Raise(nameof(NeedsLogin));
            if (!Account.SignedIn && Page == "account") Page = "library";
            _ = Beta.ReloadAsync();
        };
        ShowAccountCommand = new RelayCommand(() => Page = "account");
        GuestCommand = new RelayCommand(() =>
        {
            mgr.Settings.GuestMode = true;
            mgr.Settings.Save();
            Raise(nameof(NeedsLogin));
        });
        LoadSettingsFields();
    }

    public async Task InitAsync()
    {
        await ReloadCatalogAsync();
        await Account.InitAsync();
    }

    // ---------------------------------------------------------------- Seiten

    string page = "library";
    public string Page
    {
        get => page;
        set
        {
            if (!Set(ref page, value)) return;
            foreach (var p in new[] { nameof(IsLibrary), nameof(IsShop), nameof(IsCommunity), nameof(IsModding), nameof(IsSettings), nameof(IsAccount) }) Raise(p);
            if (value == "settings") LoadSettingsFields();
            if (value == "community") _ = Community.LoadAsync();
            if (value == "modding") Modding.SetGames();
        }
    }
    public bool IsLibrary { get => Page == "library"; set { if (value) Page = "library"; } }
    public bool IsShop { get => Page == "shop"; set { if (value) Page = "shop"; } }
    public bool IsCommunity { get => Page == "community"; set { if (value) Page = "community"; } }
    public bool IsModding { get => Page == "modding"; set { if (value) Page = "modding"; } }
    public bool IsSettings { get => Page == "settings"; set { if (value) Page = "settings"; } }
    public bool IsAccount => Page == "account";

    // ---------------------------------------------------------------- Zustand

    GameViewModel? selected;
    public GameViewModel? Selected
    {
        get => selected;
        set { if (Set(ref selected, value)) { Raise(nameof(HasSelection)); Beta.SetGame(value); } }
    }
    public bool HasSelection => Selected != null;

    string searchText = "";
    public string SearchText
    {
        get => searchText;
        set { if (Set(ref searchText, value)) { RefreshLibraryView(); Raise(nameof(SearchEmpty)); } }
    }
    public bool SearchEmpty => SearchText.Length == 0;

    GameViewModel? featured;
    public GameViewModel? Featured { get => featured; private set => Set(ref featured, value); }

    string libraryHeader = "", catalogInfo = "", notice = "", statusLeft = "", statusRight = "";
    public string LibraryHeader { get => libraryHeader; private set => Set(ref libraryHeader, value); }
    public string CatalogInfo { get => catalogInfo; private set => Set(ref catalogInfo, value); }
    public string StatusLeft { get => statusLeft; private set => Set(ref statusLeft, value); }
    public string StatusRight { get => statusRight; private set => Set(ref statusRight, value); }
    public string Notice
    {
        get => notice;
        private set { if (Set(ref notice, value)) Raise(nameof(HasNotice)); }
    }
    public bool HasNotice => Notice.Length > 0;
    public bool LibraryEmpty => !Games.Any(g => g.InLibrary);
    public bool ShopEmpty => ShopGames.Count == 0;

    ProcessViewModel? process;
    public ProcessViewModel? Process { get => process; private set => Set(ref process, value); }

    // Einstellungen (Eingabefelder)
    string setInstallDir = "", setCatalog = "", setLimit = "0", settingsMessage = "";
    public string SetInstallDir { get => setInstallDir; set => Set(ref setInstallDir, value); }
    public string SetCatalog { get => setCatalog; set => Set(ref setCatalog, value); }
    public string SetLimit { get => setLimit; set => Set(ref setLimit, value); }
    bool setSharePlaying;
    public bool SetSharePlaying { get => setSharePlaying; set => Set(ref setSharePlaying, value); }
    public string SettingsMessage { get => settingsMessage; private set => Set(ref settingsMessage, value); }
    public string DataDirText => Settings.DataDir;
    public string VersionText => $"Elios Launcher {AppInfo.Version}";

    // ---------------------------------------------------------------- Nutzungsbedingungen und Texte

    bool needsTerms, termsChecked, docVisible;
    string docTitle = "";
    public bool NeedsTerms { get => needsTerms; private set => Set(ref needsTerms, value); }
    /// <summary>Ohne Konto keine Nutzung: nach den Nutzungsbedingungen kommt die Anmeldung.</summary>
    public bool NeedsLogin => !NeedsTerms && !Account.SignedIn && !mgr.Settings.GuestMode;
    public ICommand GuestCommand { get; }
    public bool TermsChecked { get => termsChecked; set { if (Set(ref termsChecked, value)) CommandManager.InvalidateRequerySuggested(); } }
    public bool DocVisible { get => docVisible; private set => Set(ref docVisible, value); }
    public string DocTitle { get => docTitle; private set => Set(ref docTitle, value); }
    public string Copyright => Legal.Copyright;
    public string RepoUrl => Legal.RepoUrl;
    public string ContactUrl => Legal.ContactUrl;

    void AcceptTerms()
    {
        mgr.Settings.TermsAccepted = Legal.Version;
        mgr.Settings.Save();
        NeedsTerms = false;
        Raise(nameof(NeedsLogin));
    }

    /// <summary>Zeigt einen der mitgelieferten Texte (einfaches Markdown: #, ##, -, Absätze).</summary>
    void ShowDoc(string which)
    {
        var text = which == "privacy" ? Legal.Privacy : Legal.Terms;
        DocTitle = which == "privacy" ? "Datenschutz" : "Nutzungsbedingungen";
        DocBlocks.Clear();
        var para = new List<string>();
        void Flush() { if (para.Count > 0) { DocBlocks.Add(new DocBlock(string.Join(" ", para), 17, false, new Thickness(0, 0, 0, 10))); para.Clear(); } }
        foreach (var raw in text.Replace("`", "").Split('\n'))
        {
            var line = raw.TrimEnd('\r');
            if (line.StartsWith("# ")) { Flush(); continue; }
            if (line.StartsWith("## ")) { Flush(); DocBlocks.Add(new DocBlock(line[3..], 16, true, new Thickness(0, 14, 0, 6))); }
            else if (line.StartsWith("- ")) { Flush(); DocBlocks.Add(new DocBlock("–  " + line[2..], 17, false, new Thickness(16, 0, 0, 4))); }
            else if (line.Trim().Length == 0) Flush();
            else para.Add(line.Trim());
        }
        Flush();
        DocVisible = true;
    }

    // ---------------------------------------------------------------- Katalog

    async Task ReloadCatalogAsync()
    {
        Notice = "";
        try
        {
            var cat = await Task.Run(() => mgr.LoadCatalogAsync());
            if (cat.Offline) Notice = "Der Katalog ist gerade nicht erreichbar. Elios zeigt die zuletzt gesehene Fassung.";
        }
        catch (Exception e)
        {
            Notice = e.Message;
        }
        Rebuild();
    }

    void Rebuild()
    {
        mgr.ReloadState();
        var id = Selected?.Id;
        Games.Clear();
        ShopGames.Clear();
        News.Clear();
        var entries = mgr.Catalog?.Games ?? [];
        foreach (var g in entries)
        {
            var vm = new GameViewModel(g, mgr, running.ContainsKey(g.Id));
            Games.Add(vm);
            ShopGames.Add(vm);
            if (!string.IsNullOrWhiteSpace(g.Notes)) News.Add(new NewsItem(g.Title, g.Version, g.Released ?? "", g.Notes!));
        }
        foreach (var i in mgr.State.Games.Where(i => i.IsPresent && entries.All(e => e.Id != i.Id)))
            Games.Add(new GameViewModel(i, running.ContainsKey(i.Id)));

        Featured = ShopGames.FirstOrDefault(g => g.HasBanner) ?? ShopGames.FirstOrDefault();
        Selected = Games.FirstOrDefault(g => g.Id == id && g.InLibrary) ?? LibraryView.FirstOrDefault();
        int count = Games.Count(g => g.InLibrary), inst = Games.Count(g => g.IsInstalled);
        LibraryHeader = $"SAMMLUNG  ·  {count}";
        CatalogInfo = mgr.Catalog == null ? "kein Katalog" : $"{mgr.Catalog.Name}{(mgr.Catalog.Offline ? " (offline)" : "")}  ·  {inst} von {count} installiert";
        Raise(nameof(LibraryEmpty));
        Raise(nameof(ShopEmpty));
        Community.SetGames();
        Modding.SetGames();
        UpdateStatus();
        CommandManager.InvalidateRequerySuggested();
    }

    /// <summary>Beim Zurückkehren ins Fenster: hat die Kommandozeile inzwischen etwas geändert?</summary>
    public void RefreshIfChanged()
    {
        if (Process is not { IsRunning: true } && mgr.StateChangedOnDisk()) Rebuild();
    }

    void UpdateStatus()
    {
        StatusLeft = $"{VersionText}   ·   Spiele in {mgr.Settings.InstallDir}";
        StatusRight = running.Count switch { 0 => "bereit", 1 => "ein Spiel läuft", var n => $"{n} Spiele laufen" };
    }

    // ---------------------------------------------------------------- Aktionen

    void Primary()
    {
        var g = Selected;
        if (g == null) return;
        if (g.Status == GameStatus.NotInstalled) Open(ProcessKind.Install, g);
        else if (g.Status == GameStatus.UpdateAvailable) Open(ProcessKind.Update, g);
        else PlayById(g.Id);
    }

    void Shop(GameViewModel g)
    {
        if (g.InLibrary && g.IsInstalled) { ShowInLibrary(g); return; }
        if (Process is { IsRunning: true })
        {
            if (!g.InLibrary) { mgr.AddToLibrary(g.Id); Rebuild(); }
            Process.IsOpen = true;
            return;
        }
        bool fresh = !g.InLibrary;
        if (fresh) { mgr.AddToLibrary(g.Id); Rebuild(); }
        var vm = Games.First(x => x.Id == g.Id);
        Open(ProcessKind.Install, vm, fromShop: fresh);
    }

    void ShowInLibrary(GameViewModel g)
    {
        Page = "library";
        SearchText = "";
        Selected = Games.FirstOrDefault(x => x.Id == g.Id && x.InLibrary) ?? Selected;
    }

    void OpenExtra(ExtraViewModel x)
    {
        if (Selected == null) return;
        Open(x.IsInstalled ? ProcessKind.ExtraRemove : ProcessKind.ExtraInstall, Selected, x);
    }

    void Open(ProcessKind kind, GameViewModel g, ExtraViewModel? extra = null, bool fromShop = false)
    {
        if (Process is { IsRunning: true }) { Process.IsOpen = true; return; }
        Process = new ProcessViewModel(this, mgr, kind, g, extra, fromShop);
    }

    internal void CloseProcess(ProcessViewModel vm)
    {
        if (Process == vm) Process = null;
    }

    internal void AfterProcess()
    {
        Rebuild();
        if (Process is { IsDone: true, Kind: ProcessKind.Install } p) ShowInLibrary(p.Game);
    }

    internal void PlayById(string id)
    {
        try
        {
            var g = Games.FirstOrDefault(x => x.Id == id);
            var p = mgr.Launch(id);
            running[id] = p;
            if (mgr.Settings.SharePlayingEffective) _ = accounts.SetPlayingAsync(id);
            p.EnableRaisingEvents = true;
            p.Exited += (_, _) => Ui.Post(() =>
            {
                running.Remove(id);
                if (running.Count == 0) _ = accounts.SetPlayingAsync(null);
                Rebuild();
            });
            Rebuild();
        }
        catch (Exception e)
        {
            Notice = e.Message;
        }
    }

    void OpenFolder()
    {
        if (Selected?.Installed is { } i && Directory.Exists(i.Path))
            Ui.Open(i.Path);
    }

    // ---------------------------------------------------------------- Einstellungen

    void LoadSettingsFields()
    {
        SetInstallDir = mgr.Settings.InstallDir;
        SetCatalog = mgr.Settings.CatalogSource;
        SetLimit = mgr.Settings.MaxDownloadKBps.ToString();
        SetSharePlaying = mgr.Settings.SharePlayingEffective;
        SettingsMessage = "";
    }

    void SaveSettings()
    {
        try
        {
            if (!int.TryParse(SetLimit.Trim(), out var limit) || limit < 0) { SettingsMessage = "Download-Limit: bitte eine ganze Zahl ab 0."; return; }
            var catalog = SetCatalog.Trim();
            if (catalog.Length > 0)
            {
                if (!catalog.StartsWith("http", StringComparison.OrdinalIgnoreCase)) catalog = Path.GetFullPath(catalog);
                Sources.EnsureAllowed(Sources.ToUri(catalog));
            }
            mgr.Settings.InstallDir = Path.GetFullPath(SetInstallDir.Trim());
            mgr.Settings.CatalogSource = catalog;
            mgr.Settings.MaxDownloadKBps = limit;
            mgr.Settings.SharePlaying = SetSharePlaying;
            if (!SetSharePlaying) _ = accounts.SetPlayingAsync(null);
            mgr.Settings.Save();
            LoadSettingsFields();
            SettingsMessage = "Gespeichert.";
            _ = ReloadCatalogAsync();
        }
        catch (Exception e)
        {
            SettingsMessage = e.Message;
        }
    }

    async void BrowseInstallDir()
    {
        if (await UiFolders.PickFolderAsync("Installationsordner wählen") is { } d) SetInstallDir = d;
    }

    async void BrowseCatalog()
    {
        if (await Ui.PickFileAsync("Katalog wählen", "Katalog", "*.json") is { } f) SetCatalog = f;
    }

    /// <summary>Bibliothek: Spiele in der Sammlung, nach Titel, gefiltert nach der Suche.</summary>
    void RefreshLibraryView()
    {
        var q = SearchText.Trim();
        var list = Games.Where(g => g.InLibrary && (q.Length == 0 || g.Title.Contains(q, StringComparison.OrdinalIgnoreCase)))
            .OrderBy(g => g.Title, StringComparer.CurrentCultureIgnoreCase).ToList();
        if (list.SequenceEqual(LibraryView)) return;
        var keep = Selected;
        LibraryView.Clear();
        foreach (var g in list) LibraryView.Add(g);
        if (keep != null && list.Contains(keep) && Selected != keep) Selected = keep;
    }
}

using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using Nexus.Core;

namespace Nexus.App;

public sealed record LogLine(string Text, Brush Brush);

public sealed class MainViewModel : ObservableObject
{
    static readonly Brush TermBrush = Brush(0x7F, 0xD9, 0xA8);
    static readonly Brush ErrBrush = Brush(0xFF, 0x54, 0x70);
    static readonly Brush WarnBrush = Brush(0xFF, 0xC2, 0x4B);
    static readonly Brush MutedBrush = Brush(0x6E, 0x80, 0x91);
    static readonly Brush AccentBrush = Brush(0x39, 0xF5, 0x9A);

    readonly GameManager mgr = new(Settings.Load());
    readonly Dictionary<string, Process> running = [];
    CancellationTokenSource? cts;
    Action? confirmAction;

    public ObservableCollection<GameViewModel> Games { get; } = [];
    public ICollectionView GamesView { get; }
    public ObservableCollection<LogLine> LogLines { get; } = [];

    public ICommand PrimaryCommand { get; }
    public ICommand PlayCommand { get; }
    public ICommand OpenFolderCommand { get; }
    public ICommand UninstallCommand { get; }
    public ICommand CancelCommand { get; }
    public ICommand ToggleExtraCommand { get; }
    public ICommand ReloadCommand { get; }
    public ICommand SaveSettingsCommand { get; }
    public ICommand BrowseInstallDirCommand { get; }
    public ICommand BrowseCatalogCommand { get; }
    public ICommand ShowSettingsCommand { get; }
    public ICommand ConfirmYesCommand { get; }
    public ICommand ConfirmNoCommand { get; }
    public ICommand DismissErrorCommand { get; }

    public MainViewModel()
    {
        GamesView = CollectionViewSource.GetDefaultView(Games);
        GamesView.SortDescriptions.Add(new SortDescription(nameof(GameViewModel.Title), ListSortDirection.Ascending));
        GamesView.Filter = o => o is GameViewModel g && (string.IsNullOrWhiteSpace(SearchText)
            || g.Title.Contains(SearchText.Trim(), StringComparison.OrdinalIgnoreCase) || g.Id.Contains(SearchText.Trim(), StringComparison.OrdinalIgnoreCase));

        bool Idle() => !IsBusy && Selected != null;
        PrimaryCommand = new RelayCommand(() => _ = PrimaryAsync(), () => Idle() && !Selected!.IsRunning && (Selected.Entry != null || Selected.IsInstalled));
        PlayCommand = new RelayCommand(() => Play(Selected!), () => Selected is { CanPlay: true });
        OpenFolderCommand = new RelayCommand(OpenFolder, () => Selected is { IsInstalled: true });
        UninstallCommand = new RelayCommand(AskUninstall, () => Idle() && Selected!.IsInstalled && !Selected.IsRunning);
        CancelCommand = new RelayCommand(() => cts?.Cancel(), () => IsBusy);
        ToggleExtraCommand = new RelayCommand(p => _ = ToggleExtraAsync((ExtraViewModel)p!), _ => Idle() && !Selected!.IsRunning);
        ReloadCommand = new RelayCommand(() => _ = ReloadCatalogAsync(), () => !IsBusy);
        SaveSettingsCommand = new RelayCommand(SaveSettings, () => !IsBusy);
        BrowseInstallDirCommand = new RelayCommand(BrowseInstallDir);
        BrowseCatalogCommand = new RelayCommand(BrowseCatalog);
        ShowSettingsCommand = new RelayCommand(() => IsSettings = true);
        ConfirmYesCommand = new RelayCommand(() => { ConfirmVisible = false; confirmAction?.Invoke(); });
        ConfirmNoCommand = new RelayCommand(() => ConfirmVisible = false);
        DismissErrorCommand = new RelayCommand(() => ErrorText = "");

        LoadSettingsFields();
        AddLog($"nexus {AppInfo.Version} // daten: {Settings.DataDir}", MutedBrush);
    }

    public Task InitAsync() => ReloadCatalogAsync();

    // ---------------------------------------------------------------- Zustand

    GameViewModel? selected;
    public GameViewModel? Selected
    {
        get => selected;
        set { if (Set(ref selected, value)) Raise(nameof(HasSelection)); }
    }
    public bool HasSelection => Selected != null;

    string searchText = "";
    public string SearchText
    {
        get => searchText;
        set { if (Set(ref searchText, value)) { GamesView.Refresh(); Raise(nameof(SearchEmpty)); } }
    }
    public bool SearchEmpty => SearchText.Length == 0;

    bool isSettings;
    public bool IsSettings
    {
        get => isSettings;
        set { if (Set(ref isSettings, value)) { Raise(nameof(IsLibrary)); if (value) LoadSettingsFields(); } }
    }
    public bool IsLibrary
    {
        get => !isSettings;
        set { if (value) IsSettings = false; }
    }

    bool isBusy;
    public bool IsBusy
    {
        get => isBusy;
        private set { if (Set(ref isBusy, value)) { CommandManager.InvalidateRequerySuggested(); UpdateStatus(); } }
    }

    string libraryHeader = "", catalogInfo = "", emptyText = "", statusLeft = "", statusRight = "", errorText = "";
    public string LibraryHeader { get => libraryHeader; private set => Set(ref libraryHeader, value); }
    public string CatalogInfo { get => catalogInfo; private set => Set(ref catalogInfo, value); }
    public string EmptyText { get => emptyText; private set => Set(ref emptyText, value); }
    public string StatusLeft { get => statusLeft; private set => Set(ref statusLeft, value); }
    public string StatusRight { get => statusRight; private set => Set(ref statusRight, value); }
    public string ErrorText
    {
        get => errorText;
        private set { if (Set(ref errorText, value)) Raise(nameof(HasError)); }
    }
    public bool HasError => ErrorText.Length > 0;
    Brush statusRightBrush = AccentBrush;
    public Brush StatusRightBrush { get => statusRightBrush; private set => Set(ref statusRightBrush, value); }

    double progressPercent;
    string progressTitle = "", progressStats = "";
    public double ProgressPercent { get => progressPercent; private set => Set(ref progressPercent, value); }
    public string ProgressTitle { get => progressTitle; private set => Set(ref progressTitle, value); }
    public string ProgressStats { get => progressStats; private set => Set(ref progressStats, value); }

    bool confirmVisible;
    string confirmTitle = "", confirmText = "", confirmYesText = "";
    public bool ConfirmVisible { get => confirmVisible; private set => Set(ref confirmVisible, value); }
    public string ConfirmTitle { get => confirmTitle; private set => Set(ref confirmTitle, value); }
    public string ConfirmText { get => confirmText; private set => Set(ref confirmText, value); }
    public string ConfirmYesText { get => confirmYesText; private set => Set(ref confirmYesText, value); }

    // Einstellungen (Eingabefelder)
    string setInstallDir = "", setCatalog = "", setLimit = "0", settingsMessage = "";
    public string SetInstallDir { get => setInstallDir; set => Set(ref setInstallDir, value); }
    public string SetCatalog { get => setCatalog; set => Set(ref setCatalog, value); }
    public string SetLimit { get => setLimit; set => Set(ref setLimit, value); }
    public string SettingsMessage { get => settingsMessage; private set => Set(ref settingsMessage, value); }
    public string DataDirText => Settings.DataDir;
    public string VersionText => $"Nexus {AppInfo.Version}";

    // ---------------------------------------------------------------- Katalog und Liste

    async Task ReloadCatalogAsync()
    {
        ErrorText = "";
        try
        {
            AddLog($"lade katalog {mgr.Settings.CatalogSource}");
            var cat = await Task.Run(() => mgr.LoadCatalogAsync());
            if (cat.Offline) AddLog("katalog nicht erreichbar, zeige zwischengespeicherte version", WarnBrush);
            else AddLog($"katalog ok: {cat.Name} ({cat.Games.Count} spiele)");
        }
        catch (Exception e)
        {
            AddLog(e.Message, ErrBrush);
            EmptyText = e.Message;
        }
        Rebuild();
    }

    void Rebuild()
    {
        mgr.ReloadState();
        var id = Selected?.Id;
        Games.Clear();
        var entries = mgr.Catalog?.Games ?? [];
        foreach (var g in entries)
        {
            var vm = new GameViewModel(g, mgr, running.ContainsKey(g.Id));
            foreach (var x in vm.Extras) x.SelectionChanged = vm.RefreshSize;
            Games.Add(vm);
        }
        foreach (var i in mgr.State.Games.Where(i => i.IsPresent && entries.All(e => e.Id != i.Id)))
            Games.Add(new GameViewModel(i, running.ContainsKey(i.Id)));

        Selected = Games.FirstOrDefault(g => g.Id == id) ?? GamesView.Cast<GameViewModel>().FirstOrDefault();
        int inst = Games.Count(g => g.IsInstalled);
        LibraryHeader = $"BIBLIOTHEK  [{Games.Count}]  ·  {inst} installiert";
        if (Games.Count == 0 && mgr.Catalog != null) EmptyText = "Der Katalog ist leer.";
        CatalogInfo = mgr.Catalog == null ? "katalog: --" : $"{mgr.Catalog.Name.ToLowerInvariant()}{(mgr.Catalog.Offline ? " (offline)" : "")}  ·  {Games.Count} spiele";
        UpdateStatus();
        CommandManager.InvalidateRequerySuggested();
    }

    /// <summary>Beim Zurückkehren ins Fenster: hat die Kommandozeile inzwischen etwas geändert?</summary>
    public void RefreshIfChanged()
    {
        if (!IsBusy && mgr.StateChangedOnDisk()) Rebuild();
    }

    void UpdateStatus()
    {
        StatusLeft = $"nexus {AppInfo.Version}  │  ordner: {mgr.Settings.InstallDir}  │  limit: {(mgr.Settings.MaxDownloadKBps > 0 ? $"{mgr.Settings.MaxDownloadKBps} KB/s" : "aus")}";
        if (!IsBusy)
        {
            StatusRight = running.Count > 0 ? $"● {running.Count} spiel läuft" : "● bereit";
            StatusRightBrush = AccentBrush;
        }
    }

    // ---------------------------------------------------------------- Aktionen

    async Task PrimaryAsync()
    {
        var g = Selected;
        if (g == null || IsBusy) return;
        switch (g.Status)
        {
            case GameStatus.NotInstalled:
                await RunAsync($"INSTALLATION // {g.Title}", (r, ct) => mgr.InstallAsync(g.Entry!, g.SelectedExtraIds(), r, ct));
                break;
            case GameStatus.UpdateAvailable:
                await RunAsync($"UPDATE // {g.Title}", (r, ct) => mgr.UpdateAsync(g.Entry!, r, ct));
                break;
            default:
                Play(g);
                break;
        }
    }

    async Task ToggleExtraAsync(ExtraViewModel x)
    {
        var g = Selected;
        if (g?.Entry == null || IsBusy) return;
        if (x.IsInstalled)
            await RunAsync($"ENTFERNEN // {x.Title}", (r, _) => mgr.RemoveExtraAsync(g.Id, x.Extra.Id, r));
        else
            await RunAsync($"DOWNLOAD // {x.Title}", (r, ct) => mgr.InstallAsync(g.Entry, [x.Extra.Id], r, ct));
    }

    void AskUninstall()
    {
        var g = Selected;
        if (g?.Installed == null) return;
        ConfirmTitle = $"{g.Title} deinstallieren?";
        ConfirmText = $"Der Ordner {g.Installed.Path} wird mit allen Dateien gelöscht, auch mit Extras wie Sprachmodellen. Spielstände ausserhalb dieses Ordners bleiben.";
        ConfirmYesText = "DEINSTALLIEREN";
        confirmAction = () => _ = RunAsync($"DEINSTALLATION // {g.Title}", (r, _) => mgr.UninstallAsync(g.Id, r));
        ConfirmVisible = true;
    }

    async Task RunAsync(string title, Func<IReporter, CancellationToken, Task> op)
    {
        ErrorText = "";
        IsBusy = true;
        ProgressTitle = title;
        ProgressPercent = 0;
        ProgressStats = "starte ...";
        StatusRight = "● arbeitet";
        StatusRightBrush = WarnBrush;
        cts = new CancellationTokenSource();
        var reporter = new UiReporter(this);
        try
        {
            await Task.Run(() => op(reporter, cts.Token));
            AddLog("fertig.", AccentBrush);
        }
        catch (OperationCanceledException)
        {
            AddLog("abgebrochen. Nochmals starten setzt den Download fort.", WarnBrush);
        }
        catch (Exception e)
        {
            ErrorText = e.Message;
            AddLog("FEHLER: " + e.Message, ErrBrush);
        }
        finally
        {
            cts.Dispose();
            cts = null;
            IsBusy = false;
            Rebuild();
        }
    }

    void Play(GameViewModel g)
    {
        try
        {
            var p = mgr.Launch(g.Id);
            AddLog($"starte {g.Title} (pid {p.Id})", AccentBrush);
            running[g.Id] = p;
            p.EnableRaisingEvents = true;
            p.Exited += (_, _) => Application.Current.Dispatcher.BeginInvoke(() =>
            {
                running.Remove(g.Id);
                AddLog($"{g.Title} beendet", MutedBrush);
                Rebuild();
            });
            Rebuild();
        }
        catch (Exception e)
        {
            ErrorText = e.Message;
            AddLog("FEHLER: " + e.Message, ErrBrush);
        }
    }

    void OpenFolder()
    {
        if (Selected?.Installed is { } i && Directory.Exists(i.Path))
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{i.Path}\"") { UseShellExecute = true });
    }

    // ---------------------------------------------------------------- Einstellungen

    void LoadSettingsFields()
    {
        SetInstallDir = mgr.Settings.InstallDir;
        SetCatalog = mgr.Settings.CatalogSource;
        SetLimit = mgr.Settings.MaxDownloadKBps.ToString();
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
            mgr.Settings.Save();
            LoadSettingsFields();
            SettingsMessage = "gespeichert ✓";
            AddLog("einstellungen gespeichert");
            _ = ReloadCatalogAsync();
        }
        catch (Exception e)
        {
            SettingsMessage = e.Message;
        }
    }

    void BrowseInstallDir()
    {
        var dlg = new Microsoft.Win32.OpenFolderDialog { Title = "Installationsordner wählen", InitialDirectory = Directory.Exists(SetInstallDir) ? SetInstallDir : "" };
        if (dlg.ShowDialog() == true) SetInstallDir = dlg.FolderName;
    }

    void BrowseCatalog()
    {
        var dlg = new Microsoft.Win32.OpenFileDialog { Title = "Katalog wählen", Filter = "Katalog (*.json)|*.json|Alle Dateien|*.*" };
        if (dlg.ShowDialog() == true) SetCatalog = dlg.FileName;
    }

    // ---------------------------------------------------------------- Rückmeldungen

    internal void AddLog(string text, Brush? brush = null)
    {
        LogLines.Add(new LogLine($"[{DateTime.Now:HH:mm:ss}] {text}", brush ?? TermBrush));
        while (LogLines.Count > 300) LogLines.RemoveAt(0);
    }

    internal void SetProgress(TransferStatus s)
    {
        int pct = (int)(s.Fraction * 100);
        ProgressPercent = s.Fraction * 100;
        ProgressTitle = $"{s.Phase.ToUpperInvariant()} // {s.Label}  {pct}%";
        var stats = $"{Format.Size(s.Done)} / {Format.Size(s.Total)}";
        if (s.BytesPerSecond > 0) stats += $"   ·   {Format.Speed(s.BytesPerSecond)}";
        if (s.Eta is { } eta) stats += $"   ·   noch {Format.Eta(eta)}";
        ProgressStats = stats;
        StatusRight = $"● {s.Phase.ToLowerInvariant()} {pct}%";
    }

    sealed class UiReporter(MainViewModel vm) : IReporter
    {
        public void Log(string message) => Application.Current.Dispatcher.BeginInvoke(() => vm.AddLog(message));
        public void Transfer(TransferStatus status) => Application.Current.Dispatcher.BeginInvoke(() => vm.SetProgress(status));
    }

    static Brush Brush(byte r, byte g, byte b)
    {
        var br = new SolidColorBrush(Color.FromRgb(r, g, b));
        br.Freeze();
        return br;
    }
}

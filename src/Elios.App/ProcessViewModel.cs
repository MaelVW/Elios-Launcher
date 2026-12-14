using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Input;
using Elios.Core;

namespace Elios.App;

public enum ProcessKind { Install, Update, Uninstall, ExtraInstall, ExtraRemove }
public enum ProcessStage { Prepare, Running, Done, Failed }

public sealed class StepViewModel(string name, string numeral, bool first, bool last) : ObservableObject
{
    int state;
    public string Name { get; } = name;
    public string Numeral { get; } = numeral;
    public bool HasLeft { get; } = !first;
    public bool HasRight { get; } = !last;
    public bool IsActive => state == 1;
    public bool IsDone => state == 2;
    public bool IsPending => state == 0;
    public bool LeftLit => state > 0;
    public bool RightLit => state == 2;

    public void Set(int s)
    {
        if (state == s) return;
        state = s;
        foreach (var p in new[] { nameof(IsActive), nameof(IsDone), nameof(IsPending), nameof(LeftLit), nameof(RightLit) }) Raise(p);
    }
}

/// <summary>
/// Ein Ablauf (Installieren, Aktualisieren, Entfernen …) als Dialog mit Stufen:
/// vorbereiten und bestätigen, laufen lassen (auch im Hintergrund), abschliessen.
/// </summary>
public sealed class ProcessViewModel : ObservableObject
{
    readonly GameManager mgr;
    readonly MainViewModel main;
    CancellationTokenSource? cts;
    Func<IReporter, CancellationToken, Task>? op;

    public ProcessKind Kind { get; }
    public GameViewModel Game { get; }
    public ExtraViewModel? Extra { get; }
    public ObservableCollection<StepViewModel> Steps { get; } = [];
    public ObservableCollection<string> LogLines { get; } = [];

    public ICommand StartCommand { get; }
    public ICommand CancelCommand { get; }
    public ICommand HideCommand { get; }
    public ICommand CloseCommand { get; }
    public ICommand PlayCommand { get; }
    public ICommand RetryCommand { get; }

    public ProcessViewModel(MainViewModel main, GameManager mgr, ProcessKind kind, GameViewModel game, ExtraViewModel? extra = null, bool fromShop = false)
    {
        this.main = main;
        this.mgr = mgr;
        Kind = kind;
        Game = game;
        Extra = extra;
        var names = IsRemoval
            ? new[] { "Bestätigen", "Entfernen", "Vollendet" }
            : new[] { "Vorbereiten", "Herunterladen", "Prüfen", "Entpacken", "Vollendet" };
        string[] numerals = ["I", "II", "III", "IV", "V"];
        for (int i = 0; i < names.Length; i++) Steps.Add(new StepViewModel(names[i], numerals[i], i == 0, i == names.Length - 1));
        Steps[0].Set(1);

        Title = kind switch
        {
            ProcessKind.Install => fromShop ? "In die Sammlung geholt" : "Installation",
            ProcessKind.Update => "Aktualisierung",
            ProcessKind.Uninstall => "Deinstallation",
            ProcessKind.ExtraInstall => "Zusatz laden",
            _ => "Zusatz entfernen",
        };
        Subtitle = extra == null ? game.Title : $"{game.Title}  ·  {extra.Title}";
        Intro = kind switch
        {
            ProcessKind.Install when fromShop => $"{game.Title} gehört jetzt zu deiner Sammlung. Möchtest du es gleich installieren? Wähle, was mitkommen soll.",
            ProcessKind.Install => "Wähle, was mitkommen soll. Elios lädt alles, prüft jede Datei und richtet das Spiel ein.",
            ProcessKind.Update => $"Eine neue Version ist da. Die alte bleibt erhalten, bis die neue vollständig geladen und geprüft ist.{(game.HasNotes ? "\n\nNeu: " + game.Notes : "")}",
            ProcessKind.Uninstall => $"Der Ordner von {game.Title} wird mit allen Dateien gelöscht, auch mit Zusätzen wie Sprachmodellen. Spielstände ausserhalb dieses Ordners bleiben, die Sammlung behält das Spiel.",
            ProcessKind.ExtraInstall => extra!.Description,
            _ => $"{extra!.Title} wird aus dem Spielordner entfernt. Du kannst es später jederzeit wieder laden.",
        };
        StartText = kind switch
        {
            ProcessKind.Install => "INSTALLIEREN",
            ProcessKind.Update => "AKTUALISIEREN",
            ProcessKind.Uninstall => "DEINSTALLIEREN",
            ProcessKind.ExtraInstall => "LADEN",
            _ => "ENTFERNEN",
        };
        LaterText = fromShop ? "SPÄTER" : "ABBRECHEN";
        if (ShowExtras) foreach (var x in game.Extras) x.SelectionChanged = () => Raise(nameof(Summary));

        StartCommand = new RelayCommand(() => _ = StartAsync(), () => Stage == ProcessStage.Prepare);
        CancelCommand = new RelayCommand(Cancel);
        HideCommand = new RelayCommand(() => IsOpen = false);
        CloseCommand = new RelayCommand(Close);
        PlayCommand = new RelayCommand(() => { Close(); main.PlayById(Game.Id); });
        RetryCommand = new RelayCommand(() => _ = RunAsync(), () => op != null && Stage == ProcessStage.Failed);
    }

    // ---------------------------------------------------------------- Anzeige

    public string Title { get; }
    public string Subtitle { get; }
    public string Intro { get; }
    public string StartText { get; }
    public string LaterText { get; }
    public bool IsRemoval => Kind is ProcessKind.Uninstall or ProcessKind.ExtraRemove;
    public bool ShowExtras => Kind == ProcessKind.Install && Game.HasExtras;
    public bool ShowShortcut => Kind == ProcessKind.Install;

    bool createShortcut = true;
    public bool CreateShortcut { get => createShortcut; set => Set(ref createShortcut, value); }

    ProcessStage stage;
    public ProcessStage Stage
    {
        get => stage;
        private set
        {
            if (!Set(ref stage, value)) return;
            foreach (var p in new[] { nameof(IsPrepare), nameof(IsRunning), nameof(IsDone), nameof(IsFailed), nameof(BarText), nameof(ShowBar) }) Raise(p);
            CommandManager.InvalidateRequerySuggested();
        }
    }
    public bool IsPrepare => Stage == ProcessStage.Prepare;
    public bool IsRunning => Stage == ProcessStage.Running;
    public bool IsDone => Stage == ProcessStage.Done;
    public bool IsFailed => Stage == ProcessStage.Failed;

    bool isOpen = true;
    public bool IsOpen
    {
        get => isOpen;
        set { if (Set(ref isOpen, value)) Raise(nameof(ShowBar)); }
    }
    /// <summary>Leiste unten: Ablauf läuft im Hintergrund oder hat ein Ergebnis, das noch niemand angeschaut hat.</summary>
    public bool ShowBar => !IsOpen && !IsPrepare;

    double percent;
    string phaseText = "", itemText = "", statsText = "", doneText = "", errorText = "";
    public double Percent { get => percent; private set { if (Set(ref percent, value)) Raise(nameof(BarText)); } }
    public string PhaseText { get => phaseText; private set => Set(ref phaseText, value); }
    public string ItemText { get => itemText; private set => Set(ref itemText, value); }
    public string StatsText { get => statsText; private set => Set(ref statsText, value); }
    public string DoneText { get => doneText; private set => Set(ref doneText, value); }
    public string ErrorText { get => errorText; private set => Set(ref errorText, value); }
    public bool CanPlayAfter => IsDone && !IsRemoval && mgr.Installed(Game.Id) != null;

    public string BarText => Stage switch
    {
        ProcessStage.Running => $"{Title}  ·  {Subtitle}  ·  {(int)Percent} %",
        ProcessStage.Done => $"{Title} vollendet  ·  {Subtitle}",
        ProcessStage.Failed => $"{Title} unterbrochen  ·  {Subtitle}",
        _ => "",
    };

    public IReadOnlyList<KeyValuePair<string, string>> Summary
    {
        get
        {
            var list = new List<KeyValuePair<string, string>>();
            var e = Game.Entry;
            switch (Kind)
            {
                case ProcessKind.Install when e != null:
                {
                    var extras = Game.Extras.Where(x => x.IsSelected).Select(x => x.Extra.Package).ToList();
                    var dir = Path.Combine(mgr.Settings.InstallDir, Game.Id);
                    list.Add(new("Ziel", dir));
                    list.Add(new("Download", Format.Size(e.Package.Size + extras.Sum(p => p.Size))));
                    list.Add(new("Platz nötig", Format.Size(e.Package.DiskNeed + extras.Sum(p => p.DiskNeed))));
                    list.Add(new("Frei", FreeSpace(mgr.Settings.InstallDir)));
                    break;
                }
                case ProcessKind.Update when e != null:
                    list.Add(new("Version", Game.VersionText));
                    list.Add(new("Download", Format.Size((Game.Installed?.Version != e.Version ? e.Package.Size : 0)
                        + Game.Extras.Where(x => x.IsInstalled && x.Meta.Contains("Update")).Sum(x => x.Extra.Package.Size))));
                    break;
                case ProcessKind.ExtraInstall when Extra != null:
                    list.Add(new("Grösse", Format.Size(Extra.Extra.Package.Size)));
                    list.Add(new("Frei", FreeSpace(Game.Installed?.Path ?? mgr.Settings.InstallDir)));
                    break;
                default:
                    if (Game.Installed != null) list.Add(new("Ordner", Game.Installed.Path));
                    list.Add(new("Grösse", Extra != null ? Format.Size(Extra.Extra.Package.Size) : Game.SizeText));
                    break;
            }
            return list;
        }
    }

    static string FreeSpace(string dir)
    {
        try { return Format.Size(new DriveInfo(Path.GetPathRoot(Path.GetFullPath(dir))!).AvailableFreeSpace); }
        catch { return "?"; }
    }

    // ---------------------------------------------------------------- Ablauf

    async Task StartAsync()
    {
        var g = Game;
        var extraIds = g.SelectedExtraIds().ToList();
        op = Kind switch
        {
            ProcessKind.Install => (r, ct) => mgr.InstallAsync(g.Entry!, extraIds, r, ct),
            ProcessKind.Update => (r, ct) => mgr.UpdateAsync(g.Entry!, r, ct),
            ProcessKind.Uninstall => (r, _) => mgr.UninstallAsync(g.Id, r),
            ProcessKind.ExtraInstall => (r, ct) => mgr.InstallAsync(g.Entry!, [Extra!.Extra.Id], r, ct),
            _ => (r, _) => mgr.RemoveExtraAsync(g.Id, Extra!.Extra.Id, r),
        };
        await RunAsync();
    }

    async Task RunAsync()
    {
        if (op == null) return;
        ErrorText = "";
        Percent = 0;
        PhaseText = IsRemoval ? "Entfernen" : "Verbinden";
        ItemText = Subtitle;
        StatsText = "";
        SetStep(1);
        Stage = ProcessStage.Running;
        cts = new CancellationTokenSource();
        try
        {
            await Task.Run(() => op(new Reporter(this), cts.Token));
            if (Kind == ProcessKind.Install && CreateShortcut && mgr.Installed(Game.Id) is { Shortcut: null })
            {
                try { mgr.CreateDesktopShortcut(Game.Id); Log("Verknüpfung auf dem Desktop angelegt"); }
                catch (Exception e) { Log("Verknüpfung nicht möglich: " + e.Message); }
            }
            Percent = 100;
            SetStep(Steps.Count - 1);
            Steps[^1].Set(2);
            DoneText = Kind switch
            {
                ProcessKind.Install => $"{Game.Title} ist bereit. Möge es dir gute Stunden schenken.",
                ProcessKind.Update => $"{Game.Title} ist auf dem neuesten Stand.",
                ProcessKind.Uninstall => $"{Game.Title} wurde entfernt. Es bleibt in deiner Sammlung und lässt sich jederzeit wieder installieren.",
                ProcessKind.ExtraInstall => $"{Extra!.Title} ist geladen.",
                _ => $"{Extra!.Title} wurde entfernt.",
            };
            Stage = ProcessStage.Done;
        }
        catch (OperationCanceledException)
        {
            ErrorText = "Abgebrochen. Ein neuer Versuch setzt den Download dort fort, wo er stehen blieb.";
            Stage = ProcessStage.Failed;
        }
        catch (Exception e)
        {
            ErrorText = e.Message;
            Stage = ProcessStage.Failed;
        }
        finally
        {
            cts.Dispose();
            cts = null;
            main.AfterProcess();
            Raise(nameof(CanPlayAfter));
        }
    }

    void Cancel()
    {
        if (Stage == ProcessStage.Running) cts?.Cancel();
        else Close();
    }

    void Close()
    {
        if (Stage == ProcessStage.Running) { IsOpen = false; return; }
        IsOpen = false;
        main.CloseProcess(this);
    }

    void SetStep(int index)
    {
        for (int i = 0; i < Steps.Count; i++) Steps[i].Set(i < index ? 2 : i == index ? 1 : 0);
    }

    void Log(string message)
    {
        LogLines.Add(message);
        while (LogLines.Count > 4) LogLines.RemoveAt(0);
    }

    void OnTransfer(TransferStatus s)
    {
        SetStep(s.Phase switch { "Download" => 1, "Prüfen" => 2, "Entpacken" or "Installieren" => 3, _ => 1 });
        PhaseText = s.Phase switch { "Download" => "Herunterladen", "Prüfen" => "Prüfen", "Entpacken" => "Entpacken", "Installieren" => "Der Installer läuft", _ => s.Phase };
        ItemText = s.Label;
        Percent = s.Fraction * 100;
        var stats = $"{Format.Size(s.Done)} von {Format.Size(s.Total)}";
        if (s.BytesPerSecond > 0) stats += $"   ·   {Format.Speed(s.BytesPerSecond)}";
        if (s.Eta is { } eta) stats += $"   ·   noch {Format.Eta(eta)}";
        StatsText = stats;
    }

    sealed class Reporter(ProcessViewModel vm) : IReporter
    {
        public void Log(string message) => Application.Current.Dispatcher.BeginInvoke(() => vm.Log(message));
        public void Transfer(TransferStatus status) => Application.Current.Dispatcher.BeginInvoke(() => vm.OnTransfer(status));
    }
}

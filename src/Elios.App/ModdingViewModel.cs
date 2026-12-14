using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows.Input;
using Elios.Core;

namespace Elios.App;

public sealed class ModRow(ModInfo mod) : ObservableObject
{
    public ModInfo Mod { get; } = mod;
    public string Meta => string.Join("  ·  ", new[] { Mod.Version.Length > 0 ? "Version " + Mod.Version : "", Mod.Author.Length > 0 ? "von " + Mod.Author : "", Mod.Enabled ? "aktiv" : "ausgeschaltet" }.Where(s => s.Length > 0));
    public string ToggleText => Mod.Enabled ? "AUSSCHALTEN" : "EINSCHALTEN";
    bool confirm;
    public bool Confirm { get => confirm; set { if (Set(ref confirm, value)) Raise(nameof(RemoveText)); } }
    public string RemoveText => Confirm ? "WIRKLICH?" : "ENTFERNEN";
}

/// <summary>Modding: Mods installierter Spiele verwalten, neue Mods anlegen.</summary>
public sealed class ModdingViewModel : ObservableObject
{
    readonly Func<IEnumerable<GameViewModel>> games;
    readonly Func<string> author;

    public ObservableCollection<GameViewModel> Games { get; } = [];
    public ObservableCollection<ModRow> ModList { get; } = [];
    public ICommand InstallZipCommand { get; }
    public ICommand CreateCommand { get; }
    public ICommand OpenFolderCommand { get; }
    public ICommand DocsCommand { get; }
    public ICommand ToggleCommand { get; }
    public ICommand RemoveCommand { get; }

    public ModdingViewModel(Func<IEnumerable<GameViewModel>> games, Func<string> author)
    {
        this.games = games;
        this.author = author;
        InstallZipCommand = new RelayCommand(InstallZip, () => Selected != null);
        CreateCommand = new RelayCommand(() => Do(() =>
        {
            var dir = Mods.CreateTemplate(Selected!.Installed!, Selected.Entry!.Modding!, NewName, author());
            NewName = "";
            Open(dir);
            return $"Neues Mod angelegt. Die Anleitung liegt im Ordner (LIESMICH.txt).";
        }), () => Selected != null && NewName.Trim().Length > 1);
        OpenFolderCommand = new RelayCommand(() =>
        {
            var dir = Mods.ActiveDir(Selected!.Installed!, Selected.Entry!.Modding!);
            Directory.CreateDirectory(dir);
            Open(dir);
        }, () => Selected != null);
        DocsCommand = new RelayCommand(() => Open(Selected!.Entry!.Modding!.Docs!), () => Selected?.Entry?.Modding?.Docs != null);
        ToggleCommand = new RelayCommand(p => Do(() =>
        {
            var row = (ModRow)p!;
            Mods.SetEnabled(Selected!.Installed!, Selected.Entry!.Modding!, row.Mod.Folder, !row.Mod.Enabled);
            return $"{row.Mod.Name} ist jetzt {(row.Mod.Enabled ? "ausgeschaltet" : "aktiv")}.";
        }));
        RemoveCommand = new RelayCommand(p =>
        {
            var row = (ModRow)p!;
            if (!row.Confirm) { row.Confirm = true; return; }
            Do(() => { Mods.Remove(Selected!.Installed!, Selected.Entry!.Modding!, row.Mod.Folder); return $"{row.Mod.Name} entfernt."; });
        });
    }

    GameViewModel? selected;
    public GameViewModel? Selected { get => selected; set { if (Set(ref selected, value)) { Raise(nameof(HasGame)); Refresh(); } } }
    public bool HasGame => Selected != null;
    public bool NoGames => Games.Count == 0;
    public bool NoMods => HasGame && ModList.Count == 0;
    public string FolderText => Selected?.Installed is { } i && Selected.Entry?.Modding is { } m ? Mods.ActiveDir(i, m) : "";

    string newName = "", message = "";
    public string NewName { get => newName; set { if (Set(ref newName, value)) CommandManager.InvalidateRequerySuggested(); } }
    public string Message { get => message; private set { if (Set(ref message, value)) Raise(nameof(HasMessage)); } }
    public bool HasMessage => Message.Length > 0;

    /// <summary>Installierte Spiele mit Mod-Unterstützung neu einlesen.</summary>
    public void SetGames()
    {
        var keep = Selected?.Id;
        Games.Clear();
        foreach (var g in games().Where(g => g.IsInstalled && g.Entry?.Modding != null).OrderBy(g => g.Title)) Games.Add(g);
        selected = Games.FirstOrDefault(g => g.Id == keep) ?? Games.FirstOrDefault();
        Raise(nameof(Selected)); Raise(nameof(HasGame)); Raise(nameof(NoGames));
        Refresh();
    }

    void Refresh()
    {
        ModList.Clear();
        if (Selected?.Installed is { } inst && Selected.Entry?.Modding is { } m)
            foreach (var mod in Mods.List(inst, m)) ModList.Add(new ModRow(mod));
        Raise(nameof(NoMods)); Raise(nameof(FolderText));
    }

    void InstallZip()
    {
        var dlg = new Microsoft.Win32.OpenFileDialog { Title = "Mod (zip) wählen", Filter = "Mod-Pakete (*.zip)|*.zip" };
        if (dlg.ShowDialog() != true) return;
        Do(() => $"Mod «{Mods.InstallZip(Selected!.Installed!, Selected.Entry!.Modding!, dlg.FileName, new NullReporter())}» installiert und aktiv.");
    }

    void Do(Func<string> action)
    {
        try { Message = action(); }
        catch (Exception e) { Message = e.Message; }
        Refresh();
    }

    static void Open(string target) => Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
}

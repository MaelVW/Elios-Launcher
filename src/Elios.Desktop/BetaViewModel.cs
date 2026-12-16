using System.Windows.Input;
using Elios.Core;

namespace Elios.App;

/// <summary>Beta-Test: Anmeldeformular für das gewählte Spiel (nur mit Konto).</summary>
public sealed class BetaViewModel : ObservableObject
{
    readonly AccountClient client;
    readonly Action showAccount;
    List<BetaSignup> mine = [];
    GameViewModel? game;

    public BetaViewModel(AccountClient client, Action showAccount)
    {
        this.client = client;
        this.showAccount = showAccount;
        OpenFormCommand = new RelayCommand(() => FormOpen = true, () => client.SignedIn && !Joined && !Busy);
        CancelCommand = new RelayCommand(() => { FormOpen = false; Message = ""; });
        SubmitCommand = new RelayCommand(Submit, () => FormOpen && Consent && !Busy && game?.Id != null);
        LeaveCommand = new RelayCommand(Leave, () => Joined && !Busy);
        AccountCommand = new RelayCommand(showAccount);
    }

    public ICommand OpenFormCommand { get; }
    public ICommand CancelCommand { get; }
    public ICommand SubmitCommand { get; }
    public ICommand LeaveCommand { get; }
    public ICommand AccountCommand { get; }

    public static string PlatformId => OperatingSystem.IsMacOS() ? "macos" : "windows";
    public static string PlatformName => OperatingSystem.IsMacOS() ? "macOS" : "Windows";

    public bool SignedIn => client.SignedIn;
    BetaSignup? Signup => game == null ? null : mine.FirstOrDefault(b => b.GameId == game.Id);
    public bool Joined => Signup != null;
    public bool CanJoin => SignedIn && !Joined && !FormOpen;
    public string GameTitle => game?.Title ?? "";

    public string StatusText => !SignedIn ? "nur mit Konto" : Signup is { } s
        ? $"angemeldet seit {s.Created:d. M. yyyy}  ·  {(s.Platform == "macos" ? "macOS" : "Windows")}"
        : "Anmeldung offen";

    bool formOpen, consent, busy;
    string hardware = "", note = "", message = "";
    public bool FormOpen { get => formOpen; set { if (Set(ref formOpen, value)) Raise(nameof(CanJoin)); } }
    public bool Consent { get => consent; set => Set(ref consent, value); }
    public bool Busy { get => busy; private set => Set(ref busy, value); }
    public string Hardware { get => hardware; set => Set(ref hardware, value); }
    public string Note { get => note; set => Set(ref note, value); }
    public string Message { get => message; private set { if (Set(ref message, value)) Raise(nameof(HasMessage)); } }
    public bool HasMessage => Message.Length > 0;

    /// <summary>Anderes Spiel gewählt: Formular schliessen, Stand zeigen.</summary>
    public void SetGame(GameViewModel? g)
    {
        if (game?.Id != g?.Id) { FormOpen = false; Message = ""; Consent = false; }
        game = g;
        RaiseAll();
    }

    /// <summary>Eigene Anmeldungen neu laden (nach Anmelden/Abmelden).</summary>
    public async Task ReloadAsync()
    {
        try { mine = await client.GetMyBetaAsync(); }
        catch { mine = []; }
        if (!client.SignedIn) FormOpen = false;
        RaiseAll();
    }

    async void Submit()
    {
        if (game?.Id is not { } id) return;
        Busy = true;
        try
        {
            await client.JoinBetaAsync(id, PlatformId, Hardware, Note);
            mine = await client.GetMyBetaAsync();
            FormOpen = false; Consent = false; Hardware = ""; Note = "";
            Message = $"Du bist für den Beta-Test von {GameTitle} angemeldet. Testversionen erscheinen hier, sobald es welche gibt.";
        }
        catch (Exception e) { Message = e.Message; }
        finally { Busy = false; RaiseAll(); }
    }

    async void Leave()
    {
        if (game?.Id is not { } id) return;
        Busy = true;
        try
        {
            await client.LeaveBetaAsync(id);
            mine = await client.GetMyBetaAsync();
            Message = "Abgemeldet. Du bekommst keine Testversionen mehr.";
        }
        catch (Exception e) { Message = e.Message; }
        finally { Busy = false; RaiseAll(); }
    }

    void RaiseAll()
    {
        foreach (var p in new[] { nameof(SignedIn), nameof(Joined), nameof(CanJoin), nameof(StatusText), nameof(GameTitle) }) Raise(p);
    }
}

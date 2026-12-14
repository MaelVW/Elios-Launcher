using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Elios.Core;

namespace Elios.App;

public sealed record Choice(string? Id, string Title);
public sealed record ThreadRow(ThreadItem T, string Meta);
public sealed record PostRow(PostItem P, string Meta);
public sealed record WorkRow(WorkItem W, string Meta);
public sealed record FriendRow(FriendItem F, string Status, bool CanAccept, bool Waiting);

/// <summary>Gemeinschaft: Diskussionen, Werke der Spieler, Gefährten, Neuigkeiten.</summary>
public sealed class CommunityViewModel : ObservableObject
{
    readonly AccountClient client;
    readonly Func<IEnumerable<GameViewModel>> games;

    public ObservableCollection<Choice> Filters { get; } = [];
    public ObservableCollection<Choice> GameChoices { get; } = [];
    public ObservableCollection<ThreadRow> Threads { get; } = [];
    public ObservableCollection<PostRow> Posts { get; } = [];
    public ObservableCollection<WorkRow> Works { get; } = [];
    public ObservableCollection<FriendRow> Friends { get; } = [];
    public ObservableCollection<PlayerItem> SearchResults { get; } = [];
    public ObservableCollection<NewsItem> News { get; }

    public ICommand RefreshCommand { get; }
    public ICommand NewThreadCommand { get; }
    public ICommand CancelNewThreadCommand { get; }
    public ICommand CreateThreadCommand { get; }
    public ICommand ReplyCommand { get; }
    public ICommand DeleteThreadCommand { get; }
    public ICommand DeletePostCommand { get; }
    public ICommand PickImageCommand { get; }
    public ICommand ShareWorkCommand { get; }
    public ICommand DeleteWorkCommand { get; }
    public ICommand OpenWorkCommand { get; }
    public ICommand SearchCommand { get; }
    public ICommand RequestCommand { get; }
    public ICommand AcceptCommand { get; }
    public ICommand RemoveFriendCommand { get; }

    public CommunityViewModel(AccountClient client, Func<IEnumerable<GameViewModel>> games, ObservableCollection<NewsItem> news)
    {
        this.client = client;
        this.games = games;
        News = news;
        bool Idle() => !Busy;
        RefreshCommand = new RelayCommand(() => _ = LoadAsync(), Idle);
        NewThreadCommand = new RelayCommand(() => { ShowNewThread = true; NewGame = Filter?.Id != null ? GameChoices.FirstOrDefault(c => c.Id == Filter.Id) : GameChoices.FirstOrDefault(); }, () => client.SignedIn);
        CancelNewThreadCommand = new RelayCommand(() => ShowNewThread = false);
        CreateThreadCommand = new RelayCommand(() => Run(async () =>
        {
            await client.CreateThreadAsync(NewGame!.Id!, NewTitle, NewBody);
            NewTitle = NewBody = "";
            ShowNewThread = false;
            await LoadThreadsAsync();
            SelectedThread = Threads.FirstOrDefault();
        }), () => Idle() && NewGame?.Id != null && NewTitle.Trim().Length >= 3 && NewBody.Trim().Length > 0);
        ReplyCommand = new RelayCommand(() => Run(async () =>
        {
            await client.CreatePostAsync(SelectedThread!.T.Id, ReplyText);
            ReplyText = "";
            await LoadPostsAsync();
        }), () => Idle() && SelectedThread != null && ReplyText.Trim().Length > 0);
        DeleteThreadCommand = new RelayCommand(() => Run(async () => { await client.DeleteThreadAsync(SelectedThread!.T.Id); SelectedThread = null; await LoadThreadsAsync(); }),
            () => Idle() && SelectedThread?.T.Mine == true);
        DeletePostCommand = new RelayCommand(p => Run(async () => { await client.DeletePostAsync(((PostRow)p!).P.Id); await LoadPostsAsync(); }), _ => Idle());
        PickImageCommand = new RelayCommand(PickImage, () => client.SignedIn);
        ShareWorkCommand = new RelayCommand(() => Run(ShareWorkAsync), () => Idle() && ShareFile.Length > 0 && ShareTitle.Trim().Length > 0 && ShareGame?.Id != null);
        DeleteWorkCommand = new RelayCommand(p => Run(async () => { await client.DeleteWorkAsync(((WorkRow)p!).W); await LoadWorksAsync(); }), _ => Idle());
        OpenWorkCommand = new RelayCommand(p => Process.Start(new ProcessStartInfo(((WorkRow)p!).W.ImageUrl) { UseShellExecute = true }));
        SearchCommand = new RelayCommand(() => Run(async () =>
        {
            SearchResults.Clear();
            foreach (var x in await client.FindPlayersAsync(SearchText)) SearchResults.Add(x);
            if (SearchResults.Count == 0) Info("Niemand gefunden. Mindestens zwei Buchstaben des Anzeigenamens eingeben.");
        }), () => Idle() && client.SignedIn);
        RequestCommand = new RelayCommand(p => Run(async () => { await client.RequestFriendAsync(((PlayerItem)p!).Id); SearchResults.Remove((PlayerItem)p!); await LoadFriendsAsync(); }, "Anfrage gesendet."), _ => Idle());
        AcceptCommand = new RelayCommand(p => Run(async () => { await client.AcceptFriendAsync(((FriendRow)p!).F.Id); await LoadFriendsAsync(); }), _ => Idle());
        RemoveFriendCommand = new RelayCommand(p => Run(async () => { await client.RemoveFriendAsync(((FriendRow)p!).F.Id); await LoadFriendsAsync(); }), _ => Idle());
    }

    // ---------------------------------------------------------------- Zustand

    string tab = "talk";
    public string Tab
    {
        get => tab;
        set { if (Set(ref tab, value)) { foreach (var p in new[] { nameof(IsTalk), nameof(IsWorks), nameof(IsFriends), nameof(IsNews) }) Raise(p); _ = LoadAsync(); } }
    }
    public bool IsTalk { get => Tab == "talk"; set { if (value) Tab = "talk"; } }
    public bool IsWorks { get => Tab == "works"; set { if (value) Tab = "works"; } }
    public bool IsFriends { get => Tab == "friends"; set { if (value) Tab = "friends"; } }
    public bool IsNews { get => Tab == "news"; set { if (value) Tab = "news"; } }

    Choice? filter, newGame, shareGame;
    public Choice? Filter { get => filter; set { if (Set(ref filter, value)) _ = LoadAsync(); } }
    public Choice? NewGame { get => newGame; set => Set(ref newGame, value); }
    public Choice? ShareGame { get => shareGame; set => Set(ref shareGame, value); }

    ThreadRow? selectedThread;
    public ThreadRow? SelectedThread
    {
        get => selectedThread;
        set { if (Set(ref selectedThread, value)) { Raise(nameof(HasThread)); Posts.Clear(); if (value != null) { ShowNewThread = false; _ = Wrap(LoadPostsAsync); } } }
    }
    public bool HasThread => SelectedThread != null;

    bool showNewThread, busy;
    string newTitle = "", newBody = "", replyText = "", shareTitle = "", shareFile = "", searchText = "", message = "";
    public bool ShowNewThread { get => showNewThread; set { if (Set(ref showNewThread, value)) Raise(nameof(ShowThreadHint)); } }
    public bool ShowThreadHint => !ShowNewThread && !HasThread;
    public bool Busy { get => busy; private set { if (Set(ref busy, value)) CommandManager.InvalidateRequerySuggested(); } }
    public string NewTitle { get => newTitle; set { if (Set(ref newTitle, value)) CommandManager.InvalidateRequerySuggested(); } }
    public string NewBody { get => newBody; set { if (Set(ref newBody, value)) CommandManager.InvalidateRequerySuggested(); } }
    public string ReplyText { get => replyText; set { if (Set(ref replyText, value)) CommandManager.InvalidateRequerySuggested(); } }
    public string ShareTitle { get => shareTitle; set { if (Set(ref shareTitle, value)) CommandManager.InvalidateRequerySuggested(); } }
    public string ShareFile { get => shareFile; private set { if (Set(ref shareFile, value)) { Raise(nameof(ShareFileName)); CommandManager.InvalidateRequerySuggested(); } } }
    public string ShareFileName => ShareFile.Length == 0 ? "noch kein Bild gewählt" : Path.GetFileName(ShareFile);
    public string SearchText { get => searchText; set => Set(ref searchText, value); }
    public string Message { get => message; private set { if (Set(ref message, value)) Raise(nameof(HasMessage)); } }
    public bool HasMessage => Message.Length > 0;

    /// <summary>Spiele für Filter und Auswahl neu aufbauen (nach dem Laden des Katalogs).</summary>
    public void SetGames()
    {
        var keep = Filter?.Id;
        Filters.Clear();
        GameChoices.Clear();
        Filters.Add(new Choice(null, "Alle Spiele"));
        foreach (var g in games().Where(g => g.IsInCatalog).OrderBy(g => g.Title))
        {
            Filters.Add(new Choice(g.Id, g.Title));
            GameChoices.Add(new Choice(g.Id, g.Title));
        }
        filter = Filters.FirstOrDefault(f => f.Id == keep) ?? Filters[0];
        Raise(nameof(Filter));
        ShareGame ??= GameChoices.FirstOrDefault();
    }

    string GameTitle(string? id) => games().FirstOrDefault(g => g.Id == id)?.Title ?? id ?? "";

    // ---------------------------------------------------------------- Laden

    public bool NeedsAccount => !client.SignedIn;

    public Task LoadAsync()
    {
        Raise(nameof(NeedsAccount));
        return Wrap(Tab switch
    {
        "talk" => LoadThreadsAsync,
        "works" => LoadWorksAsync,
        "friends" => LoadFriendsAsync,
        _ => () => Task.CompletedTask,
    });
    }

    async Task LoadThreadsAsync()
    {
        var keep = SelectedThread?.T.Id;
        Threads.Clear();
        foreach (var t in await client.GetThreadsAsync(Filter?.Id))
            Threads.Add(new ThreadRow(t, $"{t.Author}  ·  {GameTitle(t.GameId)}  ·  {t.Replies} Antworten  ·  {t.LastActivity:dd.MM. HH:mm}"));
        selectedThread = Threads.FirstOrDefault(t => t.T.Id == keep);
        Raise(nameof(SelectedThread)); Raise(nameof(HasThread)); Raise(nameof(ShowThreadHint));
        if (selectedThread != null) await LoadPostsAsync();
    }

    async Task LoadPostsAsync()
    {
        Posts.Clear();
        if (SelectedThread == null) return;
        foreach (var p in await client.GetPostsAsync(SelectedThread.T.Id))
            Posts.Add(new PostRow(p, $"{p.Author}  ·  {p.Created:dd.MM.yyyy HH:mm}"));
    }

    async Task LoadWorksAsync()
    {
        Works.Clear();
        foreach (var w in await client.GetWorksAsync(Filter?.Id))
            Works.Add(new WorkRow(w, $"{w.Author}  ·  {GameTitle(w.GameId)}  ·  {w.Created:dd.MM.yyyy}"));
    }

    async Task LoadFriendsAsync()
    {
        Friends.Clear();
        foreach (var f in await client.GetFriendsAsync())
        {
            var status = f.State switch
            {
                "friend" when f.Playing != null => $"spielt gerade {GameTitle(f.Playing)}{(f.PlayingSince is { } t ? $" (seit {t:HH:mm})" : "")}",
                "friend" => "gerade nicht im Spiel",
                "sent" => "Anfrage gesendet, wartet auf Antwort",
                _ => "möchte dein Gefährte sein",
            };
            Friends.Add(new FriendRow(f, status, f.State == "received", f.State != "friend"));
        }
    }

    // ---------------------------------------------------------------- Werke

    void PickImage()
    {
        var dlg = new Microsoft.Win32.OpenFileDialog { Title = "Bild wählen", Filter = "Bilder (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg" };
        if (dlg.ShowDialog() == true) ShareFile = dlg.FileName;
    }

    async Task ShareWorkAsync()
    {
        var jpeg = Jpeg(ShareFile, 1920);
        await client.ShareWorkAsync(ShareGame!.Id!, ShareTitle, jpeg);
        ShareTitle = "";
        ShareFile = "";
        await LoadWorksAsync();
        Info("Dein Werk ist geteilt.");
    }

    /// <summary>Verkleinert auf höchstens maxWidth Pixel Breite und speichert als JPEG unter 3 MB.</summary>
    static byte[] Jpeg(string file, int maxWidth)
    {
        var src = new BitmapImage();
        src.BeginInit();
        src.UriSource = new Uri(file);
        src.CacheOption = BitmapCacheOption.OnLoad;
        src.EndInit();
        BitmapSource img = src.PixelWidth > maxWidth ? new TransformedBitmap(src, new ScaleTransform((double)maxWidth / src.PixelWidth, (double)maxWidth / src.PixelWidth)) : src;
        for (int q = 90; ; q -= 15)
        {
            var enc = new JpegBitmapEncoder { QualityLevel = q };
            enc.Frames.Add(BitmapFrame.Create(img));
            using var ms = new MemoryStream();
            enc.Save(ms);
            if (ms.Length < 3_000_000 || q <= 45) return ms.ToArray();
        }
    }

    // ---------------------------------------------------------------- Hilfen

    async Task Wrap(Func<Task> work)
    {
        if (!client.SignedIn) return;
        Busy = true;
        Message = "";
        try { await work(); }
        catch (Exception e) { Message = e.Message; }
        finally { Busy = false; }
    }

    async void Run(Func<Task> work, string? success = null)
    {
        await Wrap(work);
        if (success != null && Message.Length == 0) Info(success);
    }

    void Info(string text) => Message = text;
}

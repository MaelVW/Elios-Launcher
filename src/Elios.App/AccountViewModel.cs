using System.Collections.ObjectModel;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Elios.Core;

namespace Elios.App;

/// <summary>Konto: anmelden, registrieren, Profil, Zwei-Faktor, Geräte, löschen.</summary>
public sealed class AccountViewModel : ObservableObject
{
    readonly AccountClient client;
    AccountProfile? profile;
    TotpSetup? setup;

    public ObservableCollection<AccountDevice> Devices { get; } = [];
    public event Action? ClearPassword;

    public ICommand SubmitCommand { get; }
    public ICommand ShowLoginCommand { get; }
    public ICommand ShowRegisterCommand { get; }
    public ICommand VerifyCodeCommand { get; }
    public ICommand CancelCodeCommand { get; }
    public ICommand SignOutCommand { get; }
    public ICommand SignOutOthersCommand { get; }
    public ICommand EndDeviceCommand { get; }
    public ICommand ChangeAvatarCommand { get; }
    public ICommand SaveNameCommand { get; }
    public ICommand StartTotpCommand { get; }
    public ICommand ConfirmTotpCommand { get; }
    public ICommand CancelTotpCommand { get; }
    public ICommand DisableTotpCommand { get; }
    public ICommand AskDeleteCommand { get; }
    public ICommand ConfirmDeleteCommand { get; }
    public ICommand CancelDeleteCommand { get; }

    public AccountViewModel(Settings settings)
    {
        client = new AccountClient(settings);
        bool Idle() => !Busy;
        SubmitCommand = new RelayCommand(() => Run(Submit), () => Idle() && Email.Contains('@') && Password.Length > 0 && (!IsRegister || Consent));
        ShowLoginCommand = new RelayCommand(() => IsRegister = false);
        ShowRegisterCommand = new RelayCommand(() => IsRegister = true);
        VerifyCodeCommand = new RelayCommand(() => Run(async () => { await client.VerifySignInCodeAsync(Code); Code = ""; await LoadAsync(); }), Idle);
        CancelCodeCommand = new RelayCommand(() => { client.CancelSignIn(); Code = ""; Refresh(); });
        SignOutCommand = new RelayCommand(() => Run(async () => { await client.SignOutAsync(); profile = null; Devices.Clear(); }, "Abgemeldet."), Idle);
        SignOutOthersCommand = new RelayCommand(() => Run(async () => { await client.SignOutAsync("others"); await LoadDevicesAsync(); }, "Alle anderen Geräte sind abgemeldet."), Idle);
        EndDeviceCommand = new RelayCommand(p => Run(async () => { await client.EndDeviceAsync(((AccountDevice)p!).Id); await LoadDevicesAsync(); }, "Gerät abgemeldet."), _ => Idle());
        ChangeAvatarCommand = new RelayCommand(ChangeAvatar, Idle);
        SaveNameCommand = new RelayCommand(() => Run(async () => { await client.UpdateNameAsync(NameInput); await LoadAsync(); }, "Name gespeichert."), () => Idle() && NameInput.Trim().Length is > 0 and <= 40);
        StartTotpCommand = new RelayCommand(() => Run(async () => { setup = await client.StartTotpAsync(); ParseQr(setup.QrSvg); }), Idle);
        ConfirmTotpCommand = new RelayCommand(() => Run(async () => { await client.ConfirmTotpAsync(setup!.FactorId, Code); setup = null; Code = ""; await LoadAsync(); }, "Zwei-Faktor-Schutz ist eingeschaltet."), Idle);
        CancelTotpCommand = new RelayCommand(() => { setup = null; Code = ""; Refresh(); });
        DisableTotpCommand = new RelayCommand(() => Run(async () => { await client.DisableTotpAsync(profile!.TotpFactorId!); await LoadAsync(); }, "Zwei-Faktor-Schutz ist ausgeschaltet."), Idle);
        AskDeleteCommand = new RelayCommand(() => { ConfirmDelete = true; });
        CancelDeleteCommand = new RelayCommand(() => { ConfirmDelete = false; });
        ConfirmDeleteCommand = new RelayCommand(() => Run(async () => { await client.DeleteAccountAsync(); profile = null; Devices.Clear(); ConfirmDelete = false; }, "Dein Konto wurde gelöscht."), Idle);
    }

    public async Task InitAsync()
    {
        if (client.SignedIn) await RunAsync(LoadAsync);
        Refresh();
    }

    // ---------------------------------------------------------------- Zustand

    public bool Configured => client.Configured;
    public bool SignedIn => client.SignedIn;
    public bool NeedsCode => client.NeedsCode;
    public bool ShowForms => Configured && !client.SignedIn && !client.NeedsCode;
    public string HeaderText => SignedIn ? (profile?.DisplayName is { Length: > 0 } n ? n : client.Session!.Email) : "Anmelden";
    public string Initial => SignedIn && HeaderText.Length > 0 ? char.ToUpperInvariant(HeaderText[0]).ToString() : "";
    public string EmailText => profile?.Email ?? client.Session?.Email ?? "";
    public bool TotpOn => profile?.TotpFactorId != null;
    public bool Enrolling => setup != null;
    public bool TotpIdle => SignedIn && !TotpOn && !Enrolling;
    public string Secret => setup == null ? "" : Regex.Replace(setup.Secret, ".{4}(?!$)", "$0 ");
    public string SubmitText => IsRegister ? "KONTO ERSTELLEN" : "ANMELDEN";

    ImageSource? avatar;
    public ImageSource? Avatar { get => avatar; private set => Set(ref avatar, value); }

    Geometry? qr;
    double qrSize;
    bool qrStroked;
    public Geometry? QrGeometry { get => qr; private set => Set(ref qr, value); }
    public double QrSize { get => qrSize; private set => Set(ref qrSize, value); }
    public Brush? QrStroke => qrStroked ? Brushes.Black : null;
    public Brush? QrFill => qrStroked ? null : Brushes.Black;
    public bool HasQr => QrGeometry != null;

    bool isRegister, busy, consent, confirmDelete, messageIsError;
    string email = "", nameInput = "", code = "", message = "";
    public bool IsRegister { get => isRegister; set { if (Set(ref isRegister, value)) { Raise(nameof(SubmitText)); Message = ""; } } }
    public bool Busy { get => busy; private set { if (Set(ref busy, value)) CommandManager.InvalidateRequerySuggested(); } }
    public bool Consent { get => consent; set { if (Set(ref consent, value)) CommandManager.InvalidateRequerySuggested(); } }
    public bool ConfirmDelete { get => confirmDelete; private set => Set(ref confirmDelete, value); }
    public string Email { get => email; set { if (Set(ref email, value)) CommandManager.InvalidateRequerySuggested(); } }
    public string NameInput { get => nameInput; set { if (Set(ref nameInput, value)) CommandManager.InvalidateRequerySuggested(); } }
    public string Code { get => code; set => Set(ref code, value); }
    public string Password { get; set; } = "";
    public string Message { get => message; private set { if (Set(ref message, value)) Raise(nameof(HasMessage)); } }
    public bool MessageIsError { get => messageIsError; private set => Set(ref messageIsError, value); }
    public bool HasMessage => Message.Length > 0;

    // ---------------------------------------------------------------- Abläufe

    async Task Submit()
    {
        if (IsRegister)
        {
            if (Password.Length < 8) throw new EliosException("Das Passwort braucht mindestens 8 Zeichen.");
            bool signedIn = await client.SignUpAsync(Email.Trim(), Password, NameInput.Trim());
            ClearPassword?.Invoke();
            if (!signedIn) { IsRegister = false; Info("Fast geschafft: Bitte bestätige deine E-Mail über den Link in der Mail und melde dich dann an."); return; }
        }
        else
        {
            bool needsCode = await client.SignInAsync(Email.Trim(), Password);
            ClearPassword?.Invoke();
            if (needsCode) return;
        }
        await LoadAsync();
    }

    async Task LoadAsync()
    {
        profile = await client.GetProfileAsync();
        NameInput = profile.DisplayName;
        Avatar = profile.AvatarUrl == null ? null : Image(new Uri(profile.AvatarUrl + "?v=" + DateTime.UtcNow.Ticks));
        await LoadDevicesAsync();
    }

    async Task LoadDevicesAsync()
    {
        var list = await client.GetDevicesAsync();
        Devices.Clear();
        foreach (var d in list) Devices.Add(d);
    }

    void ChangeAvatar()
    {
        var dlg = new Microsoft.Win32.OpenFileDialog { Title = "Profilbild wählen", Filter = "Bilder (*.png;*.jpg;*.jpeg)|*.png;*.jpg;*.jpeg" };
        if (dlg.ShowDialog() != true) return;
        byte[] png;
        try { png = SquarePng(dlg.FileName, 256); }
        catch (Exception e) { Error("Das Bild lässt sich nicht lesen: " + e.Message); return; }
        Run(async () =>
        {
            var url = await client.UploadAvatarAsync(png);
            Avatar = Image(new Uri(url));
        }, "Profilbild gespeichert.");
    }

    /// <summary>Schneidet die Mitte quadratisch aus und verkleinert auf size×size (PNG).</summary>
    static byte[] SquarePng(string file, int size)
    {
        var src = new BitmapImage();
        src.BeginInit();
        src.UriSource = new Uri(file);
        src.CacheOption = BitmapCacheOption.OnLoad;
        src.EndInit();
        int side = Math.Min(src.PixelWidth, src.PixelHeight);
        var crop = new CroppedBitmap(src, new System.Windows.Int32Rect((src.PixelWidth - side) / 2, (src.PixelHeight - side) / 2, side, side));
        var scaled = new TransformedBitmap(crop, new ScaleTransform((double)size / side, (double)size / side));
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(scaled));
        using var ms = new MemoryStream();
        enc.Save(ms);
        return ms.ToArray();
    }

    /// <summary>Der QR-Code kommt als SVG; die Pfade lassen sich direkt als WPF-Geometrie zeichnen.</summary>
    void ParseQr(string data)
    {
        QrGeometry = null;
        try
        {
            var comma = data.IndexOf(',');
            var svg = data.StartsWith("data:") && comma > 0
                ? (data[..comma].Contains("base64") ? System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(data[(comma + 1)..])) : Uri.UnescapeDataString(data[(comma + 1)..]))
                : data;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            double D(string v) => double.TryParse(v, System.Globalization.NumberStyles.Float, inv, out var d) ? d : 0;
            var rects = Regex.Matches(svg, "<rect\\b([^>]*)>");
            if (rects.Count > 0)
            {
                // Supabase zeichnet jedes dunkle Feld als eigenes Quadrat (<rect ... style="fill:black">).
                var g = new StreamGeometry();
                double size = 0;
                using (var ctx = g.Open())
                {
                    foreach (Match m in rects)
                    {
                        var attrs = m.Groups[1].Value;
                        string Attr(string n) => Regex.Match(attrs, $"(?<![-\\w]){n}=\"([^\"]*)\"").Groups[1].Value;
                        double x = D(Attr("x")), y = D(Attr("y")), w = D(Attr("width")), h = D(Attr("height"));
                        size = Math.Max(size, Math.Max(x + w, y + h));
                        var fill = Regex.Match(Attr("style") + ";fill:" + Attr("fill"), "fill:\\s*([^;]+)").Groups[1].Value.Trim().ToLowerInvariant();
                        if (fill is "white" or "#fff" or "#ffffff" or "none" or "transparent" || w <= 0 || h <= 0) continue;
                        ctx.BeginFigure(new System.Windows.Point(x, y), true, true);
                        ctx.LineTo(new System.Windows.Point(x + w, y), false, false);
                        ctx.LineTo(new System.Windows.Point(x + w, y + h), false, false);
                        ctx.LineTo(new System.Windows.Point(x, y + h), false, false);
                    }
                }
                g.Freeze();
                qrStroked = false;
                QrSize = size;
                QrGeometry = size > 0 ? g : null;
            }
            else
            {
                // Andere Server: dunkle Felder als Pfad
                var paths = Regex.Matches(svg, "<path[^>]*>").Select(m => m.Value).ToList();
                var dark = paths.FirstOrDefault(p => p.Contains("stroke=")) ?? paths.LastOrDefault() ?? "";
                qrStroked = dark.Contains("stroke=");
                var g = Geometry.Parse(Regex.Match(dark, "\\sd=\"([^\"]+)\"").Groups[1].Value);
                g.Freeze();
                QrSize = D(Regex.Match(svg, "viewBox=\"[\\d.]+ [\\d.]+ ([\\d.]+)").Groups[1].Value);
                QrGeometry = g;
            }
        }
        catch { QrGeometry = null; }
        Raise(nameof(QrStroke)); Raise(nameof(QrFill)); Raise(nameof(HasQr));
    }

    static ImageSource Image(Uri uri)
    {
        var bi = new BitmapImage();
        bi.BeginInit();
        bi.UriSource = uri;
        bi.CacheOption = BitmapCacheOption.OnLoad;
        bi.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
        bi.EndInit();
        return bi;
    }

    async void Run(Func<Task> work, string? success = null)
    {
        await RunAsync(work);
        if (success != null && !MessageIsError) Info(success);
    }

    async Task RunAsync(Func<Task> work)
    {
        Busy = true;
        Message = "";
        MessageIsError = false;
        try { await work(); }
        catch (Exception e) { Error(e.Message); }
        finally { Busy = false; Refresh(); }
    }

    void Info(string text) { MessageIsError = false; Message = text; }
    void Error(string text) { MessageIsError = true; Message = text; }

    void Refresh()
    {
        foreach (var p in new[] { nameof(SignedIn), nameof(NeedsCode), nameof(ShowForms), nameof(HeaderText), nameof(Initial), nameof(EmailText),
                                  nameof(TotpOn), nameof(Enrolling), nameof(TotpIdle), nameof(Secret), nameof(Configured) })
            Raise(p);
        if (!SignedIn) Avatar = null;
        CommandManager.InvalidateRequerySuggested();
    }
}

using System.Net.Http.Headers;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Elios.Core;

/// <summary>
/// Konten über die Supabase-Schnittstellen (Auth, Datenbank, Speicher). Supabase ist Open Source und lässt sich
/// selbst betreiben; für einen eigenen Server ändert sich nur die Adresse in den Einstellungen.
/// Die Anmeldung wird pro Gerät verschlüsselt (Windows DPAPI) in konto.dat gespeichert.
/// </summary>
public sealed partial class AccountClient(Settings settings)
{
    /// <summary>Standard-Server, solange in den Einstellungen nichts anderes steht. Wird nach dem Einrichten gesetzt.</summary>
    public const string DefaultServer = "https://cbeqghtmaxcxaerhziwx.supabase.co";
    /// <summary>Öffentlicher Schlüssel (anon/publishable) des Servers. Er ist für Programme gedacht und kein Geheimnis.</summary>
    public const string DefaultKey = "sb_publishable_00lJBkBlYelbUaSyOjITHw_UGmYUg0j";

    readonly string url = (string.IsNullOrWhiteSpace(settings.AccountServer) ? DefaultServer : settings.AccountServer!).TrimEnd('/');
    readonly string key = string.IsNullOrWhiteSpace(settings.AccountKey) ? DefaultKey : settings.AccountKey!;
    JsonObject? pending; // Anmeldung, die noch den Zwei-Faktor-Code braucht

    public bool Configured => url.Length > 0 && key.Length > 0;
    public AccountSession? Session { get; private set; } = AccountSession.Load();
    public bool SignedIn => Session != null;
    public bool NeedsCode => pending != null;

    static string Agent => $"Elios-Launcher/{AppInfo.Version} ({Environment.MachineName})";

    // ---------------------------------------------------------------- Anmelden

    /// <summary>Meldet an. Rückgabe true, wenn noch der Zwei-Faktor-Code nötig ist.</summary>
    public async Task<bool> SignInAsync(string email, string password, CancellationToken ct = default)
    {
        var res = (JsonObject)(await SendAsync(HttpMethod.Post, "/auth/v1/token?grant_type=password", new { email, password }, false, ct))!;
        var factor = VerifiedTotp(res["user"]);
        if (factor != null) { pending = res; pending["_factor"] = factor; return true; }
        Use(res);
        return false;
    }

    public async Task VerifySignInCodeAsync(string code, CancellationToken ct = default)
    {
        if (pending == null) throw new EliosException("Keine Anmeldung offen.");
        var factor = pending["_factor"]!.GetValue<string>();
        var token = pending["access_token"]!.GetValue<string>();
        var res = await VerifyFactorAsync(factor, code, token, ct);
        pending = null;
        Use(res);
    }

    public void CancelSignIn() => pending = null;

    /// <summary>Erstellt ein Konto. Rückgabe true = gleich angemeldet, false = Bestätigungs-Mail unterwegs.</summary>
    public async Task<bool> SignUpAsync(string email, string password, string displayName, CancellationToken ct = default)
    {
        var res = await SendAsync(HttpMethod.Post, "/auth/v1/signup", new { email, password, data = new { display_name = displayName } }, false, ct);
        if (res?["access_token"] != null) { Use((JsonObject)res); return true; }
        return false;
    }

    /// <summary>scope: "local" (dieses Gerät), "others" (alle anderen), "global" (alle).</summary>
    public async Task SignOutAsync(string scope = "local", CancellationToken ct = default)
    {
        if (Session == null) return;
        try { await AuthedAsync(HttpMethod.Post, $"/auth/v1/logout?scope={scope}", null, ct); }
        catch (EliosException) when (scope == "local") { }
        if (scope != "others") Clear();
    }

    // ---------------------------------------------------------------- Profil

    public async Task<AccountProfile> GetProfileAsync(CancellationToken ct = default)
    {
        var user = await AuthedAsync(HttpMethod.Get, "/auth/v1/user", null, ct);
        var rows = await AuthedAsync(HttpMethod.Get, $"/rest/v1/profiles?id=eq.{Session!.UserId}&select=display_name,avatar_path", null, ct) as JsonArray;
        var row = rows?.FirstOrDefault();
        var path = row?["avatar_path"]?.GetValue<string>();
        var totp = VerifiedTotp(user);
        return new AccountProfile(
            Session.UserId,
            user?["email"]?.GetValue<string>() ?? Session.Email,
            row?["display_name"]?.GetValue<string>() ?? "",
            path == null ? null : $"{url}/storage/v1/object/public/avatars/{path}",
            totp);
    }

    public Task UpdateNameAsync(string name, CancellationToken ct = default) =>
        AuthedAsync(HttpMethod.Patch, $"/rest/v1/profiles?id=eq.{Session!.UserId}", new { display_name = name.Trim(), updated_at = DateTime.UtcNow }, ct);

    /// <summary>Lädt ein Profilbild (PNG, quadratisch, höchstens 1 MB) hoch und gibt die neue Adresse zurück.</summary>
    public async Task<string> UploadAvatarAsync(byte[] png, CancellationToken ct = default)
    {
        await EnsureFreshAsync(ct);
        var path = $"{Session!.UserId}/avatar.png";
        using var req = Request(HttpMethod.Post, $"/storage/v1/object/avatars/{path}", Session.AccessToken);
        req.Headers.Add("x-upsert", "true");
        req.Content = new ByteArrayContent(png);
        req.Content.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        await SendRawAsync(req, ct);
        await AuthedAsync(HttpMethod.Patch, $"/rest/v1/profiles?id=eq.{Session.UserId}", new { avatar_path = path, updated_at = DateTime.UtcNow }, ct);
        return $"{url}/storage/v1/object/public/avatars/{path}?v={DateTime.UtcNow.Ticks}";
    }

    // ---------------------------------------------------------------- Zwei-Faktor (Authenticator-App)

    /// <summary>Beginnt das Einschalten: liefert Faktor-ID, QR-Code (SVG) und Geheimnis zum Abtippen.</summary>
    public async Task<TotpSetup> StartTotpAsync(CancellationToken ct = default)
    {
        var user = await AuthedAsync(HttpMethod.Get, "/auth/v1/user", null, ct);
        foreach (var f in (user?["factors"] as JsonArray ?? []).Where(f => f?["status"]?.GetValue<string>() == "unverified"))
            await AuthedAsync(HttpMethod.Delete, $"/auth/v1/factors/{f!["id"]}", null, ct);
        var res = await AuthedAsync(HttpMethod.Post, "/auth/v1/factors",
            new { factor_type = "totp", friendly_name = $"Elios {DateTime.Now:yyyy-MM-dd HH:mm}", issuer = "Elios" }, ct);
        return new TotpSetup(res!["id"]!.GetValue<string>(), res["totp"]?["qr_code"]?.GetValue<string>() ?? "",
            res["totp"]?["secret"]?.GetValue<string>() ?? "", res["totp"]?["uri"]?.GetValue<string>() ?? "");
    }

    public async Task ConfirmTotpAsync(string factorId, string code, CancellationToken ct = default)
    {
        await EnsureFreshAsync(ct);
        Use(await VerifyFactorAsync(factorId, code, Session!.AccessToken, ct));
    }

    public Task DisableTotpAsync(string factorId, CancellationToken ct = default) =>
        AuthedAsync(HttpMethod.Delete, $"/auth/v1/factors/{factorId}", null, ct);

    // ---------------------------------------------------------------- Geräte und Löschen

    public async Task<List<AccountDevice>> GetDevicesAsync(CancellationToken ct = default)
    {
        var rows = await AuthedAsync(HttpMethod.Post, "/rest/v1/rpc/my_sessions", new { }, ct) as JsonArray ?? [];
        return rows.Select(r => new AccountDevice(
            r!["id"]!.GetValue<string>(),
            DeviceName(r["user_agent"]?.GetValue<string>()),
            DateTime.TryParse(r["updated_at"]?.ToString() ?? r["created_at"]?.ToString(), out var seen) ? seen.ToLocalTime() : null,
            r["current"]?.GetValue<bool>() ?? false)).ToList();
    }

    public Task EndDeviceAsync(string sessionId, CancellationToken ct = default) =>
        AuthedAsync(HttpMethod.Post, "/rest/v1/rpc/end_session", new { session_id = sessionId }, ct);

    /// <summary>Löscht Profilbild, Profil und Konto endgültig.</summary>
    public async Task DeleteAccountAsync(CancellationToken ct = default)
    {
        try { await AuthedAsync(HttpMethod.Delete, $"/storage/v1/object/avatars/{Session!.UserId}/avatar.png", null, ct); }
        catch (EliosException) { }
        // Geteilte Bilder (Werke) entfernen; Themen, Antworten und Freundschaften löscht die Datenbank mit dem Konto.
        try
        {
            var mine = await AuthedAsync(HttpMethod.Get, $"/rest/v1/works?select=image_path&author=eq.{Session!.UserId}", null, ct) as JsonArray ?? [];
            foreach (var w in mine)
                try { await AuthedAsync(HttpMethod.Delete, $"/storage/v1/object/works/{w!["image_path"]}", null, ct); } catch (EliosException) { }
        }
        catch (EliosException) { }
        await AuthedAsync(HttpMethod.Post, "/rest/v1/rpc/delete_me", new { }, ct);
        Clear();
    }

    // ---------------------------------------------------------------- Intern

    static string? VerifiedTotp(JsonNode? user) =>
        (user?["factors"] as JsonArray ?? []).FirstOrDefault(f => f?["factor_type"]?.GetValue<string>() == "totp"
                                                           && f["status"]?.GetValue<string>() == "verified")?["id"]?.GetValue<string>();

    async Task<JsonObject> VerifyFactorAsync(string factorId, string code, string token, CancellationToken ct)
    {
        code = new string(code.Where(char.IsDigit).ToArray());
        if (code.Length != 6) throw new EliosException("Der Code hat sechs Ziffern.");
        using (var req = Request(HttpMethod.Post, $"/auth/v1/factors/{factorId}/challenge", token))
        {
            req.Content = JsonContent(new { });
            var challenge = await SendRawAsync(req, ct);
            using var verify = Request(HttpMethod.Post, $"/auth/v1/factors/{factorId}/verify", token);
            verify.Content = JsonContent(new { challenge_id = challenge!["id"]!.GetValue<string>(), code });
            return (JsonObject)(await SendRawAsync(verify, ct))!;
        }
    }

    void Use(JsonObject res)
    {
        Session = new AccountSession(
            res["access_token"]!.GetValue<string>(),
            res["refresh_token"]!.GetValue<string>(),
            DateTime.UtcNow.AddSeconds(res["expires_in"]?.GetValue<int>() ?? 3600),
            res["user"]?["id"]?.GetValue<string>() ?? Session?.UserId ?? "",
            res["user"]?["email"]?.GetValue<string>() ?? Session?.Email ?? "");
        Session.Save();
    }

    void Clear()
    {
        Session = null;
        pending = null;
        AccountSession.Delete();
    }

    async Task EnsureFreshAsync(CancellationToken ct)
    {
        if (Session == null) throw new EliosException("Nicht angemeldet.");
        if (Session.ExpiresAt > DateTime.UtcNow.AddMinutes(1)) return;
        try
        {
            Use((JsonObject)(await SendAsync(HttpMethod.Post, "/auth/v1/token?grant_type=refresh_token", new { refresh_token = Session.RefreshToken }, false, ct))!);
        }
        catch (EliosException)
        {
            Clear();
            throw new EliosException("Die Anmeldung ist abgelaufen oder wurde auf einem anderen Gerät beendet. Bitte neu anmelden.");
        }
    }

    async Task<JsonNode?> AuthedAsync(HttpMethod method, string path, object? body, CancellationToken ct)
    {
        await EnsureFreshAsync(ct);
        using var req = Request(method, path, Session!.AccessToken);
        if (body != null) req.Content = JsonContent(body);
        return await SendRawAsync(req, ct);
    }

    async Task<JsonNode?> SendAsync(HttpMethod method, string path, object? body, bool authed, CancellationToken ct)
    {
        using var req = Request(method, path, authed ? Session?.AccessToken : null);
        if (body != null) req.Content = JsonContent(body);
        return await SendRawAsync(req, ct);
    }

    HttpRequestMessage Request(HttpMethod method, string path, string? token)
    {
        if (!Configured) throw new EliosException("Konten sind in dieser Elios-Version noch nicht eingerichtet.");
        var req = new HttpRequestMessage(method, url + path);
        req.Headers.Add("apikey", key);
        // Ohne Anmeldung nur der öffentliche Schlüssel (er ist kein Token und gehört nicht in Authorization).
        if (token != null) req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        req.Headers.Remove("User-Agent");
        req.Headers.TryAddWithoutValidation("User-Agent", Agent);
        return req;
    }

    static StringContent JsonContent(object body) => new(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");

    static async Task<JsonNode?> SendRawAsync(HttpRequestMessage req, CancellationToken ct)
    {
        Sources.EnsureAllowed(req.RequestUri!);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(25));
        HttpResponseMessage resp;
        try { resp = await Sources.Http.SendAsync(req, timeout.Token); }
        catch (Exception e) when (e is HttpRequestException || (e is OperationCanceledException && !ct.IsCancellationRequested))
        { throw new EliosException("Der Konto-Server ist nicht erreichbar. Bitte Internetverbindung prüfen."); }
        using (resp)
        {
            var text = await resp.Content.ReadAsStringAsync(ct);
            if (!resp.IsSuccessStatusCode) throw new EliosException(Explain(text, (int)resp.StatusCode));
            return string.IsNullOrWhiteSpace(text) ? null : JsonNode.Parse(text);
        }
    }

    static string Explain(string body, int status)
    {
        string? code = null, msg = null;
        try
        {
            var j = JsonNode.Parse(body);
            code = j?["error_code"]?.GetValue<string>() ?? j?["code"]?.ToString() ?? j?["error"]?.GetValue<string>();
            msg = j?["msg"]?.GetValue<string>() ?? j?["message"]?.GetValue<string>() ?? j?["error_description"]?.GetValue<string>();
        }
        catch (JsonException) { }
        return code switch
        {
            "invalid_credentials" or "invalid_grant" => "E-Mail oder Passwort stimmt nicht.",
            "email_not_confirmed" => "Bitte zuerst die E-Mail bestätigen (Link in der Bestätigungs-Mail).",
            "user_already_exists" or "email_exists" => "Für diese E-Mail gibt es schon ein Konto.",
            "weak_password" => "Das Passwort ist zu schwach. Bitte mindestens 8 Zeichen, gemischt.",
            "validation_failed" or "email_address_invalid" => "Bitte eine gültige E-Mail-Adresse eingeben.",
            "over_email_send_rate_limit" or "over_request_rate_limit" => "Zu viele Versuche in kurzer Zeit. Bitte etwas später nochmals.",
            "mfa_verification_failed" or "mfa_challenge_expired" => "Der Code stimmt nicht oder ist abgelaufen.",
            "insufficient_aal" => "Dafür bitte zuerst mit dem Zwei-Faktor-Code anmelden.",
            "session_not_found" or "refresh_token_not_found" => "Die Anmeldung ist abgelaufen. Bitte neu anmelden.",
            _ => $"Konto-Server: {msg ?? "Fehler"} (HTTP {status})",
        };
    }

    static string DeviceName(string? agent)
    {
        if (string.IsNullOrEmpty(agent)) return "Unbekanntes Gerät";
        var open = agent.IndexOf('('); var close = agent.IndexOf(')');
        if (agent.StartsWith("Elios-Launcher") && open > 0 && close > open) return agent[(open + 1)..close];
        return agent.Length > 40 ? agent[..40] + "…" : agent;
    }
}

public sealed record AccountProfile(string UserId, string Email, string DisplayName, string? AvatarUrl, string? TotpFactorId);
public sealed record TotpSetup(string FactorId, string QrSvg, string Secret, string Uri);
public sealed record AccountDevice(string Id, string Name, DateTime? LastActive, bool Current);

/// <summary>Anmeldung auf diesem Gerät, verschlüsselt nur für den aktuellen Windows-Benutzer.</summary>
public sealed record AccountSession(string AccessToken, string RefreshToken, DateTime ExpiresAt, string UserId, string Email)
{
    static string FilePath => Path.Combine(Settings.DataDir, "konto.dat");

    public void Save()
    {
        var plain = JsonSerializer.SerializeToUtf8Bytes(this);
        if (OperatingSystem.IsWindows()) File.WriteAllBytes(FilePath, Dpapi.Protect(plain));
        else
        {
            File.WriteAllBytes(FilePath, plain);
            File.SetUnixFileMode(FilePath, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }
    }

    public static AccountSession? Load()
    {
        try { return File.Exists(FilePath) ? JsonSerializer.Deserialize<AccountSession>(OperatingSystem.IsWindows() ? Dpapi.Unprotect(File.ReadAllBytes(FilePath)) : File.ReadAllBytes(FilePath)) : null; }
        catch { return null; }
    }

    public static void Delete() { try { File.Delete(FilePath); } catch (IOException) { } }
}

/// <summary>Windows-Datenschutz-API: Daten so verschlüsseln, dass nur derselbe Windows-Benutzer sie lesen kann.</summary>
static class Dpapi
{
    [StructLayout(LayoutKind.Sequential)]
    struct Blob { public int Size; public IntPtr Data; }

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    static extern bool CryptProtectData(ref Blob input, string? descr, IntPtr entropy, IntPtr reserved, IntPtr prompt, int flags, out Blob output);

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    static extern bool CryptUnprotectData(ref Blob input, IntPtr descr, IntPtr entropy, IntPtr reserved, IntPtr prompt, int flags, out Blob output);

    [DllImport("kernel32.dll")]
    static extern IntPtr LocalFree(IntPtr mem);

    public static byte[] Protect(byte[] data) => Run(data, true);
    public static byte[] Unprotect(byte[] data) => Run(data, false);

    static byte[] Run(byte[] data, bool protect)
    {
        var handle = GCHandle.Alloc(data, GCHandleType.Pinned);
        try
        {
            var input = new Blob { Size = data.Length, Data = handle.AddrOfPinnedObject() };
            bool ok = protect
                ? CryptProtectData(ref input, "Elios", IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 1, out var output)
                : CryptUnprotectData(ref input, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 1, out output);
            if (!ok) throw new EliosException("Die Anmeldung konnte nicht sicher gespeichert werden.");
            var result = new byte[output.Size];
            Marshal.Copy(output.Data, result, 0, output.Size);
            LocalFree(output.Data);
            return result;
        }
        finally { handle.Free(); }
    }
}

using System.Net.Http.Headers;
using System.Text.RegularExpressions;
using System.Text.Json.Nodes;

namespace Elios.Core;

public sealed record ThreadItem(long Id, string GameId, string Title, string Body, DateTime Created, DateTime LastActivity, string Author, string? AuthorAvatar, int Replies, bool Mine);
public sealed record PostItem(long Id, string Body, DateTime Created, string Author, string? AuthorAvatar, bool Mine);
public sealed record WorkItem(long Id, string GameId, string Title, string ImageUrl, string ImagePath, DateTime Created, string Author, bool Mine);
public sealed record FriendItem(string Id, string Name, string? AvatarUrl, string State, string? Playing, DateTime? PlayingSince);
public sealed record PlayerItem(string Id, string Name, string? AvatarUrl);

public sealed record BetaSignup(string GameId, string Platform, string Hardware, string Note, DateTime Created);

/// <summary>Gemeinschaft: Diskussionen, Werke, Gefährten, "spielt gerade" und Beta-Anmeldung.</summary>
public sealed partial class AccountClient
{
    const string Author = "author,profiles(display_name,avatar_path)";

    // ---------------------------------------------------------------- Diskussionen

    public async Task<List<ThreadItem>> GetThreadsAsync(string? gameId, CancellationToken ct = default)
    {
        var filter = gameId == null ? "" : $"&game_id=eq.{Uri.EscapeDataString(gameId)}";
        var rows = await AuthedAsync(HttpMethod.Get, $"/rest/v1/threads?select=id,game_id,title,body,created_at,last_activity,{Author},posts(count)&order=last_activity.desc&limit=100{filter}", null, ct) as JsonArray ?? [];
        return rows.Select(r => new ThreadItem(
            r!["id"]!.GetValue<long>(), Str(r, "game_id"), Str(r, "title"), Str(r, "body"), Time(r, "created_at"), Time(r, "last_activity"),
            Name(r), Avatar(r, "avatars"), (r["posts"] as JsonArray)?.FirstOrDefault()?["count"]?.GetValue<int>() ?? 0, Mine(r))).ToList();
    }

    public Task CreateThreadAsync(string gameId, string title, string body, CancellationToken ct = default) =>
        AuthedAsync(HttpMethod.Post, "/rest/v1/threads", new { game_id = gameId, title = title.Trim(), body = body.Trim() }, ct);

    public Task DeleteThreadAsync(long id, CancellationToken ct = default) => AuthedAsync(HttpMethod.Delete, $"/rest/v1/threads?id=eq.{id}", null, ct);

    public async Task<List<PostItem>> GetPostsAsync(long threadId, CancellationToken ct = default)
    {
        var rows = await AuthedAsync(HttpMethod.Get, $"/rest/v1/posts?thread_id=eq.{threadId}&select=id,body,created_at,{Author}&order=created_at.asc", null, ct) as JsonArray ?? [];
        return rows.Select(r => new PostItem(r!["id"]!.GetValue<long>(), Str(r, "body"), Time(r, "created_at"), Name(r), Avatar(r, "avatars"), Mine(r))).ToList();
    }

    public Task CreatePostAsync(long threadId, string body, CancellationToken ct = default) =>
        AuthedAsync(HttpMethod.Post, "/rest/v1/posts", new { thread_id = threadId, body = body.Trim() }, ct);

    public Task DeletePostAsync(long id, CancellationToken ct = default) => AuthedAsync(HttpMethod.Delete, $"/rest/v1/posts?id=eq.{id}", null, ct);

    // ---------------------------------------------------------------- Werke der Spieler

    public async Task<List<WorkItem>> GetWorksAsync(string? gameId, CancellationToken ct = default)
    {
        var filter = gameId == null ? "" : $"&game_id=eq.{Uri.EscapeDataString(gameId)}";
        var rows = await AuthedAsync(HttpMethod.Get, $"/rest/v1/works?select=id,game_id,title,image_path,created_at,{Author}&order=created_at.desc&limit=60{filter}", null, ct) as JsonArray ?? [];
        return rows.Select(r => new WorkItem(r!["id"]!.GetValue<long>(), Str(r, "game_id"), Str(r, "title"),
            $"{url}/storage/v1/object/public/works/{Str(r, "image_path")}", Str(r, "image_path"), Time(r, "created_at"), Name(r), Mine(r))).ToList();
    }

    /// <summary>Teilt ein Bild (JPEG, höchstens 3 MB) mit Titel.</summary>
    public async Task ShareWorkAsync(string gameId, string title, byte[] jpeg, CancellationToken ct = default)
    {
        await EnsureFreshAsync(ct);
        var path = $"{Session!.UserId}/{Guid.NewGuid():N}.jpg";
        using (var req = Request(HttpMethod.Post, $"/storage/v1/object/works/{path}", Session.AccessToken))
        {
            req.Content = new ByteArrayContent(jpeg);
            req.Content.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
            await SendRawAsync(req, ct);
        }
        await AuthedAsync(HttpMethod.Post, "/rest/v1/works", new { game_id = gameId, title = title.Trim(), image_path = path }, ct);
    }

    public async Task DeleteWorkAsync(WorkItem w, CancellationToken ct = default)
    {
        await AuthedAsync(HttpMethod.Delete, $"/rest/v1/works?id=eq.{w.Id}", null, ct);
        try { await AuthedAsync(HttpMethod.Delete, $"/storage/v1/object/works/{w.ImagePath}", null, ct); } catch (EliosException) { }
    }

    // ---------------------------------------------------------------- Gefährten

    public async Task<List<FriendItem>> GetFriendsAsync(CancellationToken ct = default)
    {
        var rows = await AuthedAsync(HttpMethod.Post, "/rest/v1/rpc/my_friends", new { }, ct) as JsonArray ?? [];
        return rows.Select(r => new FriendItem(Str(r!, "id"), Str(r!, "display_name"), AvatarUrl(r!["avatar_path"]?.GetValue<string>()), Str(r!, "state"),
            r!["playing"]?.GetValue<string>(), DateTime.TryParse(r["playing_since"]?.ToString(), out var t) ? t.ToLocalTime() : null)).ToList();
    }

    public async Task<List<PlayerItem>> FindPlayersAsync(string query, CancellationToken ct = default)
    {
        var q = Regex.Replace(query.Trim(), @"[^\p{L}\p{N} _.-]", "");
        if (q.Length < 2) return [];
        var rows = await AuthedAsync(HttpMethod.Get, $"/rest/v1/profiles?select=id,display_name,avatar_path&display_name=ilike.*{Uri.EscapeDataString(q)}*&id=neq.{Session!.UserId}&limit=20", null, ct) as JsonArray ?? [];
        return rows.Select(r => new PlayerItem(Str(r!, "id"), Str(r!, "display_name"), AvatarUrl(r!["avatar_path"]?.GetValue<string>()))).ToList();
    }

    public Task RequestFriendAsync(string playerId, CancellationToken ct = default) =>
        AuthedAsync(HttpMethod.Post, "/rest/v1/friendships", new { addressee = playerId }, ct);

    public Task AcceptFriendAsync(string playerId, CancellationToken ct = default) =>
        AuthedAsync(HttpMethod.Patch, $"/rest/v1/friendships?requester=eq.{playerId}&addressee=eq.{Session!.UserId}", new { status = "accepted" }, ct);

    public Task RemoveFriendAsync(string playerId, CancellationToken ct = default) =>
        AuthedAsync(HttpMethod.Delete, $"/rest/v1/friendships?or=(and(requester.eq.{Session!.UserId},addressee.eq.{playerId}),and(requester.eq.{playerId},addressee.eq.{Session.UserId}))", null, ct);

    /// <summary>Meldet den Gefährten, welches Spiel gerade läuft (null = keines).</summary>
    public async Task SetPlayingAsync(string? gameId, CancellationToken ct = default)
    {
        if (!SignedIn) return;
        try { await AuthedAsync(HttpMethod.Patch, $"/rest/v1/profiles?id=eq.{Session!.UserId}", new { playing = gameId, playing_since = gameId == null ? (DateTime?)null : DateTime.UtcNow }, ct); }
        catch (EliosException) { }
    }

    // ---------------------------------------------------------------- Beta-Test

    /// <summary>Die eigenen Anmeldungen zum Beta-Test.</summary>
    public async Task<List<BetaSignup>> GetMyBetaAsync(CancellationToken ct = default)
    {
        if (!SignedIn) return [];
        var rows = await AuthedAsync(HttpMethod.Get, "/rest/v1/beta_signups?select=game_id,platform,hardware,note,created_at", null, ct) as JsonArray ?? [];
        return rows.Select(r => new BetaSignup(Str(r!, "game_id"), Str(r!, "platform"), Str(r!, "hardware"), Str(r!, "note"), Time(r!, "created_at"))).ToList();
    }

    /// <summary>Für den Beta-Test eines Spiels anmelden (Formular: System, Rechner, Bemerkung, Einverständnis).</summary>
    public Task JoinBetaAsync(string gameId, string platform, string hardware, string note, CancellationToken ct = default) =>
        AuthedAsync(HttpMethod.Post, "/rest/v1/beta_signups", new { game_id = gameId, platform, hardware = hardware.Trim(), note = note.Trim(), accepted = true }, ct);
    public Task LeaveBetaAsync(string gameId, CancellationToken ct = default) => AuthedAsync(HttpMethod.Delete, $"/rest/v1/beta_signups?game_id=eq.{Uri.EscapeDataString(gameId)}", null, ct);

    // ---------------------------------------------------------------- Hilfen

    static string Str(JsonNode n, string key) => n[key]?.ToString() ?? "";
    static DateTime Time(JsonNode n, string key) => DateTime.TryParse(n[key]?.ToString(), out var t) ? t.ToLocalTime() : DateTime.MinValue;
    static string Name(JsonNode n) => n["profiles"]?["display_name"]?.ToString() is { Length: > 0 } s ? s : "Unbenannt";
    string? Avatar(JsonNode n, string _) => AvatarUrl(n["profiles"]?["avatar_path"]?.ToString());
    string? AvatarUrl(string? path) => string.IsNullOrEmpty(path) ? null : $"{url}/storage/v1/object/public/avatars/{path}";
    bool Mine(JsonNode n) => Str(n, "author") == Session?.UserId;
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace VenueNpcs;

// NEVER save the key
public sealed class Cloud(HttpClient http, string token, Action<string> tell)
{
    private const string Api = "https://api.cloudflare.com";
    private const string Name = "venue-tablet";

    public const string KeyPage = "https://dash.cloudflare.com/profile/api-tokens?permissionGroupKeys="
        + "%5B%7B%22key%22%3A%22workers_scripts%22%2C%22type%22%3A%22edit%22%7D%2C"
        + "%7B%22key%22%3A%22account_settings%22%2C%22type%22%3A%22read%22%7D%5D"
        + "&accountId=%2A&zoneId=all&name=Venue%20Tablet";

    private static string? script;
    public static string Script => script ??= Read();
    public static int Version => VersionOf(Script);

    private static string Read()
    {
        using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("server.js");
        return s == null ? "" : new StreamReader(s).ReadToEnd();
    }

    public static int VersionOf(string js) =>
        Regex.Match(js, @"const VERSION = (\d{1,6});") is { Success: true } m ? int.Parse(m.Groups[1].Value) : 0;

    public static string? Clean(string s)
    {
        s = s.Trim();
        if (s.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            s = s[7..].Trim();
        return Regex.IsMatch(s, "^[A-Za-z0-9_-]{30,200}$") ? s : null;
    }

    private async Task<(JsonElement result, int code)> Call(HttpMethod how, string path, HttpContent? body = null)
    {
        using var q = new HttpRequestMessage(how, Live.Route(Api) + "/client/v4" + path) { Content = body };
        q.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        q.Headers.UserAgent.ParseAdd("VenueTablet");
        using var r = await http.SendAsync(q);
        JsonElement j;
        try
        {
            j = JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement.Clone();
        }
        catch (JsonException)
        {
            throw new InvalidDataException($"Cloudflare has a problem right now ({(int)r.StatusCode}). Try again later.");
        }

        if (r.IsSuccessStatusCode && j.TryGetProperty("result", out var result))
            return (result, 0);
        var e = j.TryGetProperty("errors", out var l) && l.ValueKind == JsonValueKind.Array ? l.EnumerateArray().FirstOrDefault() : default;
        var code = e.ValueKind == JsonValueKind.Object && e.TryGetProperty("code", out var c) && c.TryGetInt32(out var n) ? n : -1;
        if ((int)r.StatusCode == 404)
            return (default, code == 0 ? -1 : code);
        if ((int)r.StatusCode is 401 or 403 || code is 6003 or 9109 or 10000)
            throw new InvalidDataException("Cloudflare did not accept the key. Make a new one with the button and copy all of it.");
        var text = e.ValueKind == JsonValueKind.Object && e.TryGetProperty("message", out var m) ? Share.Text(m.GetString(), 200) : "";
        throw new InvalidDataException(text.Length > 0 ? "Cloudflare says: " + text : $"Cloudflare refused it ({(int)r.StatusCode}).");
    }

    private static string Mask(string? s) => Regex.Replace(Share.Text(s, 60), @"([\w.+-]{1,2})[\w.+-]*@[\w.-]+", "$1***");

    private static HttpContent Json(object o) => new StringContent(JsonSerializer.Serialize(o), Encoding.UTF8, "application/json");

    public async Task<List<(string id, string name)>> Accounts()
    {
        var (l, _) = await Call(HttpMethod.Get, "/accounts?per_page=50");
        if (l.ValueKind != JsonValueKind.Array || l.GetArrayLength() == 0)
            throw new InvalidDataException("This key cannot see any Cloudflare account. Make a new one with the button.");
        return l.EnumerateArray().Select(a => (a.GetProperty("id").GetString()!, Mask(a.GetProperty("name").GetString())))
            .Where(a => Regex.IsMatch(a.Item1, "^[0-9a-f]{32}$")).ToList();
    }

    public async Task<(string address, bool fresh, bool up)> Install(string account, string owner, string known)
    {
        if (Script.Length == 0)
            throw new InvalidDataException("The server script is missing from this build.");
        var at = $"/accounts/{account}/workers";
        tell("Looking at your account...");
        var sub = await Subdomain(at);

        var (list, _) = await Call(HttpMethod.Get, at + "/scripts");
        var there = new Dictionary<string, bool>();
        if (list.ValueKind == JsonValueKind.Array)
            foreach (var s in list.EnumerateArray())
                there[s.GetProperty("id").GetString() ?? ""] =
                    s.TryGetProperty("migration_tag", out var t) && t.ValueKind == JsonValueKind.String && t.GetString() is { Length: > 0 };

        string Url(string n) => $"https://{n}.{sub}.workers.dev";
        var name = "";
        foreach (var n in Enumerable.Range(1, 20).Select(i => i == 1 ? Name : $"{Name}-{i}").Prepend(Mine(known, sub)).Where(n => n.Length > 0))
        {
            if (there.ContainsKey(n) && !await Belongs(Url(n), owner))
                continue;
            name = n;
            break;
        }
        if (name.Length == 0)
            throw new InvalidDataException("There are too many servers on this account.");
        var fresh = !there.TryGetValue(name, out var ready);

        tell(fresh ? "Creating the server..." : "Updating the server...");
        var meta = new Dictionary<string, object>
        {
            ["main_module"] = "index.js",
            ["compatibility_date"] = "2026-10-01",
            ["bindings"] = new object[]
            {
                new { type = "durable_object_namespace", name = "VENUE", class_name = "Venue" },
                new { type = "secret_text", name = "OWNER", text = owner }
            }
        };
        if (!ready)
            meta["migrations"] = new { new_tag = "v1", new_sqlite_classes = new[] { "Venue" } };
        var form = new MultipartFormDataContent("tablet" + Guid.NewGuid().ToString("N"));
        form.Headers.ContentType!.Parameters.First().Value = form.Headers.ContentType.Parameters.First().Value!.Trim('"');
        Add(form, "metadata", null, JsonSerializer.Serialize(meta), "application/json");
        Add(form, "index.js", "index.js", Script, "application/javascript+module");
        await Call(HttpMethod.Put, $"{at}/scripts/{name}", form);

        tell("Opening it to the internet...");
        await Call(HttpMethod.Post, $"{at}/scripts/{name}/subdomain", Json(new { enabled = true, previews_enabled = false }));

        tell("Waiting for the server to start. This can take a few minutes...");
        for (var i = 0; i < 30; i++)
        {
            await Task.Delay(TimeSpan.FromSeconds(Pause * (i == 0 && fresh ? 2 : 1)));
            if (await Belongs(Url(name), owner, Version))
                return (Url(name), fresh, true);
        }

        return (Url(name), fresh, false);
    }

    public static double Pause = 5;

    private static void Add(MultipartFormDataContent form, string name, string? file, string text, string type)
    {
        var c = new StringContent(text, Encoding.UTF8);
        c.Headers.ContentType = new MediaTypeHeaderValue(type);
        c.Headers.ContentDisposition = new ContentDispositionHeaderValue("form-data") { Name = $"\"{name}\"", FileName = file == null ? null : $"\"{file}\"" };
        form.Add(c);
    }

    private static string Mine(string address, string sub) =>
        Regex.Match(address, @"^https://([a-z0-9-]{1,63})\." + Regex.Escape(sub) + @"\.workers\.dev$") is { Success: true } m ? m.Groups[1].Value : "";

    private async Task<string> Subdomain(string at)
    {
        var (r, _) = await Call(HttpMethod.Get, at + "/subdomain");
        if (r.ValueKind == JsonValueKind.Object && r.TryGetProperty("subdomain", out var s) && s.GetString() is { Length: > 0 } sub)
            return sub;
        for (var i = 0; ; i++)
        {
            var name = "venue-" + Guid.NewGuid().ToString("N")[..8];
            try
            {
                await Call(HttpMethod.Put, at + "/subdomain", Json(new { subdomain = name }));
                return name;
            }
            catch (InvalidDataException) when (i < 2)
            {
            }
        }
    }

    private async Task<bool> Belongs(string url, string owner, int version = 0)
    {
        try
        {
            using var stop = new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(10));
            using var r = await http.GetAsync(Live.Route(url) + "/", stop.Token);
            var j = JsonDocument.Parse(await r.Content.ReadAsStringAsync(stop.Token)).RootElement;
            var o = j.GetProperty("owner").GetString();
            if (j.GetProperty("venueTablet").GetInt32() != 1)
                return false;
            return version == 0 ? o == owner || o is "" or "paste-your-owner-code-here"
                : o == owner && j.TryGetProperty("version", out var v) && v.GetInt32() >= version;
        }
        catch (Exception e) when (e is HttpRequestException or JsonException or KeyNotFoundException or InvalidOperationException or OperationCanceledException)
        {
            return false;
        }
    }
}

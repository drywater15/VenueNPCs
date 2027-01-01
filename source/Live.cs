using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace VenueNpcs;

public sealed class Live : IDisposable
{
    public enum Link
    {
        Off,
        Connecting,
        On,
        Lost
    }

    public sealed record Line(long I, string Who, bool Own, long T, string Name, string World, string Text,
        string Badge = "");

    public sealed class Rules
    {
        public List<string> Hide { get; set; } = [];
        public List<string> Stop { get; set; } = [];
        public bool Links { get; set; }
        public bool Caps { get; set; }
        public bool Repeat { get; set; }
        public bool Shut { get; set; }
        public int Slow { get; set; }
        public int Strikes { get; set; }
        public List<Silent> Muted { get; set; } = [];
        public List<Crew> Staff { get; set; } = [];
    }

    public sealed class Silent
    {
        public string Who { get; set; } = "";
        public string Name { get; set; } = "";
    }

    public sealed class Crew
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string World { get; set; } = "";
        public string Label { get; set; } = "";
    }

    private string badge = "";
    private static readonly JsonSerializerOptions small = new(JsonSerializerDefaults.Web);
    public Rules? Mod { get; private set; }
    public string Tried { get; private set; } = "";

    public Line[] Chat { get; private set; } = [];
    public bool CanChat { get; private set; }
    public bool Boss { get; private set; }
    public string Hint { get; private set; } = "";
    public double HintAt { get; private set; }

    public readonly HashSet<string> Hidden = [];
    private Channel<string>? send;

    public Link State { get; private set; } = Link.Off;
    public string Message { get; private set; } = "";
    public bool Good { get; private set; }
    public bool Busy { get; private set; }
    public bool Behind { get; private set; }

    public static Func<string, string> Route = s => s;
    internal static readonly HttpClient Http = new(
        new SocketsHttpHandler { AllowAutoRedirect = false, AutomaticDecompression = DecompressionMethods.All,
        PooledConnectionLifetime = TimeSpan.FromMinutes(5) })
    {
        Timeout = TimeSpan.FromSeconds(60),
        MaxResponseContentBufferSize = Share.MaxFile + 1000
    };

    private readonly Plugin p;
    private CancellationTokenSource? stop;
    private string key = "";
    private long known;
    public Live(Plugin plugin) => p = plugin;

    public void Dispose()
    {
        stop?.Cancel();
        stop = null;
    }

    public void Follow(Venue? v, string? secret = null)
    {
        var k = v == null ? "" : $"{v.Server}|{v.Owner}|{v.Place}|{secret != null}";
        if (v != null)
            Interlocked.Exchange(ref known, v.Stamp);
        if (k == key)
            return;
        key = k;
        badge = v == null ? "" : p.Cfg.Badges.GetValueOrDefault(v.Owner) ?? "";
        stop?.Cancel();
        stop = null;
        State = Link.Off;
        Quiet();
        if (v == null)
            return;
        stop = new();
        var t = stop.Token;
        var (server, owner, place) = (v.Server, v.Owner, v.Place);
        State = Link.Connecting;
        _ = Task.Run(() => Run(server, owner, place, secret, t));
    }

    private async Task Run(string server, string owner, string place, string? secret, CancellationToken stop)
    {
        for (var tries = 0; !stop.IsCancellationRequested; tries++)
        {
            try
            {
                using var ws = new ClientWebSocket();
                ws.Options.KeepAliveInterval = TimeSpan.FromSeconds(50);
                ws.Options.KeepAliveTimeout = TimeSpan.FromSeconds(30);
                using (var wait = CancellationTokenSource.CreateLinkedTokenSource(stop))
                {
                    wait.CancelAfter(TimeSpan.FromSeconds(20));
                    await ws.ConnectAsync(new Uri("ws" + Route(server)["http".Length..] + "/live?v=2"), wait.Token);
                }
                Set(Link.On, stop);
                tries = 0;
                var buf = new byte[16384];
                var got = new MemoryStream();
                var box = Channel.CreateBounded<string>(
                    new BoundedChannelOptions(20) { FullMode = BoundedChannelFullMode.DropWrite });
                using var over = CancellationTokenSource.CreateLinkedTokenSource(stop);
                _ = Post(ws, box, over.Token);
                using var hang = new CancellationTokenSource();
                await using var bye = stop.Register(() => _ = Bye(ws, hang));
                try
                {
                    while (ws.State == WebSocketState.Open)
                    {
                        var r = await ws.ReceiveAsync(buf.AsMemory(), hang.Token);
                        if (r.MessageType == WebSocketMessageType.Close)
                            break;
                        if (r.MessageType != WebSocketMessageType.Text || got.Length > 1_000_000)
                            throw new InvalidDataException("unexpected message");
                        got.Write(buf, 0, r.Count);
                        if (!r.EndOfMessage)
                            continue;
                        var text = Encoding.UTF8.GetString(got.GetBuffer(), 0, (int)got.Length);
                        got.SetLength(0);
                        if (!long.TryParse(text, out var newest))
                            newest = Read(text, box, owner, secret, stop);
                        if (secret != null || newest <= Interlocked.Read(ref known))
                            continue;
                        await Task.Delay(Random.Shared.Next(0, 1500), stop);
                        var v = await Get(server, stop);
                        if (v.Owner != owner || v.Place != place)
                            throw new InvalidDataException("The server sent somebody else's venue.");
                        if (v.Stamp > Interlocked.Read(ref known))
                        {
                            Interlocked.Exchange(ref known, v.Stamp);
                            p.Do(() =>
                            {
                                if (!stop.IsCancellationRequested)
                                    p.Refresh(v);
                            });
                        }
                    }
                }
                finally
                {
                    over.Cancel();
                    if (!stop.IsCancellationRequested)
                    {
                        CanChat = Boss = false;
                        send = null;
                    }
                }
            }
            catch (OperationCanceledException) when (stop.IsCancellationRequested)
            {
                return;
            }
            catch (Exception) when (stop.IsCancellationRequested)
            {
                return;
            }
            catch (Exception e)
            {
                Plugin.Log?.Debug("Live updates: " + Hide(e.ToString()));
            }
            Set(Link.Lost, stop);
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(
                    Math.Min(300, 5 * Math.Pow(2, Math.Min(tries, 6))) + Random.Shared.NextDouble() * 5), stop);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }

    // chip still has no fucking countdown

    private void Quiet()
    {
        Checked = false;
        Mod = null;
        Tried = "";
        Chat = [];
        CanChat = Boss = false;
        send = null;
        Hint = "";
        Hidden.Clear();
    }

    private static async Task Bye(ClientWebSocket ws, CancellationTokenSource hang)
    {
        try
        {
            using var time = new CancellationTokenSource(1500);
            await ws.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, time.Token);
            hang.CancelAfter(1500);
        }
        catch (Exception)
        {
            try
            {
                hang.Cancel();
            }
            catch (ObjectDisposedException)
            { /* closed already */
            }
        }
    }

    private static async Task Post(ClientWebSocket ws, Channel<string> box, CancellationToken stop)
    {
        try
        {
            await foreach (var s in box.Reader.ReadAllAsync(stop))
                await ws.SendAsync(Encoding.UTF8.GetBytes(s), WebSocketMessageType.Text, true, stop);
        }
        catch (Exception)
        { /* the reading side notices too and reconnects */
        }
    }

    public void Say(string text, string name, string world) =>
        send?.Writer.TryWrite(JsonSerializer.Serialize(new { say = text, name, world }));
    public void Delete(Line l) => send?.Writer.TryWrite(JsonSerializer.Serialize(new { del = l.I }));
    public void Mute(Line l) => send?.Writer.TryWrite(JsonSerializer.Serialize(new { mute = l.Who }));
    public void Badge(Line l, string label) =>
        send?.Writer.TryWrite(JsonSerializer.Serialize(new { crew = l.I, label }));
    public void Fire(string id) => send?.Writer.TryWrite(JsonSerializer.Serialize(new { fire = id }));
    public void Unmute(string who) => send?.Writer.TryWrite(JsonSerializer.Serialize(new { unmute = who }));
    public void Save(Rules r) => send?.Writer.TryWrite(JsonSerializer.Serialize(new { rules = r }, small));
    public void Try(string text, Rules r) =>
        send?.Writer.TryWrite(JsonSerializer.Serialize(new { @try = text, with = r }, small));
    public void Wipe() => send?.Writer.TryWrite("{\"wipe\":1}");

    private long Read(string text, Channel<string> box, string owner, string? secret, CancellationToken stop)
    {
        if (stop.IsCancellationRequested)
            return 0;
        using var doc = JsonDocument.Parse(text);
        var j = doc.RootElement;
        if (j.ValueKind != JsonValueKind.Object)
            return 0;
        if (j.TryGetProperty("hi", out var hi))
        {
            Version = j.TryGetProperty("version", out var ver) ? ver.GetInt32() : 0;
            Checked = true;
            send = box;
            CanChat = true;
            if (secret != null)
                box.Writer.TryWrite(
                    JsonSerializer.Serialize(
                    new { own = Convert.ToBase64String(
                    Lock.Sign(Encoding.UTF8.GetBytes("chat|" + hi.GetString()), secret)) }));
            else if (badge.Length > 0)
                box.Writer.TryWrite(JsonSerializer.Serialize(new { badge }));
        }
        if (j.TryGetProperty("grant", out var g) && g.GetString() is { Length: > 0 and < 200 } token)
        {
            badge = token;
            Keep(owner, token);
            Hint = "You are staff here now: " + Share.Text(j.GetProperty("staff").GetString(), 16);
            HintAt = p.Now;
        }
        if (j.TryGetProperty("nobadge", out _))
        {
            badge = "";
            Keep(owner, null);
        }
        if (j.TryGetProperty("chat", out var c))
            Chat = c.EnumerateArray().Take(300).Select(One).ToArray();
        if (j.TryGetProperty("mod", out var o))
        {
            var rules = o.Deserialize<Rules>(small) ?? new();
            foreach (var x in rules.Muted)
                x.Name = Share.Text(x.Name, 32);
            foreach (var x in rules.Staff)
                (x.Name, x.World, x.Label) = (Share.Text(x.Name, 32), Share.Text(x.World, 24), Share.Text(x.Label, 16));
            Mod = rules;
        }
        if (j.TryGetProperty("tried", out var tr))
            Tried = Share.Text(tr.GetString(), 400);
        if (j.TryGetProperty("own", out _))
            Boss = true;
        if (j.TryGetProperty("msg", out var m))
        {
            var l = One(m);
            Chat = Chat.Append(l).TakeLast(300).ToArray();
        }
        if (j.TryGetProperty("del", out var d))
        {
            var i = d.GetInt64();
            Chat = Chat.Where(x => x.I != i).ToArray();
        }
        if (j.TryGetProperty("mute", out var u))
        {
            var w = u.GetString();
            Chat = Chat.Where(x => x.Who != w || x.Own).ToArray();
        }
        if (j.TryGetProperty("wipe", out _))
            Chat = [];
        if (j.TryGetProperty("err", out var e))
        {
            Hint = Share.Text(e.GetString(), 80);
            HintAt = p.Now;
        }
        return j.TryGetProperty("stamp", out var s) ? s.GetInt64() : 0;
    }

    private void Keep(string owner, string? token) => p.Do(() =>
    {
        if (token == null)
            p.Cfg.Badges.Remove(owner);
        else
            p.Cfg.Badges[owner] = token;
        p.Changed();
    });

    private static Line One(JsonElement m) =>
        new(m.GetProperty("i").GetInt64(), Share.Text(m.GetProperty("who").GetString(), 10),
        m.GetProperty("own").GetInt32() == 1, m.GetProperty("t").GetInt64(),
        Share.Text(m.GetProperty("name").GetString(), 32), Share.Text(m.GetProperty("world").GetString(), 24),
        Share.Text(m.GetProperty("text").GetString(), 600),
        m.TryGetProperty("badge", out var b) ? Share.Text(b.GetString(), 16) : "");

    private void Set(Link s, CancellationToken stop)
    {
        if (!stop.IsCancellationRequested)
            State = s;
    }

    private static async Task<Venue> Get(string server, CancellationToken stop)
    {
        using var r = await Http.GetAsync(Route(server) + "/venue", stop);
        if (r.StatusCode == HttpStatusCode.NotFound)
            throw new InvalidDataException("Nothing has been published there yet.");
        r.EnsureSuccessStatusCode();
        var v = Share.Unpack(await r.Content.ReadAsStringAsync(stop));
        if (v.Owner.Length == 0)
            throw new InvalidDataException("The server sent a venue without a signature.");
        return v;
    }

    private void Tell(string s, bool good)
    {
        Message = s;
        Good = good;
    }

    private Action? then;
    public bool Checked { get; private set; }
    public int Version { get; private set; }
    public List<(string id, string name)> Accounts { get; private set; } = [];

    public void Install(Venue v, string key, string account = "")
    {
        var (owner, place, known) = (v.Owner, v.Place, v.Server);
        Job(async () =>
        {
            var cloud = new Cloud(Http, key, s => Tell(s, true));
            if (account.Length == 0)
            {
                var all = await cloud.Accounts();
                if (all.Count > 1)
                {
                    Accounts = all;
                    Tell("Your key works for several accounts. Pick the one you want to use.", true);
                    return;
                }

                account = all[0].id;
            }
            var (address, fresh, up) = await cloud.Install(account, owner, known);
            Accounts = [];
            Version = Cloud.Version;
            Checked = true;
            then = () =>
            {
                if (p.Venues.FirstOrDefault(x => x.Place == place && x.Owner == owner) is not { } mine)
                    return;
                if (fresh)
                    p.Cfg.Published.Remove(owner);
                var moved = mine.Server != address;
                mine.Server = address;
                p.Changed();
                if (up && p.Cfg.Keys.TryGetValue(owner, out var secret) && (moved || !p.Cfg.Published.ContainsKey(owner)))
                    Publish(mine, secret);
            };
            Tell(up ? "Your server is ready." : "Your server is set up, but its address is not reachable yet. Wait a few minutes, then press Publish now.", up);
        });
    }

    private void Job(Func<Task> work)
    {
        if (Busy)
            return;
        Busy = true;
        Tell("Working...", true);
        _ = Task.Run(async () =>
        {
            try
            {
                await work();
            }
            catch (Exception e)
            {
                Plugin.Log?.Warning("Server: " + Hide(e.ToString()));
                Tell(e is InvalidDataException ? Hide(e.Message)
                    : e is TaskCanceledException ? "The server did not answer in time."
                    : "The server could not be reached. Check the address and your connection.", false);
            }
            finally
            {
                Busy = false;
            }

            if (Interlocked.Exchange(ref then, null) is { } next)
                p.Do(next);
        });
    }

    public void Test(Venue v)
    {
        var (server, owner) = (v.Server, v.Owner);
        Job(async () =>
        {
            using var r = await Http.GetAsync(Route(server) + "/");
            JsonElement j;
            try
            {
                j = JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement.Clone();
                if (j.GetProperty("venueTablet").GetInt32() != 1)
                    throw new JsonException();
            }
            catch (Exception e)when (e is JsonException or KeyNotFoundException or InvalidOperationException)
            {
                throw new InvalidDataException("Something answers there, but it is not a venue server.");
            }
            var o = j.GetProperty("owner").GetString() ?? "";
            var stamp = j.GetProperty("stamp").GetInt64();
            Version = j.TryGetProperty("version", out var ver) ? ver.GetInt32() : 0;
            Checked = true;
            if (o.Length == 0)
                Tell("The server runs, but its OWNER setting is empty. See the manual on how to fix that.", false);
            else if (o != owner)
                Tell("The server runs, but it has a different owner code. See the manual on how to fix that.", false);
            else
                Tell(stamp == 0 ? "Connected. Nothing has been published yet."
                    : $"Connected. Last published {When(stamp)}.", true);
        });
    }

    public void Publish(Venue v, string secret)
    {
        if (Busy)
            return;
        var before = p.Cfg.Published.GetValueOrDefault(v.Owner)?.Stamp ?? 0;
        string text;
        try
        {
            text = Pictures.Pack(v, secret);
        }
        catch (Exception e)
        {
            Plugin.Log?.Warning("Publish: " + Hide(e.ToString()));
            Tell("The venue could not be packed.", false);
            return;
        }

        var (server, owner, stamp, print) = (v.Server, v.Owner, v.Stamp, Print(v));
        p.Changed();
        Job(async () =>
        {
            var body = Encoding.ASCII.GetBytes(text);
            if (body.Length > Share.MaxFile)
                throw new InvalidDataException("The venue is too large. Use fewer pictures.");
            var hash = Convert.ToHexStringLower(SHA256.HashData(body));
            var time = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            using var q = new HttpRequestMessage(HttpMethod.Put, Route(server) + "/venue")
            {
                Content = new ByteArrayContent(body)
            };
            q.Headers.Add("x-stamp", stamp.ToString());
            q.Headers.Add("x-base", before.ToString());
            q.Headers.Add("x-time", time.ToString());
            q.Headers.Add("x-hash", hash);
            q.Headers.Add("x-sign",
                Convert.ToBase64String(
                Lock.Sign(Encoding.UTF8.GetBytes($"publish|{stamp}|{before}|{time}|{hash}"), secret)));
            using var r = await Http.SendAsync(q);
            var answer = await r.Content.ReadAsStringAsync();
            if (r.StatusCode == HttpStatusCode.Conflict)
            {
                Behind = true;
                throw new InvalidDataException(
                    "There is a version on the server that this tablet does not know, for example from another manager.");
            }
            if (!r.IsSuccessStatusCode)
                throw new InvalidDataException(
                    answer.Length is > 0 and < 200 ? answer : $"The server refused it ({(int)r.StatusCode}).");
            var told = JsonDocument.Parse(answer).RootElement.GetProperty("told").GetInt32();
            Behind = false;
            p.Do(() =>
            {
                p.Cfg.Published[owner] = new()
                {
                    Stamp = stamp,
                    Print = print
                };
                p.Changed();
                if (v.Npcs.Any(n => n.Pack != null) || p.Cfg.HadPacks)
                {
                    p.Cfg.HadPacks = true;
                    p.Packs.Tidy(v, secret);
                }
            });
            Tell($"Published. {(told == 0 ? "No guest tablets are connected right now." : told == 1 ? "1 guest tablet is connected and got it." : $"{told} guest tablets are connected and got it.")}", true);
        });
    }

    public void Take(Venue v)
    {
        var (server, owner, place) = (v.Server, v.Owner, v.Place);
        Job(async () =>
        {
            var n = await Get(server, default);
            if (n.Owner != owner || n.Place != place)
                throw new InvalidDataException("The server has a different venue.");
            p.Do(() =>
            {
                p.Refresh(n, true);
                p.Cfg.Published[owner] = new()
                {
                    Stamp = n.Stamp,
                    Print = Print(n)
                };
                p.Changed();
            });
            Behind = false;
            Tell("Loaded the version from the server.", true);
        });
    }

    public static string Print(Venue v)
    {
        var (s, pic) = (v.Stamp, v.Pictures);
        try
        {
            v.Stamp = 0;
            v.Pictures = null;
            return Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(v)))[..24];
        }
        finally
        {
            v.Stamp = s;
            v.Pictures = pic;
        }
    }

    public static string When(long stamp) => DateTimeOffset.FromUnixTimeSeconds(Math.Clamp(stamp, 0, 253402300799))
        .LocalDateTime.ToString("d MMM, HH:mm", System.Globalization.CultureInfo.InvariantCulture);
    public static string Hide(string s)
    {
        s = Regex.Replace(s, @"[a-z0-9-]+\.workers\.dev", "***.workers.dev", RegexOptions.IgnoreCase);
        return Regex.Replace(s, @"[\w.+-]+@[\w-]+(\.[\w-]+)+", "***@***");
    }

    public static bool Personal(string server) =>
        Regex.Match(server, @"^https://[a-z0-9-]+\.([a-z0-9-]+)\.workers\.dev$") is { Success: true } m && !Regex.IsMatch(m.Groups[1].Value, "^venue-[0-9a-f]{8}$");
}

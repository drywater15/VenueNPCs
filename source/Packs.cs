using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace VenueNpcs;

public sealed class Pack
{
    public string Meta { get; set; } = "";
    public List<PackFile> Files { get; set; } = [];
    public Dictionary<string, string> Swaps { get; set; } = [];
    public string Look { get; set; } = "";

    [System.Text.Json.Serialization.JsonIgnore] public long Size => Files.DistinctBy(f => f.H).Sum(f => f.S);
    [System.Text.Json.Serialization.JsonIgnore] public string Key => string.Join(' ', Files.Select(f => f.H)) + Meta + Swaps.Count;
}

public sealed class PackFile
{
    public string H { get; set; } = "";
    public string X { get; set; } = "";
    public long S { get; set; }
    public long R { get; set; }
    public List<string> G { get; set; } = [];

    [System.Text.Json.Serialization.JsonIgnore] public string File => H + X;
}

public sealed class Packs : IDisposable
{
    public const int Piece = 1_500_000, NeedsServer = 15;
    public const long MaxOne = 300_000_000, MaxAll = 10L * 1024 * 1024 * 1024;
    private static readonly string[] Endings =
        [".mdl", ".tex", ".mtrl", ".pap", ".tmb", ".avfx", ".atex", ".sklb", ".skp", ".phyb", ".pbd", ".eid", ".scd", ".shpk", ".kdb"];

    private readonly Plugin p;
    private readonly CancellationTokenSource end = new();
    private readonly ConcurrentDictionary<string, byte> have = new();
    private bool listed;
    private double next, retry;
    private string? working;

    public string Message { get; private set; } = "";
    public bool Good { get; private set; } = true;
    public bool Busy { get; private set; }
    public double Progress { get; private set; }
    public readonly HashSet<string> AsGuest = [];

    public Packs(Plugin plugin) => p = plugin;
    public void Dispose() => end.Cancel();

    private static string Dir => Path.Combine(Plugin.Pi.ConfigDirectory.FullName, "mods");
    public static string At(PackFile f) => Path.Combine(Dir, f.File);

    private void Tell(string s, bool good = true) => (Message, Good) = (s, good);
    public static string Mb(long b) => b == 0 ? "0 MB"
        : b >= 1L << 30 ? $"{b / (double)(1L << 30):0.0} GB"
        : b >= 10 << 20 ? $"{b >> 20} MB"
        : $"{Math.Max(.1, b / (double)(1 << 20)):0.0} MB";

    public static bool IsGamePath(string s) => s.Length is > 4 and < 260 && !s.Contains("..") && s[0] != '/'
        && !s.Any(c => c < ' ' || "\\:*?\"<>|".Contains(c)) && Endings.Contains(Path.GetExtension(s).ToLowerInvariant());

    public static Pack? Clean(Pack? k)
    {
        if (k == null)
            return null;
        k.Files = (k.Files ?? []).Where(f => f != null && f.H?.Length == 64 && f.H.All(char.IsAsciiHexDigitLower)
            && Endings.Contains(f.X) && f.S is > 0 and <= MaxOne && f.R is > 0 and <= MaxOne).Take(3000).ToList();
        foreach (var f in k.Files)
            f.G = (f.G ?? []).Where(g => g != null && IsGamePath(g) && Path.GetExtension(g).Equals(f.X, StringComparison.OrdinalIgnoreCase)).Take(60).ToList();
        k.Files.RemoveAll(f => f.G.Count == 0);
        k.Swaps = (k.Swaps ?? []).Where(x => IsGamePath(x.Key) && x.Value != null && IsGamePath(x.Value)).Take(500).ToDictionary(x => x.Key, x => x.Value);
        k.Meta = k.Meta is { Length: < 400_000 } m && m.All(c => char.IsAsciiLetterOrDigit(c) || c is '+' or '/' or '=') ? m : "";
        k.Look = Share.Text(k.Look, 64);
        return k.Files.Count + k.Swaps.Count == 0 && k.Meta.Length == 0 || k.Size > MaxAll ? null : k;
    }

    public static string LookOf(Npc n) =>
        Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { V = 2, n.Look, n.Idle, n.GreetMove, n.ByeMove, n.ShowWeapon })))[..16];

    public static long Used(Venue v, Npc? but = null, Pack? instead = null) =>
        v.Npcs.Select(n => n == but ? instead : n.Pack).OfType<Pack>().SelectMany(k => k.Files).DistinctBy(f => f.H).Sum(f => f.S);

    private void List()
    {
        if (listed)
            return;
        listed = true;
        try
        {
            if (Directory.Exists(Dir))
                foreach (var f in Directory.GetFiles(Dir))
                    have[Path.GetFileName(f)] = 0;
        }
        catch (Exception e)
        {
            Plugin.Log?.Debug(e, "Mod files");
        }
    }

    public long Kept()
    {
        try
        {
            return Directory.Exists(Dir) ? new DirectoryInfo(Dir).GetFiles().Sum(f => f.Length) : 0;
        }
        catch (IOException)
        {
            return 0;
        }
    }

    public bool Ready(Npc n)
    {
        List();
        return n.Pack is { } k && k.Files.All(f => have.ContainsKey(f.File));
    }

    public bool Wears(Venue v, Npc n) =>
        n.Pack != null && (p.Mine(v) ? AsGuest.Contains(n.Id) : p.Cfg.Packs.GetValueOrDefault(v.Owner)) && Ready(n);

    public bool Off(Venue v) => !p.Mine(v) && p.Cfg.Packs.TryGetValue(v.Owner, out var on) && !on;

    public bool Plain(Venue v, Npc n) => !Wears(v, n)
        && (p.Mine(v) ? n.Pack != null && AsGuest.Contains(n.Id) : Off(v) || n.Pack != null || n.ModsFrom.Length == 0);

    private List<PackFile> Missing(Venue v)
    {
        List();
        return v.Npcs.Where(n => n.Pack != null && (!p.Mine(v) || AsGuest.Contains(n.Id))).SelectMany(n => n.Pack!.Files)
            .Where(f => !have.ContainsKey(f.File)).DistinctBy(f => f.H).ToList();
    }

    public long Asks(Venue v) =>
        p.Mine(v) || !p.Inserted(v) || p.Cfg.Packs.ContainsKey(v.Owner) ? 0 : v.Npcs.Any(n => n.Pack != null) ? Math.Max(1, Missing(v).Sum(f => f.S)) : 0;

    public void Decide(Venue v, bool yes)
    {
        if (yes && v.Npcs.All(n => n.Pack == null))
            p.Cfg.Packs.Remove(v.Owner);
        else
            p.Cfg.Packs[v.Owner] = yes;
        p.Changed();
        retry = 0;
        Tell("");
        foreach (var n in v.Npcs)
            p.Reload(n);
    }

    public void Tick(Venue v)
    {
        if (p.Now < next)
            return;
        next = p.Now + 1;
        if (Busy || p.Now < retry || !p.Inserted(v) || !(p.Mine(v) || p.Cfg.Packs.GetValueOrDefault(v.Owner)))
            return;
        var files = Missing(v);
        if (files.Count == 0)
            return;
        working = v.Owner;
        var (server, need) = (v.Server, v.Npcs.Where(n => n.Pack != null).Select(n => n.Id).ToHashSet());
        Start(async stop =>
        {
            await Fetch(server, files, stop);
            Tell($"All mods are here, {Mb(files.Sum(f => f.S))}.");
            p.Do(() =>
            {
                if (p.Here is { } h && h.Owner == working)
                    foreach (var n in h.Npcs.Where(n => need.Contains(n.Id) && Wears(h, n)))
                        p.Reload(n);
            });
        }, () => retry = p.Now + 60);
    }

    public async Task Fetch(string server, List<PackFile> files, CancellationToken stop)
    {
        Directory.CreateDirectory(Dir);
        var room = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(Dir))!).AvailableFreeSpace;
        if (files.Sum(f => f.R) + 500_000_000 > room)
            throw new InvalidDataException($"There is not enough space on your disk. The mods need {Mb(files.Sum(f => f.R))}.");
        long done = 0;
        var all = Math.Max(1, files.Sum(f => f.S));
        await Parallel.ForEachAsync(files, new ParallelOptions { MaxDegreeOfParallelism = 3, CancellationToken = stop }, async (f, t) =>
        {
            for (var i = 0; ; i++)
            {
                long mine = 0;
                try
                {
                    await One(server, f, n =>
                    {
                        mine += n;
                        var now = Interlocked.Add(ref done, n);
                        Progress = Math.Min(1, now / (double)all);
                        Tell($"Downloading mods, {Mb(Math.Min(now, all))} of {Mb(all)}");
                    }, t);
                    return;
                }
                catch (Exception e) when (i < 2 && e is HttpRequestException or IOException)
                {
                    Interlocked.Add(ref done, -mine);
                    await Task.Delay(2000 * (i + 1), t);
                }
            }
        });
    }

    private async Task One(string server, PackFile f, Action<int> got, CancellationToken stop)
    {
        using var time = CancellationTokenSource.CreateLinkedTokenSource(stop);
        time.CancelAfter(TimeSpan.FromMinutes(20));
        using var r = await Live.Http.GetAsync(Live.Route(server) + "/mods/" + f.H, HttpCompletionOption.ResponseHeadersRead, time.Token);
        if (r.StatusCode == System.Net.HttpStatusCode.NotFound)
            throw new InvalidDataException("Some mods are not on the server anymore. The owner has to save them again.");
        r.EnsureSuccessStatusCode();
        var tmp = Path.Combine(Dir, f.H + ".part");
        try
        {
            string hash;
            await using (var o = File.Create(tmp))
            {
                using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                await using var net = new Counter(await r.Content.ReadAsStreamAsync(time.Token), got);
                await using var br = new BrotliStream(net, CompressionMode.Decompress);
                var buf = new byte[81920];
                long size = 0;
                for (int n; (n = await br.ReadAsync(buf, time.Token)) > 0;)
                {
                    if ((size += n) > f.R)
                        break;
                    sha.AppendData(buf, 0, n);
                    await o.WriteAsync(buf.AsMemory(0, n), time.Token);
                }
                hash = size == f.R ? Convert.ToHexStringLower(sha.GetHashAndReset()) : "";
            }
            if (hash != f.H)
                throw new InvalidDataException("A mod file arrived damaged, so it was not used.");
            File.Move(tmp, At(f), true);
            have[f.File] = 0;
        }
        finally
        {
            File.Delete(tmp);
        }
    }

    private sealed class Counter(Stream s, Action<int> got) : Stream
    {
        public override async ValueTask<int> ReadAsync(Memory<byte> b, CancellationToken t = default)
        {
            var n = await s.ReadAsync(b, t);
            got(n);
            return n;
        }
        public override int Read(byte[] b, int o, int c) => s.Read(b, o, c);
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override long Seek(long o, SeekOrigin w) => throw new NotSupportedException();
        public override void SetLength(long v) => throw new NotSupportedException();
        public override void Write(byte[] b, int o, int c) => throw new NotSupportedException();
        protected override void Dispose(bool all)
        {
            if (all)
                s.Dispose();
        }
    }

    public void Sweep(bool all = false)
    {
        if (Busy)
            return;
        var keep = all ? [] : p.Venues.SelectMany(v => v.Npcs).Where(n => n.Pack != null).SelectMany(n => n.Pack!.Files).Select(f => f.File).ToHashSet();
        try
        {
            if (Directory.Exists(Dir))
                foreach (var f in Directory.GetFiles(Dir).Where(f => !keep.Contains(Path.GetFileName(f))))
                    try
                    {
                        File.Delete(f);
                        have.TryRemove(Path.GetFileName(f), out _);
                    }
                    catch (IOException)
                    {
                    }
            if (Directory.Exists(Out))
                Directory.Delete(Out, true);
        }
        catch (Exception e)
        {
            Plugin.Log?.Debug(e, "Mod files");
        }
    }

    private static string Out => Path.Combine(Dir, "out");

    public sealed record Offer(string Npc, Pack Pack, long Upload, int Skipped);
    public Offer? Waiting { get; private set; }
    public void Cancel()
    {
        Waiting = null;
        Tell("");
    }

    public static (Dictionary<string, HashSet<string>> files, Dictionary<string, string> swaps, int odd) Sort(IEnumerable<(string real, string game)> used)
    {
        var (files, swaps, odd) = (new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase), new Dictionary<string, string>(), 0);
        foreach (var (r0, g0) in used)
        {
            var game = g0.Replace('\\', '/').ToLowerInvariant();
            var real = r0;
            if (real.StartsWith('|') && real.IndexOf('|', 1) is > 0 and var at)
                real = real[(at + 1)..];
            if (real.Replace('\\', '/').Equals(game, StringComparison.OrdinalIgnoreCase))
                continue;
            if (!IsGamePath(game))
                odd++;
            else if (Path.IsPathRooted(real) || real.Length > 1 && real[1] == ':')
            {
                if (!Path.GetExtension(real).Equals(Path.GetExtension(game), StringComparison.OrdinalIgnoreCase))
                    odd++;
                else
                    (files.TryGetValue(real, out var l) ? l : files[real] = []).Add(game);
            }
            else if (IsGamePath(real.Replace('\\', '/').ToLowerInvariant()))
                swaps[game] = real.Replace('\\', '/').ToLowerInvariant();
            else
                odd++;
        }

        return (files, swaps, odd);
    }

    public void Collecting() => Tell("Looking at what the NPC is wearing...");
    public void Say(string s, bool good = true) => Tell(s, good);

    public void Prepare(Venue v, Npc n, string secret, IEnumerable<(string real, string game)> used, string meta)
    {
        var (files, swaps, odd) = Sort(used);
        var (id, look, server) = (n.Id, LookOf(n), v.Server);
        Start(async stop =>
        {
            Waiting = null;
            Directory.CreateDirectory(Out);
            var list = new ConcurrentBag<PackFile>();
            var i = 0;
            await Parallel.ForEachAsync(files, new ParallelOptions { MaxDegreeOfParallelism = 3, CancellationToken = stop }, async (f, t) =>
            {
                var info = new FileInfo(f.Key);
                if (!info.Exists || info.Length is 0 or > MaxOne)
                    Interlocked.Increment(ref odd);
                else
                    list.Add(await Shrink(f.Key, f.Value, t));
                var k = Interlocked.Increment(ref i);
                Progress = k / (double)files.Count;
                Tell($"Packing file {k} of {files.Count}");
            });
            var pack = new Pack { Meta = meta, Swaps = swaps, Look = look, Files = list.GroupBy(f => f.File).Select(g =>
            {
                g.First().G = g.SelectMany(x => x.G).Distinct().Order().ToList();
                return g.First();
            }).OrderBy(f => f.H).ToList() };
            if (Clean(pack) == null)
                throw new InvalidDataException("This NPC does not wear any mods on your screen. Dress it first.");
            var there = await Ask(server, secret, new { has = pack.Files.Select(f => f.H) }, stop);
            Waiting = new(id, pack, pack.Files.Where(f => !there.Contains(f.H)).Sum(f => f.S), odd);
            Tell("");
        });
    }

    private static async Task<PackFile> Shrink(string path, HashSet<string> games, CancellationToken stop)
    {
        await using var s = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 20, true);
        var hash = Convert.ToHexStringLower(await SHA256.HashDataAsync(s, stop));
        s.Position = 0;
        var to = Path.Combine(Out, hash + ".br");
        if (!File.Exists(to))
        {
            var tmp = Path.Combine(Out, Guid.NewGuid().ToString("N"));
            await using (var o = File.Create(tmp))
            await using (var b = new BrotliStream(o, new BrotliCompressionOptions { Quality = 4 }))
                await s.CopyToAsync(b, stop);
            File.Move(tmp, to, true);
        }
        return new() { H = hash, X = Path.GetExtension(path).ToLowerInvariant(), R = s.Length, S = new FileInfo(to).Length, G = [.. games] };
    }

    public void Upload(Venue v, string secret)
    {
        if (Waiting is not { } w)
            return;
        var (server, owner, place) = (v.Server, v.Owner, v.Place);
        Start(async stop =>
        {
            var there = await Ask(server, secret, new { has = w.Pack.Files.Select(f => f.H) }, stop);
            var todo = w.Pack.Files.Where(f => !there.Contains(f.H)).ToList();
            var all = Math.Max(1, todo.Sum(f => f.S));
            long done = 0;
            var parts = todo.SelectMany(f => Enumerable.Range(0, (int)((f.S + Piece - 1) / Piece)).Select(n => (f, n)));
            await Parallel.ForEachAsync(parts, new ParallelOptions { MaxDegreeOfParallelism = 4, CancellationToken = stop }, async (x, t) =>
            {
                var (f, n) = x;
                var buf = new byte[Math.Min(Piece, f.S - (long)n * Piece)];
                await using (var s = File.OpenRead(Path.Combine(Out, f.H + ".br")))
                {
                    s.Position = (long)n * Piece;
                    await s.ReadExactlyAsync(buf, t);
                }
                var count = (f.S + Piece - 1) / Piece;
                for (var i = 0; ; i++)
                    try
                    {
                        await Send(HttpMethod.Put, server + "/mods/" + f.H, $"piece|{f.H}|{n}|{count}|{f.S}", secret, buf, t,
                            ("x-part", n.ToString()), ("x-parts", count.ToString()), ("x-size", f.S.ToString()));
                        break;
                    }
                    catch (HttpRequestException) when (i < 3)
                    {
                        await Task.Delay(1500 * (i + 1), t);
                    }

                var now = Interlocked.Add(ref done, buf.Length);
                Progress = now / (double)all;
                Tell($"Uploading, {Mb(now)} of {Mb(all)}");
            });
            if ((await Ask(server, secret, new { has = w.Pack.Files.Select(f => f.H) }, stop)).Count < w.Pack.Files.Count)
                throw new InvalidDataException("Some files did not arrive. Press Upload again, it only sends what is missing.");
            Waiting = null;
            p.Do(() =>
            {
                if (p.Venues.FirstOrDefault(x => x.Owner == owner && x.Place == place)?.Npcs.FirstOrDefault(x => x.Id == w.Npc) is not { } n)
                    return;
                n.Pack = w.Pack;
                p.Changed();
            });
            Tell("The mods are on your server. Publish the venue so your guests get them.");
            Directory.Delete(Out, true);
        });
    }

    public void Tidy(Venue v, string secret)
    {
        if (p.Live.Version < NeedsServer)
            return;
        var (server, keep) = (v.Server, v.Npcs.Where(n => n.Pack != null).SelectMany(n => n.Pack!.Files).Select(f => f.H).Distinct().ToList());
        if (!Busy && Waiting == null)
            Start(stop => Ask(server, secret, new { keep }, stop));
    }

    private static async Task<HashSet<string>> Ask(string server, string secret, object what, CancellationToken stop)
    {
        var a = await Send(HttpMethod.Post, server + "/mods", "mods", secret, JsonSerializer.SerializeToUtf8Bytes(what), stop);
        return JsonDocument.Parse(a).RootElement.GetProperty("has").EnumerateArray().Select(x => x.GetString()!).ToHashSet();
    }

    private static async Task<string> Send(HttpMethod how, string url, string what, string secret, byte[] body, CancellationToken stop, params (string k, string v)[] more)
    {
        var (time, hash) = (DateTimeOffset.UtcNow.ToUnixTimeSeconds(), Convert.ToHexStringLower(SHA256.HashData(body)));
        using var q = new HttpRequestMessage(how, Live.Route(url[..url.IndexOf("/mods", StringComparison.Ordinal)]) + url[url.IndexOf("/mods", StringComparison.Ordinal)..]);
        q.Content = new ByteArrayContent(body);
        q.Content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        q.Headers.Add("x-time", time.ToString());
        q.Headers.Add("x-hash", hash);
        q.Headers.Add("x-sign", Convert.ToBase64String(Lock.Sign(Encoding.UTF8.GetBytes($"{what}|{time}|{hash}"), secret)));
        foreach (var (k, v) in more)
            q.Headers.Add(k, v);
        using var r = await Live.Http.SendAsync(q, stop);
        var a = await r.Content.ReadAsStringAsync(stop);
        if ((int)r.StatusCode >= 500 && (int)r.StatusCode != 507)
            throw new HttpRequestException($"{(int)r.StatusCode}");
        if (!r.IsSuccessStatusCode)
            throw new InvalidDataException(r.StatusCode == System.Net.HttpStatusCode.NotFound ? "Your server needs an update first." : a.Length is > 0 and < 200 ? a : $"The server refused it ({(int)r.StatusCode}).");
        return a;
    }

    private void Start(Func<CancellationToken, Task> work, Action? failed = null)
    {
        if (Busy)
            return;
        Busy = true;
        Progress = 0;
        _ = Task.Run(async () =>
        {
            try
            {
                await work(end.Token);
            }
            catch (Exception e)
            {
                if (e is AggregateException { InnerException: { } i })
                    e = i;
                Plugin.Log?.Warning("Mods: " + Live.Hide(e.ToString()));
                Tell(e is InvalidDataException ? Live.Hide(e.Message)
                    : e is IOException or UnauthorizedAccessException ? "A file could not be read or written: " + Share.Text(e.Message, 120)
                    : "The server could not be reached. It will be tried again.", false);
                failed?.Invoke();
            }
            finally
            {
                Busy = false;
            }
        });
    }
}

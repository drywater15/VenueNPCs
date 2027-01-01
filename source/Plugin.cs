//Please do not reupload without explicit permission
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Configuration;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Game.Command;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;

namespace VenueNpcs;

[Serializable]
public sealed class Settings : IPluginConfiguration
{
    public int Version { get; set; } = 1;
    public bool On { get; set; } = true;
    public Theme? Own { get; set; }
    public Dictionary<string, string> Keys { get; set; } = [];
    public Dictionary<string, Sent> Published { get; set; } = [];
    public HashSet<string> Out { get; set; } = [];
    public Dictionary<string, string> Badges { get; set; } = [];
    public bool Handle { get; set; } = true;
    public bool Right { get; set; } = true;
    public float Height { get; set; } = .5f;
    public Dictionary<string, bool> Packs { get; set; } = [];
    public int ModLimit { get; set; } = 400;
    public bool HadPacks { get; set; }
    public int Han { get; set; }
    public int Step { get; set; }
    public string Bundled { get; set; } = "";
    public float Size { get; set; } = 1;
    public Dictionary<string, Guid> Mine { get; set; } = [];
    public List<string> Venues { get; set; } = [];
}

public sealed class Sent
{
    public long Stamp { get; set; }
    public string Print { get; set; } = "";
}

public readonly record struct Move(string Name, ushort Id, bool Loop);

public sealed class Plugin : IDalamudPlugin
{
    [PluginService] public static IDalamudPluginInterface Pi { get; private set; } = null!;
    [PluginService] public static IFramework Fw { get; private set; } = null!;
    [PluginService] public static IClientState Client { get; private set; } = null!;
    [PluginService] public static IObjectTable Objects { get; private set; } = null!;
    [PluginService] public static ICondition Cond { get; private set; } = null!;
    [PluginService] public static ICommandManager Commands { get; private set; } = null!;
    [PluginService] public static IDataManager Data { get; private set; } = null!;
    [PluginService] public static IGameGui Gui { get; private set; } = null!;
    [PluginService] public static ITextureProvider Textures { get; private set; } = null!;
    [PluginService] public static ITextureReadbackProvider Readback { get; private set; } = null!;
    [PluginService] public static IPluginLog Log { get; private set; } = null!;

#if GUEST
    public const bool Admin = false;
    public const string Command = "/vgta", Title = "Venue Guest Tablet";
#else
    public const bool Admin = true;
    public const string Command = "/vata", Title = "Venue Admin Tablet";
#endif

    public readonly Settings Cfg;
    public List<(string Name, ushort World)> Near { get; private set; } = [];
    public bool Twin { get; private set; }

    private double twinAt;
    public readonly List<Venue> Venues = [];
    public readonly Dictionary<ulong, (string Name, double Since, double Last)> Around = [];
    private double? arrived;
    public readonly Dictionary<string, Actor> Actors = [];
    private readonly Dictionary<string, Speaker> speakers = [];
    public readonly Dictionary<string, Circle> Circles = [];
    private float doorSize = 3f; // this is useless, remove it later
    public void Forget()
    {
        foreach (var c in Circles.Values)
            c.Forget();
    }

    public readonly List<Move> Moves = [];
    public string? Place { get; private set; }
    public Venue? Here { get; private set; }

    public bool Quick;
    public double Now => Environment.TickCount64 / 1000.0;

    private readonly ConcurrentQueue<Action> todo = new();
    public readonly Mods Mods;
    public readonly Live Live;
    public readonly Packs Packs;
    public bool Unpublished { get; private set; }

    private readonly Window window;
    private double settled, saveAt, nextTick, nearAt;
    private bool faulted;

    public Plugin()
    {
        Cfg = Pi.GetPluginConfig() as Settings ?? Old.Settings() ?? new Settings();
        foreach (var c in Cfg.Venues)
            try
            {
                Venues.Add(Share.Unpack(c, true));
            }
            catch (Exception e)
            {
                Log.Warning(e, "A saved venue could not be read");
            }
        if (Cfg.Step < 1)
        {
            if (Admin)
                foreach (var v in Venues.Where(v => v.Owner.Length == 0))
                    Claim(v);
            Cfg.Step = 1;
            saveAt = Now + 1;
        }
        LoadMoves();
        Mods = new Mods(this);
        Live = new Live(this);
        Packs = new Packs(this);
        window = new Window(this);
        if (!Admin)
            Do(TakeBundled);
        Commands.AddHandler(
            Command, new CommandInfo((_, _) => window.Toggle()) { HelpMessage = "Open the tablet" });
        Pi.UiBuilder.Draw += window.Draw;
        Pi.UiBuilder.OpenMainUi += window.Show;
        Pi.UiBuilder.OpenConfigUi += window.Show;
        Fw.Update += Update;
    }

    private void LoadMoves()
    {
        foreach (var e in Data.GetExcelSheet<Lumina.Excel.Sheets.Emote>())
        {
            var n = e.Name.ExtractText();
            if (n.Length == 0 || e.ActionTimeline.Count == 0)
                continue;
            var t = e.ActionTimeline[0];
            if (t.RowId is 0 or > ushort.MaxValue || !t.IsValid)
                continue;
            Moves.Add(new(n, (ushort)t.RowId, t.Value.IsLoop));
        }
        foreach (var a in Data.GetExcelSheet<Lumina.Excel.Sheets.ActionTimeline>())
        {
            var k = a.Key.ExtractText();
            if (a.RowId is > 0 and <= ushort.MaxValue && k.StartsWith("emote/pose", StringComparison.Ordinal)
                && k.EndsWith("_loop", StringComparison.Ordinal))
                Moves.Add(new("Pose: " + k["emote/".Length..^"_loop".Length], (ushort)a.RowId, true));
        }

        Moves.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
    }

    public bool Allowed(ushort id) => id == 0 || Moves.Any(m => m.Id == id);
    public string MoveName(ushort id, string none) => id == 0 ? none
        : Moves.FirstOrDefault(m => m.Id == id).Name ?? $"#{id}";

    public void Reload(Npc n) => Do(() =>
    {
        if (!Actors.Remove(n.Id, out var a))
            return;
        a.Remove();
        rest[n.Id] = Now + 1.2;
    });
    private readonly Dictionary<string, double> rest = [];
    public string WorldName(ushort id) => Data?.GetExcelSheet<Lumina.Excel.Sheets.World>()
        .GetRowOrDefault(id)?.Name.ExtractText() ?? "?";

    public ushort WorldId(string name) => (ushort)Data.GetExcelSheet<Lumina.Excel.Sheets.World>()
        .FirstOrDefault(w => w.IsPublic && w.Name.ExtractText().Equals(name, StringComparison.OrdinalIgnoreCase))
        .RowId;
    public (string Name, ushort World) Me { get; private set; }

    public bool IsHere(Person x) => Near.Contains((x.Name, x.World));

    public void Do(Action a) => todo.Enqueue(a);
    public void Changed() => saveAt = Now + 1;

    public void Save()
    {
        saveAt = 0;
        Cfg.Venues = Venues.Select(Share.Pack).ToList();
        Pi.SavePluginConfig(Cfg);
        Check();
    }

    private void Check() => Unpublished = Here is { } v && Mine(v) && v.Server.Length > 0
        && Cfg.Published.GetValueOrDefault(v.Owner)?.Print != Live.Print(v);

    public Venue Create()
    {
        var v = new Venue
        {
            Place = Place!,
            Look = new Theme
            {
                V = 2
            }
        };
        Claim(v);
        Venues.Add(v);
        Here = v;
        Forget();
        Changed();
        return v;
    }

    public bool Mine(Venue v) => v.Owner.Length > 0 && Cfg.Keys.ContainsKey(v.Owner);

    private void Claim(Venue v)
    {
        var (open, secret) = Lock.New();
        v.Owner = open;
        Cfg.Keys[open] = secret;
    }

    public string? Notice { get; private set; }

    public void Import(Venue v)
    {
        if (Lock.Refuse(Venues.FirstOrDefault(x => x.Place == v.Place), v) is { } no)
        {
            Notice = no;
            return;
        }
        Notice = null;
        Unpack(v);
        Venues.RemoveAll(x => x.Place == v.Place);
        Venues.Add(v);
        Place = null;
        Changed();
    }

    public bool Inserted(Venue v) => v.Server.Length > 0 && v.Owner.Length > 0 && !Cfg.Out.Contains(v.Place);

    public void Insert(Venue v, bool on)
    {
        if (on)
            Cfg.Out.Remove(v.Place);
        else
            Cfg.Out.Add(v.Place);
        Changed();
    }

    public void Refresh(Venue v, bool force = false)
    {
        var i = Venues.FindIndex(x => x.Place == v.Place && x.Owner == v.Owner);
        if (i < 0)
            return;
        var old = Venues[i];
        if (!force && (v.Stamp <= old.Stamp || Mine(old) || !Inserted(old)))
            return;
        Unpack(v);
        Venues[i] = v;
        Changed();
        if (Here != old)
            return;
        Here = v;
        static string Face(Npc n) =>
            System.Text.Json.JsonSerializer.Serialize(
            new { n.Name, n.X, n.Y, n.Z, n.Turn, n.Idle, n.ShowWeapon, n.Look, n.ModsFrom, n.ModsWorld, Pack = n.Pack?.Key });
        foreach (var (id, a) in Actors.ToList())
            if (v.Npcs.FirstOrDefault(n => n.Id == id) is not { } n || Face(n) != Face(a.Def))
            {
                a.Remove();
                Actors.Remove(id);
            }
    }

    private void Unpack(Venue v)
    {
        Pictures.Unload(v);
        foreach (var n in v.Npcs)
        {
            if (!Allowed(n.Idle))
                n.Idle = 0;
            if (!Allowed(n.GreetMove))
                n.GreetMove = 0;
            if (!Allowed(n.ByeMove))
                n.ByeMove = 0;
        }
        foreach (var r in v.Regulars)
            if (!Allowed(r.Move))
                r.Move = 0;
    }

    private void TakeBundled()
    {
        try
        {
            var f = System.IO.Path.Combine(Pi.AssemblyLocation.DirectoryName!, Tablet.VenueFile);
            if (!System.IO.File.Exists(f) || new System.IO.FileInfo(f).Length > Share.MaxFile)
                return;
            var text = System.IO.File.ReadAllText(f);
            var id = Convert.ToHexString(
                System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(text)))[..16];
            if (id == Cfg.Bundled)
                return;
            Import(Share.Unpack(text));
            Cfg.Bundled = id;
            Save();
        }
        catch (Exception e)
        {
            Log.Warning(e, "The venue that came with this tablet could not be read");
        }
    }

    private static readonly Theme plain = new();
    public Theme Look => Here?.Look ?? (Venues.Count == 1 ? Venues[0].Look : plain);

    public void Forget(Venue v)
    {
        Venues.Remove(v);
        Packs.Sweep();
        if (Here == v)
            Place = null;
        Changed();
    }

    private bool Ready() => !faulted && Client.IsLoggedIn && Objects.LocalPlayer is { } me && me.Address != 0
        && !Cond[ConditionFlag.BetweenAreas] && !Cond[ConditionFlag.BetweenAreas51]
        && !Cond[ConditionFlag.OccupiedInCutSceneEvent] && !Cond[ConditionFlag.WatchingCutscene] && !Client.IsGPosing;

    private void Update(IFramework f)
    {
        try
        {
            while (todo.TryDequeue(out var a))
                a();
            if (saveAt > 0 && Now > saveAt)
                Save();
            if (!Admin && Now > twinAt)
            {
                twinAt = Now + 3;
                Twin = Pi.InstalledPlugins.Any(
                    x => x is { InternalName: "VenueAdmin" or "VenueNpcs", IsLoaded: true });
            }
            if (Now > nearAt && Objects.LocalPlayer != null)
            {
                nearAt = Now + 1;
                Me = (Objects.LocalPlayer.Name.TextValue, (ushort)Objects.LocalPlayer.HomeWorld.RowId);
                Near = Objects.PlayerObjects.OfType<IPlayerCharacter>()
                    .Select(x => (x.Name.TextValue, (ushort)x.HomeWorld.RowId)).Distinct().ToList();
            }
            if (Twin || !Client.IsLoggedIn)
                Live.Follow(null);
            if (Twin || !Ready())
            {
                Clear();
                settled = Now + 1.5;
                return;
            }
            if (Now < settled)
                return;

            var place = Actor.Where(Client.TerritoryType);
            if (place != Place)
            {
                Clear();
                Place = place;
                Here = place == null ? null : Venues.FirstOrDefault(v => v.Place == place);
                Check();
                arrived = null;
                Around.Clear();
                foreach (var c in Circles.Values)
                    c.Restart();
            }
            Live.Follow(Here != null && Inserted(Here) ? Here : null, Here != null && Mine(Here) ? Cfg.Keys[Here.Owner] : null);
            if (Here != null)
                Packs.Tick(Here);
            if (Here is not { } v2 || !Cfg.On)
            {
                Clear();
                return;
            }

            foreach (var id in Actors.Keys.Where(k => v2.Npcs.All(n => n.Id != k || !n.Show)).ToList())
            {
                Actors[id].Remove();
                Actors.Remove(id);
            }
            foreach (var n in v2.Npcs.Where(n => n.Show && Now >= rest.GetValueOrDefault(n.Id)))
            {
                if (!Actors.TryGetValue(n.Id, out var a))
                {
                    var taken = Actors.Values.Select(x => x.Identity).Append(Objects.LocalPlayer!.Name.TextValue).ToList();
                    Actors[n.Id] = a = new Actor(n, Share.Identity(n.Name, taken), Mods);
                }
                if (!a.Exists)
                {
                    a.Spawn();
                    if (a.Exists)
                        break;
                }
            }

            foreach (var a in Actors.Values)
                a.Update();
            Mods.Watch(Actors.Values);
            Mods.Step(Actors);
            if (Now >= nextTick)
            {
                nextTick = Now + 0.1;
                Guests(v2);
            }
        }
        catch (Exception e)
        {
            Log.Error(e, "Stopped after an error");
            faulted = true;
            Problem = e.Message;
            try
            {
                Clear();
            }
            catch (Exception x)
            {
                Log.Error(x, "clean-up");
            }
        }
    }

    public string? Problem { get; private set; }

    public void Restart()
    {
        faulted = false;
        Problem = null;
    }

    private void Guests(Venue v)
    {
        arrived ??= Now;
        var seen = new List<Seen>();
        for (var i = 0; i < 200; i++)
            if (Objects[i] is IPlayerCharacter p && p.EntityId is not 0 and not 0xE0000000)
            {
                var n = p.Name.TextValue;
                if (v.Staff.Any(s => s.Equals(n, StringComparison.OrdinalIgnoreCase))
                    || v.People.Any(x => x.Name == n && x.World == p.HomeWorld.RowId))
                    continue;
                seen.Add(new(p.EntityId, n, p.Position, i == 0 || Now - arrived > 6));
                Around[p.EntityId] = (n, Around.TryGetValue(p.EntityId, out var old) ? old.Since : Now, Now);
            }

        foreach (var k in Around.Where(x => Now - x.Value.Last > 2).Select(x => x.Key).ToList())
            Around.Remove(k);
        var unit = Quick ? 1 : 60;
        var time = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        Regular? Reg(string? name) => name == null ? null : v.Regulars.FirstOrDefault(r => r.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        foreach (var n in v.Npcs.Where(n => n.Talks && n.Show))
        {
            if (!speakers.TryGetValue(n.Id, out var s))
                speakers[n.Id] = s = new Speaker();
            if (!Circles.TryGetValue(n.Id, out var c))
                Circles[n.Id] = c = new Circle();
            var greets = n.Way != 2;
            s.Add(c.Tick(Now, seen, n.Area, n.AreaSize, greets ? n.Stay * unit : null, n.Again * unit,
                n.Quiet * unit / 60, n.Linger), Now);
            if (!Actors.TryGetValue(n.Id, out var a) || !a.Live)
                continue;
            var line = greets
                ? s.Next(Now, n.Id, time / 86400, n.Greet, n.GreetMany, n.Bye, n.ByeMany, (who, k) => k == Say.Greet ? Reg(who)?.Greet : Reg(who)?.Bye)
                : s.Next(Now, n.Id, time / 3600, n.Chats, [], [], []);
            if (line is { } l)
                a.Say(l.text, l.seconds,
                    l.kind == Say.Greet ? (Reg(l.regular)?.Move is > 0 and var m ? m : n.GreetMove) : n.ByeMove);
        }
    }

    public void Try(Npc n, Say kind) => Do(() =>
    {
        if (!Actors.TryGetValue(n.Id, out var a))
            return;
        var line = (n.Way == 2 ? n.Chats.OrderBy(_ => Random.Shared.Next()) : (IEnumerable<string>)(kind == Say.Greet ? n.Greet : n.Bye)).FirstOrDefault(l => l.Trim().Length > 0);
        if (line == null)
            return;
        var text = Speaker.Fill(line, [Objects.LocalPlayer?.Name.TextValue ?? "Guest"]);
        a.Say(text, Speaker.Seconds(text), kind == Say.Greet ? n.GreetMove : n.ByeMove);
    });

    public void Try(Regular r, Say kind) => Do(() =>
    {
        var n = Here?.Npcs.FirstOrDefault(x => x.Talks && x.Way != 2 && Actors.TryGetValue(x.Id, out var b) && b.Live);
        var line = (kind == Say.Greet ? r.Greet : r.Bye).FirstOrDefault(l => l.Trim().Length > 0);
        if (n == null || line == null)
            return;
        var text = Speaker.Fill(line, [r.Name]);
        Actors[n.Id].Say(text, Speaker.Seconds(text), kind == Say.Greet ? (r.Move > 0 ? r.Move : n.GreetMove)
            : n.ByeMove);
    });

    private void Clear()
    {
        foreach (var a in Actors.Values)
            a.Remove();
        Actors.Clear();
        foreach (var s in speakers.Values)
            s.Clear();
    }

    public void Dispose()
    {
        Fw.Update -= Update;
        Pi.UiBuilder.Draw -= window.Draw;
        Pi.UiBuilder.OpenMainUi -= window.Show;
        Pi.UiBuilder.OpenConfigUi -= window.Show;
        Commands.RemoveHandler(Command);
        if (saveAt > 0)
            Save();
        if (Fw.IsInFrameworkUpdateThread)
            Clear();
        else
            Fw.RunOnFrameworkThread(Clear).Wait(2000);
        Packs.Dispose();
        Live.Dispose();
        Mods.Dispose();
        window.Dispose();
    }
}

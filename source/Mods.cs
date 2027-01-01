using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Game.ClientState.Objects.SubKinds;
using Dalamud.Plugin.Ipc;

namespace VenueNpcs;

public sealed class Mods : IDisposable
{
    private readonly Plugin p;
    private readonly ICallGateSubscriber<Dictionary<Guid, string>> list;
    private readonly ICallGateSubscriber<int, (bool, bool, (Guid, string))> get;
    private readonly ICallGateSubscriber<int, Guid?, bool, bool, (int, (Guid, string)? )> set;
    private readonly ICallGateSubscriber<Guid, int, bool, int> lend;
    private readonly ICallGateSubscriber<string, string, (int, Guid)> make;
    private readonly ICallGateSubscriber<Guid, int> drop;
    private readonly ICallGateSubscriber<string, Guid, Dictionary<string, string>, string, int, int> add;
    private readonly ICallGateSubscriber<ushort[], Dictionary<string, HashSet<string>>?[]> uses;
    private readonly ICallGateSubscriber<int, string> meta;
    private readonly ICallGateSubscriber<string, int, string> ask;
    private readonly ICallGateSubscriber<nint, string, string, object?> resolved;
    private readonly Dictionary<string, (Guid id, string key)> packed = [];
    private readonly ICallGateSubscriber<nint, int, object?> redrawn;
    private readonly ConcurrentDictionary<int, double> changed = new();
    private readonly HashSet<string> own = [], lent = [];
    public readonly Dictionary<string, (string Text, bool Good)> Notes = [];
    private Dictionary<Guid, string> cache = [];
    private double cacheAt, nextLook;
    private readonly HashSet<string> waiting = [];

    public Mods(Plugin plugin)
    {
        p = plugin;
        var pi = Plugin.Pi;
        list = pi.GetIpcSubscriber<Dictionary<Guid, string>>("Penumbra.GetCollections.V5");
        get = pi.GetIpcSubscriber<int, (bool, bool, (Guid, string))>("Penumbra.GetCollectionForObject.V5");
        set = pi.GetIpcSubscriber<int, Guid?, bool, bool,
            (int, (Guid, string)? )>("Penumbra.SetCollectionForObject.V5");
        lend = pi.GetIpcSubscriber<Guid, int, bool, int>("Penumbra.AssignTemporaryCollection.V5");
        make = pi.GetIpcSubscriber<string, string, (int, Guid)>("Penumbra.CreateTemporaryCollection.V6");
        drop = pi.GetIpcSubscriber<Guid, int>("Penumbra.DeleteTemporaryCollection.V5");
        redrawn = pi.GetIpcSubscriber<nint, int, object?>("Penumbra.GameObjectRedrawn");
        redrawn.Subscribe(OnRedrawn);
        add = pi.GetIpcSubscriber<string, Guid, Dictionary<string, string>, string, int, int>("Penumbra.AddTemporaryMod.V5");
        uses = pi.GetIpcSubscriber<ushort[], Dictionary<string, HashSet<string>>?[]>("Penumbra.GetGameObjectResourcePaths.V5");
        ask = pi.GetIpcSubscriber<string, int, string>("Penumbra.ResolveGameObjectPath");
        meta = pi.GetIpcSubscriber<int, string>("Penumbra.GetMetaManipulations.V5");
        resolved = pi.GetIpcSubscriber<nint, string, string, object?>("Penumbra.GameObjectResourcePathResolved");
        resolved.Subscribe(OnAnimation);
    }

    private void OnRedrawn(nint _, int index)
    {
        if (index is >= 0 and < 200)
            changed[index] = p.Now + 2;
    }

    public Dictionary<Guid, string> Collections()
    {
        if (p.Now < cacheAt)
            return cache;
        cacheAt = p.Now + 5;
        try
        {
            cache = list.InvokeFunc();
        }
        catch (Exception)
        {
            cache = [];
        }

        return cache;
    }

    private static int Find(string name, ushort world)
    {
        if (name.Length == 0)
            return -1;
        for (var i = 0; i < 200; i++)
            if (Plugin.Objects[i] is IPlayerCharacter c && c.HomeWorld.RowId == world && c.Name.TextValue == name)
                return i;
        return -1;
    }

    public bool Apply(Actor a)
    {
        var n = a.Def;
        waiting.Remove(n.Id);
        try
        {
            var idx = a.Index;
            if (idx < 0)
                return false;
            anims[a.Address] = new();
            if (p.Cfg.Mine.TryGetValue(n.Id, out var mine) && !p.Packs.AsGuest.Contains(n.Id))
            {
                Unlend(a, idx);
                return Own(a, idx, mine, Collections().GetValueOrDefault(mine, "your collection"));
            }
            if (p.Here is { } here && p.Packs.Wears(here, n))
                return Dress(a, idx, n.Pack!);
            if (p.Here is { } venue && p.Packs.Plain(venue, n))
                return Bare(a, idx);
            Undress(a);

            if (n.ModsFrom.Length == 0)
            {
                Unlend(a, idx);
                Notes.Remove(n.Id);
                return true;
            }
            var who = Find(n.ModsFrom, n.ModsWorld);
            if (who < 0)
            {
                Unlend(a, idx);
                waiting.Add(n.Id);
                Notes[n.Id] = ($"Waiting for {n.ModsFrom} to be in the room", false);
                return true;
            }
            var (_, _, (id, name)) = get.InvokeFunc(who);
            if (lend.InvokeFunc(id, idx, true) is 0 or 1)
            {
                lent.Add(a.Identity);
                var same = n.Look is { } l && Actor.Capture(who) is { } now && Share.SameOutfit(now, l);
                Notes[n.Id] = same ? ($"Wearing {n.ModsFrom}'s mods", true)
                    : ($"{n.ModsFrom} is here, but wearing something else", false);
                return true;
            }

            Unlend(a, idx);
            if (who == 0)
                return Own(a, idx, id, name);
            waiting.Add(n.Id);
            Notes[n.Id] = ($"{n.ModsFrom} is here, but not synced with you", false);
            return true;
        }
        catch (Exception e)
        {
            if (n.ModsFrom.Length > 0 || p.Cfg.Mine.ContainsKey(n.Id))
                Notes[n.Id] = ("Penumbra did not answer. Is it installed and enabled?", false);
            Plugin.Log.Debug(e, "Penumbra");
            return true;
        }
    }

    private bool Dress(Actor a, int idx, Pack k)
    {
        Undress(a);
        var (ec, id) = make.InvokeFunc("VenueNpcs", "Venue NPC " + a.Def.Name);
        if (ec != 0 || id == Guid.Empty)
        {
            Notes[a.Def.Id] = ($"Penumbra refused (code {ec})", false);
            return true;
        }
        packed[a.Identity] = (id, k.Key);
        var paths = new Dictionary<string, string>(k.Swaps);
        foreach (var f in k.Files)
            foreach (var g in f.G)
                paths[g] = Packs.At(f);
        var e1 = add.InvokeFunc("VenueNpcs", id, paths, k.Meta, 0);
        var e2 = lend.InvokeFunc(id, idx, true);
        var ok = e1 is 0 or 1 && e2 is 0 or 1;
        Notes[a.Def.Id] = ok ? ("Wearing the mods from the server", true) : ($"Penumbra refused (code {(e1 is 0 or 1 ? e2 : e1)})", false);
        return true;
    }

    private bool Bare(Actor a, int idx)
    {
        Undress(a);
        lent.Remove(a.Identity);
        waiting.Remove(a.Def.Id);
        var (ec, id) = make.InvokeFunc("VenueNpcs", "Venue NPC " + a.Def.Name);
        if (ec != 0 || id == Guid.Empty)
            return true;
        packed[a.Identity] = (id, "");
        lend.InvokeFunc(id, idx, true);
        Notes[a.Def.Id] = ("No mods", true);
        return true;
    }

    private void Undress(Actor a)
    {
        if (packed.Remove(a.Identity, out var x))
            drop.InvokeFunc(x.id);
    }

    private readonly ConcurrentDictionary<nint, ConcurrentDictionary<string, string>> anims = new();

    private void OnAnimation(nint who, string game, string real)
    {
        if (anims.TryGetValue(who, out var l) && (game.EndsWith(".pap") || game.EndsWith(".tmb")) && l.Count < 200)
            l[game] = real;
    }

    public List<(string Game, string? File)> Animations(Actor a) =>
        !anims.TryGetValue(a.Address, out var l) ? [] : l.Where(x => x.Key.Contains("/emote") || Modded(x.Value) != null)
            .Select(x => (x.Key, Modded(x.Value))).OrderBy(x => x.Item2 == null).ThenBy(x => x.Key).ToList();

    private static string? Modded(string real)
    {
        if (real.StartsWith('|') && real.IndexOf('|', 1) is > 0 and var at)
            real = real[(at + 1)..];
        return System.IO.Path.IsPathRooted(real) || real.Length > 1 && real[1] == ':' ? real.Replace('\\', '/') : null;
    }

    private readonly ConcurrentDictionary<(nint who, string game), string> seen = new();
    private Npc? target;
    private double until;
    private int stage;
    public bool Collecting => target != null;

    public void Collect(Npc n)
    {
        if (target != null || p.Packs.Busy)
            return;
        seen.Clear();
        resolved.Subscribe(OnResolved);
        p.Packs.AsGuest.Remove(n.Id);
        p.Packs.Collecting();
        (target, stage, until) = (n, 0, p.Now + 30);
        p.Reload(n);
    }

    private void OnResolved(nint who, string game, string real) => seen[(who, game)] = real;

    public void Step(IReadOnlyDictionary<string, Actor> actors)
    {
        if (target is not { } n)
            return;
        var a = actors.GetValueOrDefault(n.Id);
        if (stage == 0 && a is { Live: true })
            (stage, until) = (1, p.Now + 2.5);
        else if (stage > 0 && a is not { Live: true } || stage == 0 && p.Now > until)
            Stop("The NPC did not show up. Make sure it is visible and NPCs are turned on.");
        else if (stage > 0 && p.Now > until)
        {
            stage++;
            until = p.Now + 3;
            if (stage == 2 && n.GreetMove != 0)
                a!.Move(n.GreetMove);
            else if (stage == 3 && n.ByeMove != 0)
                a!.Move(n.ByeMove);
            else if (stage < 4)
                until = 0;
            else
                Finish(n, a!);
        }
    }

    public static List<string> Files(Npc n)
    {
        var l = new List<string>();
        var c = n.Look?.Customize ?? [];
        var bodies = new HashSet<int> { 101, 201 };
        if (c.Length == 26 && c[0] is > 0 and < 9)
        {
            var r = c[0] switch
            {
                1 => c[4] == 2 ? 3 : 1,
                2 => 5,
                3 => 11,
                4 => 7,
                5 => 9,
                var x => x * 2 + 1
            };
            bodies.Add((r + (c[1] == 1 ? 1 : 0)) * 100 + 1);
        }
        else
            bodies.UnionWith(Enumerable.Range(1, 18).Select(x => x * 100 + 1));

        foreach (var id in new[] { n.Idle, n.GreetMove, n.ByeMove }.Where(x => x != 0).Distinct())
        {
            var key = Plugin.Data.GetExcelSheet<Lumina.Excel.Sheets.ActionTimeline>().GetRowOrDefault(id)?.Key.ExtractText();
            if (string.IsNullOrEmpty(key))
                continue;
            l.Add($"chara/action/{key}.tmb");
            l.AddRange(bodies.Select(b => $"chara/human/c{b:0000}/animation/a0001/bt_common/{key}.pap"));
        }
        return l;
    }

    private void Finish(Npc n, Actor a)
    {
        try
        {
            var used = (uses.InvokeFunc([(ushort)a.Index]).FirstOrDefault() ?? []).SelectMany(x => x.Value.Select(g => (x.Key, g)))
                .Concat(seen.Where(x => x.Key.who == a.Address).Select(x => (x.Value, x.Key.game))).Distinct().ToList();
            foreach (var g in Files(n))
                used.Add((ask.InvokeFunc(g, a.Index), g));
            var m = meta.InvokeFunc(a.Index);
            Stop(null);
            if (p.Here is { } v && p.Mine(v))
                p.Packs.Prepare(v, n, p.Cfg.Keys[v.Owner], used, m);
        }
        catch (Exception e)
        {
            Plugin.Log.Warning(e, "Penumbra");
            Stop("Penumbra did not answer. Is it installed and enabled?");
        }
    }

    private void Stop(string? why)
    {
        target = null;
        resolved.Unsubscribe(OnResolved);
        if (why != null)
            p.Packs.Say(why, false);
    }

    private bool Own(Actor a, int idx, Guid id, string name)
    {
        var ec = set.InvokeFunc(idx, id, true, true).Item1;
        var ok = ec is 0 or 1;
        if (ok)
            own.Add(a.Identity);
        Notes[a.Def.Id] = ok ? ($"Wearing your collection \"{name}\"", true)
            : (ec == 2 ? "That collection no longer exists" : $"Penumbra refused (code {ec})", false);
        return ok;
    }

    // this works I guess
    private void Unlend(Actor a, int idx)
    {
        if (!lent.Remove(a.Identity))
            return;
        var (ec, id) = make.InvokeFunc("VenueNpcs", "VenueNpcs");
        if (ec != 0 || id == Guid.Empty)
            return;
        try
        {
            lend.InvokeFunc(id, idx, true);
        }
        finally
        {
            drop.InvokeFunc(id);
        }
    }

    public void Release(Actor a)
    {
        try
        {
            var idx = a.Index;
            anims.TryRemove(a.Address, out _);
            if (idx < 0)
                return;
            Undress(a);
            Unlend(a, idx);
            if (own.Remove(a.Identity))
                set.InvokeFunc(idx, null, false, true);
        }
        catch (Exception e)
        {
            Plugin.Log.Debug(e, "Penumbra");
        }
    }

    public void Watch(IEnumerable<Actor> actors)
    {
        if (p.Now < nextLook)
            return;
        nextLook = p.Now + 1;
        var due = changed.Where(c => c.Value <= p.Now).Select(c => c.Key).ToHashSet();
        foreach (var d in due)
            changed.TryRemove(d, out _);
        foreach (var a in actors)
        {
            var n = a.Def;
            if (!a.Live || n.ModsFrom.Length == 0 || n.Look is not { } look || p.Cfg.Mine.ContainsKey(n.Id) || packed.ContainsKey(a.Identity))
                continue;
            var who = Find(n.ModsFrom, n.ModsWorld);
            if (who < 0)
                continue;
            var again = due.Contains(who);
            if (!again && waiting.Contains(n.Id))
                try
                {
                    again = who == 0 || lend.InvokeFunc(get.InvokeFunc(who).Item3.Item1, a.Index, true) is 0 or 1;
                    if (again && who != 0)
                        lent.Add(a.Identity);
                }
                catch (Exception)
                {
                    continue;
                }
            if (!again)
                continue;
            if (Actor.Capture(who) is not { } now || !Share.SameOutfit(now, look))
            {
                waiting.Remove(n.Id);
                Notes[n.Id] = ($"{n.ModsFrom} is wearing something else, so this NPC was left as it is", false);
                continue;
            }
            p.Reload(n);
        }
    }

    public void Dispose()
    {
        redrawn.Unsubscribe(OnRedrawn);
        resolved.Unsubscribe(OnAnimation);
        if (target != null)
            Stop(null);
    }
}

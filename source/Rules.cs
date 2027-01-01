using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace VenueNpcs;

public enum Say
{
    Greet,
    Bye
}

public readonly record struct Seen(ulong Id, string Name, Vector3 Pos, bool Fresh = true);
public readonly record struct Event(Say Kind, ulong Id, string Name);

public sealed class Circle
{
    public const float Edge = 0.5f;
    public const float Height = 3f;
    public const double Away = 60;
    private sealed class One
    {
        public double Last = double.NegativeInfinity;
        public double? Since, Spoke, Known;
        public bool Done;
    }

    private readonly Dictionary<ulong, One> all = new();
    private double lastWord = double.NegativeInfinity;

    public void Forget()
    {
        all.Clear();
        lastWord = double.NegativeInfinity;
    }

    public void Restart()
    {
        foreach (var o in all.Values)
            o.Last = double.NegativeInfinity;
    }

    public bool Holds(ulong id) => all.TryGetValue(id, out var o) && o.Since != null;
    public double? Spoke(ulong id) => all.TryGetValue(id, out var o) ? o.Spoke : null;

    public static bool Inside(Vector3 p, Vector3 middle, float radius) => MathF.Abs(p.Y - middle.Y) <= Height
        && new Vector2(p.X - middle.X, p.Z - middle.Z).LengthSquared() <= radius * radius;

    public List<Event> Tick(double now, IEnumerable<Seen> seen, Vector3 middle, float radius, double? stay, double cooldown,
        double quiet = 30, double linger = 0.8)
    {
        var ev = new List<Event>();
        foreach (var s in seen)
        {
            if (!all.TryGetValue(s.Id, out var o))
                all[s.Id] = o = new();
            var back = now - o.Last > Away;
            o.Last = now;
            if (back)
                (o.Since, o.Done, o.Known) = (null, false, s.Fresh ? null : now);
            if (!Inside(s.Pos, middle, o.Since != null ? radius + Edge : radius))
            {
                (o.Since, o.Done) = (null, false);
                continue;
            }
            o.Since ??= now;
            if (back && !s.Fresh)
                o.Done = true;
            if (o.Done || now - o.Since < linger)
                continue;
            o.Done = true;
            var may = o.Spoke is not { } t || now - t >= cooldown;
            if (stay is not { } limit)
            {
                if (!may || now - lastWord > 2 && now - lastWord < quiet) // npc talking now optional
                    continue;
                ev.Add(new(Say.Greet, s.Id, s.Name));
                o.Spoke = lastWord = now;
            }
            else if (o.Known is not { } known)
            {
                o.Known = now;
                if (!may)
                    continue;
                ev.Add(new(Say.Greet, s.Id, s.Name));
                o.Spoke = now;
            }
            else if (now - known >= limit)
            {
                ev.Add(new(Say.Bye, s.Id, s.Name));
                o.Known = o.Spoke = now;
            }
        }
        foreach (var k in all.Where(x => double.IsFinite(x.Value.Last) && now - x.Value.Last > Math.Max(cooldown, 3600)).Select(x => x.Key).ToList())
            all.Remove(k);
        return ev;
    }
}

public sealed class Speaker
{
    public const double Together = 2.5, TooLate = 12, TooLateRegular = 30;
    private readonly List<(Event e, double t)> wait = new();
    private double busyUntil;

    public void Clear()
    {
        wait.Clear();
        busyUntil = 0;
    }

    public void Add(IEnumerable<Event> e, double now) => wait.AddRange(e.Select(x => (x, now)));

    public (Say kind, string text, double seconds, string? regular)? Next(double now, string salt, long day,
        IList<string> greet, IList<string> greetMany, IList<string> bye, IList<string> byeMany, Func<string, Say, IList<string>?>? own = null)
    {
        IList<string>? Own(Event e) => own?.Invoke(e.Name, e.Kind) is { } l && l.Any(x => x.Trim().Length > 0) ? l : null;
        wait.RemoveAll(w => now - w.t > (Own(w.e) != null ? TooLateRegular : TooLate));
        if (now < busyUntil || wait.Count == 0 || now - wait[0].t < Together)
            return null;
        var head = wait[0].e;
        var kind = head.Kind;
        List<Event> who;
        IList<string> set;
        string? regular = null;
        if (Own(head) is { } mine)
        {
            who = [head];
            set = mine;
            regular = head.Name;
            wait.RemoveAll(w => w.e.Kind == kind && w.e.Id == head.Id);
        }
        else
        {
            who = wait.Where(w => w.e.Kind == kind && Own(w.e) == null).Select(w => w.e).DistinctBy(e => e.Id)
                .OrderBy(e => e.Name, StringComparer.Ordinal).ToList();
            wait.RemoveAll(w => w.e.Kind == kind && Own(w.e) == null);
            var many = kind == Say.Greet ? greetMany : byeMany;
            set = who.Count > 1 && many.Any(l => l.Trim().Length > 0) ? many : kind == Say.Greet ? greet : bye;
        }

        var lines = set.Where(l => l.Trim().Length > 0).ToList();
        if (lines.Count == 0)
            return null;
        var text = Fill(lines[(int)(Hash($"{who[0].Name}|{kind}|{day}|{salt}") % (uint)lines.Count)],
            who.Select(w => w.Name).ToList());
        var secs = Seconds(text);
        busyUntil = now + secs + 0.7;
        return (kind, text, secs, regular);
    }

    public static double Seconds(string s) => Math.Clamp(3 + s.Length * 0.05, 4, 10);

    public static string Fill(string line, IList<string> names)
    {
        var first = names.Select(n => n.Split(' ')[0]).ToList();
        var joined = first.Count switch
        {
            0 => "",
            1 => first[0],
            2 => $"{first[0]} and {first[1]}",
            3 => $"{first[0]}, {first[1]} and {first[2]}",
            _ => "everyone"
        };
        return line.Trim().Replace("{name}", joined, StringComparison.OrdinalIgnoreCase);
    }

    public static uint Hash(string s)
    {
        var h = 2166136261u;
        foreach (var c in s)
        {
            h ^= c;
            h *= 16777619;
        }
        h ^= h >> 15;
        h *= 2246822519;
        return h ^ (h >> 13);
    }
}

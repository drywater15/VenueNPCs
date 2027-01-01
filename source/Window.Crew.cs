using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using static VenueNpcs.Skin;

namespace VenueNpcs;

public sealed partial class Window
{
    private void Crew(Venue v)
    {
        var full = ImGui.GetContentRegionAvail();
        var left = 224 * S;
        var at = ImGui.GetCursorScreenPos();
        Pane("list", new(left, full.Y), true);
        if (Button("Add NPC", Cyan, "\uf067", ImGui.GetContentRegionAvail().X, false, v.Npcs.Count < Share.MaxNpcs))
            Add(v);
        Tip("Adds one where you are standing, looking like you.");
        foreach (var n in v.Npcs.ToList())
            Card(n);
        if (v.Npcs.Count == 0)
            Note("Stand where the NPC should be and add one.", Grey);
        ImGui.EndChild();
        ImGui.GetWindowDrawList()
            .AddLine(at + new Vector2(left + 9 * S, 0), at + new Vector2(left + 9 * S, full.Y), A(Cyan, .2f), S);
        ImGui.SetCursorScreenPos(at + new Vector2(left + 20 * S, 0));
        Pane("one", new(full.X - left - 20 * S, full.Y), true);
        if (v.Npcs.FirstOrDefault(n => n.Id == picked) is { } c)
        {
            ImGui.PushID(c.Id);
            One(v, c);
            ImGui.PopID();
        }
        else if (v.Npcs.Count > 0)
            Note("Pick an NPC on the left.", Grey);
        ImGui.EndChild();
    }

    private void Card(Npc n)
    {
        var on = picked == n.Id;
        var tint = n.Talks ? Cyan : Pink;
        p.Actors.TryGetValue(n.Id, out var act);
        if (ImGui.InvisibleButton("card" + n.Id, new(ImGui.GetContentRegionAvail().X, 54 * S)))
        {
            picked = n.Id;
            note = "";
        }
        var a = ImGui.GetItemRectMin();
        var b = ImGui.GetItemRectMax();
        var d = ImGui.GetWindowDrawList();
        var hot = ImGui.IsItemHovered();
        Fill(d, a, b, on ? A(tint, .22f) : A(Panel2, hot ? 1 : .75f), 0, 0, 11 * S, 0);
        Line(d, a + new Vector2(.5f), b - new Vector2(.5f), A(tint, on ? 1 : .35f), 1.2f * S, 0, 0, 11 * S, 0);
        Mid(d, Face.BigIcon, 21 * S, new(a.X + 25 * S, (a.Y + b.Y) / 2), tint, n.Talks ? "\uf4ad" : "\uf007");
        d.PushClipRect(a, b - new Vector2(8 * S, 0), true);
        Plain(d, a + new Vector2(48, 9) * S, White, n.Name);
        var (txt, c) = act == null ? (n.Show ? "not here" : "hidden", Grey)
            : (act.Status, act.Failed ? Red : act.Live ? Green : Gold);
        d.AddCircleFilled(a + new Vector2(52, 38) * S, 3 * S, c, 10);
        Plain(d, a + new Vector2(60, 30) * S, Grey, n.Card.Job.Length > 0 ? $"{n.Card.Job}, {txt}" : txt, .85f);
        d.PopClipRect();
    }

    private void Add(Venue v) => p.Do(() =>
    {
        if (Plugin.Objects.LocalPlayer is not { } me)
            return;
        var n = new Npc
        {
            Talks = false,
            Way = 2,
            Name = "New NPC",
            X = me.Position.X,
            Y = me.Position.Y,
            Z = me.Position.Z,
            Turn = me.Rotation,
            Look = Actor.Capture()
        };
        v.Npcs.Add(n);
        picked = n.Id;
        part = 0;
        p.Changed();
    });

    private void JobField(Npc n)
    {
        ImGui.AlignTextToFramePadding();
        ImGui.TextColored(V(Grey), "Role");
        ImGui.SameLine();
        ImGui.SetNextItemWidth(210 * S);
        var t = n.Card.Job;
        if (ImGui.InputTextWithHint("##job", "Bartender, shopkeeper...", ref t, 40))
        {
            n.Card.Job = Share.Text(t, 40);
            p.Changed();
        }
        ImGui.SameLine(0, 3 * S);
        if (ImGui.BeginCombo("##jobs", "", ImGuiComboFlags.NoPreview | ImGuiComboFlags.HeightLarge))
        {
            foreach (var (x, way, _) in Jobs.All)
                if (ImGui.Selectable(x, x == n.Card.Job))
                {
                    n.Card.Job = x;
                    n.Way = way;
                    if (n.Talks)
                        Jobs.Fill(n);
                    p.Changed();
                }
            ImGui.EndCombo();
        }

        ImGui.SameLine();
        ImGui.TextColored(V(Grey), "Also decides how they talk");
    }

    private void One(Venue v, Npc n)
    {
        var name = n.Name;
        ImGui.SetNextItemWidth(210 * S);
        if (ImGui.InputText("##name", ref name, 30))
        {
            n.Name = name;
            p.Changed();
        }
        if (ImGui.IsItemDeactivatedAfterEdit())
            p.Reload(n);
        ImGui.SameLine();
        var show = n.Show;
        if (Switch("Visible", ref show, Green))
        {
            n.Show = show;
            p.Changed();
        }

        ImGui.SameLine();
        if (Button("##again", Violet, "\uf2f1", 32 * S))
            p.Reload(n);
        Tip("Load this NPC again.");
        ImGui.SameLine();
        if (Button("##del", Red, "\uf2ed", 32 * S, false, ImGui.GetIO().KeyCtrl))
        {
            p.Do(() => v.Npcs.Remove(n));
            p.Changed();
        }
        Tip("Hold Ctrl to delete.");
        JobField(n);
        Tabs("part", ["Position", "Look", "Mods", "Chat"], ref part, n.Talks ? Cyan : Pink);
        switch (part)
        {
            case 0:
                Position(n);
                break;
            case 1:
                Looks(n);
                break;
            case 2:
                ModPage(n);
                break;
            default:
                Talk(n);
                break;
        }
    }

    private void Position(Npc n)
    {
        var pos = new Vector3(n.X, n.Y, n.Z);
        if (Button("Bring to me", Cyan, "\uf3c5"))
            p.Do(() =>
            {
                if (Plugin.Objects.LocalPlayer is { } me)
                {
                    Put(n, me.Position);
                    n.Turn = me.Rotation;
                }
            });
        ImGui.SameLine();
        if (Button("Face me", Cyan, "\uf06e"))
            p.Do(() =>
            {
                if (Plugin.Objects.LocalPlayer is { } me)
                {
                    n.Turn = MathF.Atan2(me.Position.X - n.X, me.Position.Z - n.Z);
                    p.Changed();
                }
            });
        Head("Nudge", Cyan);
        var f = new Vector3(MathF.Sin(n.Turn), 0, MathF.Cos(n.Turn));
        var r = new Vector3(-f.Z, 0, f.X);
        var o = ImGui.GetCursorScreenPos();
        var k = 44 * S;
        var g = 5 * S;
        ImGui.PushButtonRepeat(true);
        if (Pad("fw", o + new Vector2(k + g, 0), "\uf077", "Forward"))
            Put(n, pos + f * step);
        if (Pad("bk", o + new Vector2(k + g, (k + g) * 2), "\uf078", "Back"))
            Put(n, pos - f * step);
        if (Pad("lf", o + new Vector2(0, k + g), "\uf053", "To its right"))
            Put(n, pos + r * step);
        if (Pad("rt", o + new Vector2((k + g) * 2, k + g), "\uf054", "To its left"))
            Put(n, pos - r * step);
        var x = o.X + (k + g) * 3 + 22 * S;
        if (Pad("up", new(x, o.Y), "\uf102", "Up"))
            Put(n, pos + Vector3.UnitY * step);
        if (Pad("dn", new(x, o.Y + (k + g) * 2), "\uf103", "Down"))
            Put(n, pos - Vector3.UnitY * step);
        x += k + 22 * S;
        if (Pad("tl", new(x, o.Y), "\uf2ea", "Turn left"))
            Spin(n, .087f);
        if (Pad("tr", new(x, o.Y + (k + g) * 2), "\uf2f9", "Turn right"))
            Spin(n, -.087f);
        ImGui.PopButtonRepeat();
        var d = ImGui.GetWindowDrawList();
        Mid(d, Face.BigIcon, 20 * S, o + new Vector2(k * 1.5f + g, k * 1.5f + g), Grey, "\uf007");
        x += k + 24 * S;
        ImGui.SetCursorScreenPos(new(x, o.Y));
        ImGui.BeginGroup();
        Plain(d, ImGui.GetCursorScreenPos(), Grey, "Step in yalms", .9f);
        ImGui.Dummy(new(0, 16 * S));
        ImGui.SetNextItemWidth(170 * S);
        ImGui.SliderFloat("##step", ref step, 0.01f, 1, "%.2f");
        var deg = n.Turn * 180 / MathF.PI;
        Plain(d, ImGui.GetCursorScreenPos(), Grey, "Turn in degrees", .9f);
        ImGui.Dummy(new(0, 16 * S));
        ImGui.SetNextItemWidth(170 * S);
        if (ImGui.SliderFloat("##turn", ref deg, -180, 180, "%.0f"))
        {
            n.Turn = deg * MathF.PI / 180;
            p.Changed();
        }

        ImGui.EndGroup();
        ImGui.SetCursorScreenPos(o + new Vector2(0, (k + g) * 3 + 4 * S));
        Head("Exact", Cyan);
        ImGui.SetNextItemWidth(300 * S);
        if (ImGui.DragFloat3("X, height, Z", ref pos, 0.01f, -5000, 5000, "%.2f")
            && float.IsFinite(pos.X + pos.Y + pos.Z))
            Put(n, pos);
    }

    private static bool Pad(string id, Vector2 at, string icon, string tip)
    {
        var k = new Vector2(44 * S);
        ImGui.SetCursorScreenPos(at);
        var hit = ImGui.InvisibleButton(id, k);
        var hot = ImGui.IsItemHovered();
        var down = ImGui.IsItemActive();
        var d = ImGui.GetWindowDrawList();
        Fill(d, at, at + k, down ? A(Cyan, .85f) : A(Cyan, hot ? .3f : .12f), 0, 0, 10 * S, 0);
        Line(d, at, at + k, A(Cyan, hot ? 1 : .6f), 1.2f * S, 0, 0, 10 * S, 0);
        Mid(d, Face.BigIcon, 18 * S, at + k / 2, down ? Dark : White, icon);
        Tip(tip);
        return hit;
    }

    private void Spin(Npc n, float by)
    {
        n.Turn = MathF.IEEERemainder(n.Turn + by, MathF.Tau);
        p.Changed();
    }

    private void Put(Npc n, Vector3 v)
    {
        n.X = v.X;
        n.Y = v.Y;
        n.Z = v.Z;
        p.Changed();
    }

    private void Looks(Npc n)
    {
        Head("Look", Cyan);
        if (Button("Copy how I look now", Cyan, "\uf030"))
            p.Do(() => Dress(n, false));
        ImGui.SameLine();
        var w = n.ShowWeapon;
        if (Switch("Weapon", ref w, Cyan))
        {
            n.ShowWeapon = w;
            p.Reload(n);
            p.Changed();
        }

        Note("Put on a Glamourer design first, then press the button. The look is saved in the venue, so guests see the same NPC.", Grey);
        Said();
        Head("Behaviour", Cyan);
        Pick("Idle", n.Idle, true, "Standing", x => n.Idle = x);
    }

    private void Dress(Npc n, bool mods)
    {
        if (Actor.Capture() is not { } l || Plugin.Objects.LocalPlayer is not { } me)
        {
            Tell("Could not read your look. Are you transformed?");
            return;
        }

        n.Look = l;
        if (mods)
        {
            n.ModsFrom = me.Name.TextValue;
            n.ModsWorld = (ushort)me.HomeWorld.RowId;
            p.Cfg.Mine.Remove(n.Id);
        }
        note = "";
        p.Reload(n);
        p.Changed();
    }

    private void ModPage(Npc n)
    {
        if (p.Mods.Notes.TryGetValue(n.Id, out var s))
        {
            var a = ImGui.GetCursorScreenPos();
            var b = a + new Vector2(ImGui.GetContentRegionAvail().X, 34 * S);
            var d = ImGui.GetWindowDrawList();
            var c = s.Good ? Green : Gold;
            Fill(d, a, b, A(c, .12f), 0, 0, 9 * S, 0);
            Line(d, a, b, A(c, .6f), S, 0, 0, 9 * S, 0);
            Text(d, Face.Icon, 14 * S, a + new Vector2(11, 10) * S, c, s.Good ? "\uf058" : "\uf254");
            Plain(d, new(a.X + 34 * S, (a.Y + b.Y - PlainSize(s.Text).Y) / 2), White, s.Text);
            ImGui.Dummy(b - a);
        }
        Head("Mods for everyone", Cyan);
        if (n.ModsFrom.Length > 0)
        {
            Plain(ImGui.GetWindowDrawList(), ImGui.GetCursorScreenPos() + new Vector2(0, 6 * S), White,
                $"Linked to {n.ModsFrom}, {p.WorldName(n.ModsWorld)}");
            ImGui.Dummy(new(PlainSize($"Linked to {n.ModsFrom}, {p.WorldName(n.ModsWorld)}").X + 6 * S, 30 * S));
            ImGui.SameLine();
            if (Button("Unlink", Pink, "\uf127"))
            {
                n.ModsFrom = "";
                p.Mods.Notes.Remove(n.Id);
                n.ModsWorld = 0;
                p.Reload(n);
                p.Changed();
            }
        }
        if (Button("Dress it like me, mods included", Cyan, "\uf0c1"))
            p.Do(() => Dress(n, true));
        Note("Guests who sync with you see your mods on this NPC too. That works while you are in the room wearing this look. To keep your own outfit free, press this on a staff character or alt that stays in the venue dressed as the NPC.", Grey);
        Said();
        Sending(n);
        Head("Only on this PC", Violet);
        var all = p.Mods.Collections();
        var mine = p.Cfg.Mine.TryGetValue(n.Id, out var id);
        ImGui.SetNextItemWidth(280 * S);
        if (ImGui.BeginCombo(
            "##col", mine ? all.GetValueOrDefault(id, "Missing collection") : "Follow the link above"))
        {
            if (ImGui.Selectable("Follow the link above", !mine))
            {
                p.Cfg.Mine.Remove(n.Id);
                p.Reload(n);
                p.Changed();
            }
            foreach (var c in all.OrderBy(c => c.Value))
                if (ImGui.Selectable($"{c.Value}###{c.Key}", mine && c.Key == id))
                {
                    p.Cfg.Mine[n.Id] = c.Key;
                    p.Reload(n);
                    p.Changed();
                }
            ImGui.EndCombo();
        }

        ImGui.SameLine();
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted("Penumbra collection");
        Note("Pick any collection of yours for this NPC. Guests do not see this choice.", Grey);
        if (!p.Actors.TryGetValue(n.Id, out var actor) || !actor.Live)
            return;
        Head("Animations it loaded", Gold);
        var moves = p.Mods.Animations(actor);
        if (moves.Count == 0)
            Note("Only the ones every character has.", Grey);
        foreach (var (game, file) in moves.Take(12))
            Note($"{game[(game.LastIndexOf('/') + 1)..]}: {(file == null ? "the game's own" : "modded, " + file[(file.LastIndexOf('/') + 1)..])}", file == null ? Grey : Green);
    }

    private void Talk(Npc n)
    {
        var on = n.Talks;
        if (Switch("Chat options", ref on, Green))
        {
            n.Talks = on;
            p.Changed();
            if (on)
                Jobs.Fill(n);
        }
        if (!n.Talks)
        {
            Note("This NPC only idles. Turn it on and they talk to people who come close, in a way that fits their role. Lines you wrote are kept while it is off.", Grey);
            return;
        }
        var way = n.Way == 2 ? 0 : 1;
        Tabs("way", ["Interactions", "Greeting and goodbye"], ref way, Cyan);
        if (way != (n.Way == 2 ? 0 : 1))
        {
            n.Way = way == 0 ? 2 : 1;
            Jobs.Fill(n);
            p.Changed();
        }
        if (n.Way == 2)
        {
            if (Button("Say something", Cyan, "\uf075"))
                p.Try(n, Say.Greet);
            ImGui.SameLine();
            ImGui.AlignTextToFramePadding();
            ImGui.TextColored(V(Grey), "{name} = the guest's first name");
            Rows("What they say when somebody comes close, one line per row", n.Chats, x => n.Chats = x, 4);
            Pick("Gesture##g", n.GreetMove, false, "None", x => n.GreetMove = x);
            Area(n);
            return;
        }
        if (Button("Say greeting", Cyan, "\uf075"))
            p.Try(n, Say.Greet);
        ImGui.SameLine();
        if (Button("Say goodbye", Pink, "\uf075"))
            p.Try(n, Say.Bye);
        ImGui.SameLine();
        ImGui.AlignTextToFramePadding();
        ImGui.TextColored(V(Grey), "{name} = the guest's first name");
        Head("Greeting", Cyan);
        Rows("One line per row", n.Greet, x => n.Greet = x);
        Rows("For a group", n.GreetMany, x => n.GreetMany = x);
        Pick("Gesture##g", n.GreetMove, false, "None", x => n.GreetMove = x);
        Head("Goodbye", Pink);
        Rows("One line per row##b", n.Bye, x => n.Bye = x);
        Rows("For a group##b", n.ByeMany, x => n.ByeMany = x);
        Pick("Gesture##b", n.ByeMove, false, "None", x => n.ByeMove = x);
        Area(n);
    }

    private void Area(Npc n)
    {
        Head("Reaction circle", Gold);
        if (Button("Move it to me", Gold, "\uf3c5"))
            p.Do(() =>
            {
                if (Plugin.Objects.LocalPlayer is { } me)
                {
                    (n.HasArea, n.AreaX, n.AreaY, n.AreaZ) = (true, me.Position.X, me.Position.Y, me.Position.Z);
                    p.Changed();
                }
            });
        ImGui.SameLine();
        if (Button("Put it on the NPC", Gold, "\uf05b", 0, false, n.HasArea))
        {
            n.HasArea = false;
            p.Changed();
        }
        ImGui.SameLine();
        ImGui.AlignTextToFramePadding();
        ImGui.TextColored(V(Grey), n.HasArea ? "Has its own place" : "Moves with the NPC");
        var s = n.AreaSize;
        ImGui.SetNextItemWidth(330 * S);
        if (ImGui.SliderFloat("Size", ref s, 0.5f, 15, "%.1f yalms"))
        {
            n.AreaSize = Math.Clamp(s, .5f, 15);
            p.Changed();
        }
        Head("Timing", Gold);
        Span("Same person again after", n.Again * 60, 86400, x => n.Again = x / 60);
        if (n.Way != 2)
            Span("Goodbye after a visit of", n.Stay * 60, 14400, x => n.Stay = x / 60);
        else
            Span("Pause between remarks", n.Quiet, 3600, x => n.Quiet = x);
        Span("Reacts after standing there for", n.Linger, 60, x => n.Linger = x);
        Note(n.Way == 2 ? "You see the circle on the floor while this page is open. It goes through walls, so keep it inside the room. The pause counts for everybody together, so a crowd does not set them off all the time."
            : "Put the circle where people come in. They greet new guests there, and say goodbye when somebody comes back to it after their visit.", Grey);
    }

    private static readonly (string Name, float Size)[] Units = [("seconds", 1), ("minutes", 60), ("hours", 3600)];
    private readonly Dictionary<string, int> units = [];

    private void Span(string label, float now, float max, Action<float> set)
    {
        ImGui.PushID(label);
        var key = picked + label;
        if (!units.TryGetValue(key, out var u))
            units[key] = u = now >= 3600 ? 2 : now >= 60 ? 1 : 0;
        var x = MathF.Round(now / Units[u].Size, 2);
        ImGui.SetNextItemWidth(130 * S);
        if (ImGui.InputFloat("##much", ref x, 1, 5, "%.4g") && float.IsFinite(x))
        {
            set(Math.Clamp(x * Units[u].Size, 0, max));
            p.Changed();
        }
        ImGui.SameLine();
        ImGui.SetNextItemWidth(110 * S);
        if (ImGui.BeginCombo("##unit", Units[u].Name))
        {
            for (var i = 0; i < Units.Length; i++)
                if (Units[i].Size <= max && ImGui.Selectable(Units[i].Name, i == u) && i != u)
                {
                    units[key] = i;
                    set(Math.Clamp(x * Units[i].Size, 0, max));
                    p.Changed();
                }
            ImGui.EndCombo();
        }
        ImGui.SameLine();
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted(label);
        ImGui.PopID();
    }

    private void Rows(string label, List<string> l, Action<List<string>> set, int high = 2)
    {
        ImGui.TextColored(V(Grey), label.Split("##")[0]);
        var t = string.Join("\n", l);
        if (ImGui.InputTextMultiline(
            "###" + label, ref t, 3000, new Vector2(-1, ImGui.GetTextLineHeight() * high + 14 * S)))
        {
            set(t.Split('\n').Take(Share.MaxLines).Select(s => Share.Text(s, Share.MaxText)).ToList());
            p.Changed();
        }
    }

    private void Pick(string label, ushort now, bool loops, string none, Action<ushort> set)
    {
        ImGui.SetNextItemWidth(260 * S);
        if (!ImGui.BeginCombo(label, p.MoveName(now, none)))
            return;
        ImGui.InputTextWithHint("###f", "Search", ref filter, 40);
        if (ImGui.Selectable(none, now == 0))
        {
            set(0);
            p.Changed();
        }
        foreach (var m in p.Moves.Where(
            m => m.Loop == loops
            && (filter.Length == 0 || m.Name.Contains(filter, StringComparison.OrdinalIgnoreCase))))
            if (ImGui.Selectable($"{m.Name}###{m.Id}", m.Id == now))
            {
                set(m.Id);
                p.Changed();
            }

        ImGui.EndCombo();
    }
}

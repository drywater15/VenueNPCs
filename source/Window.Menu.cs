using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using static VenueNpcs.Skin;

namespace VenueNpcs;

public sealed partial class Window
{
    private static readonly string[] Groups = ["Drinks", "Cocktails", "Food", "Desserts", "Services", "Specials"];
    private int group;
    private string? dish;
    private static List<string> GroupsOf(Venue v) => v.Menu.Where(m => m.Name.Trim().Length > 0)
        .Select(m => m.Group.Trim().Length > 0 ? m.Group.Trim() : "Other").Distinct(StringComparer.OrdinalIgnoreCase)
        .ToList();

    private void MenuCard(Venue v, Vector2 size)
    {
        var tint = Tint("Menu");
        var names = GroupsOf(v);
        Pane("menu", size, true);
        if (names.Count == 0)
        {
            Note("There is nothing on the menu yet.", Grey);
            ImGui.EndChild();
            return;
        }

        group = Math.Clamp(group, 0, names.Count - 1);
        for (var from = 0; from < names.Count; from += 6)
        {
            var part = names.Skip(from).Take(6).ToArray();
            var at = group >= from && group < from + 6 ? group - from : -1;
            Tabs("mg" + from, part, ref at, tint);
            if (at >= 0 && at + from != group && (group < from || group >= from + 6 || at != group - from))
                group = at + from;
        }
        var list = v.Menu.Where(
            m => m.Name.Trim().Length > 0
            && (m.Group.Trim().Length > 0 ? m.Group.Trim() : "Other")
            .Equals(names[group], StringComparison.OrdinalIgnoreCase)).ToList();
        var o = ImGui.GetCursorScreenPos();
        var gap = 10 * S;
        var cols = size.X > 620 * S ? 2 : 1;
        var w = (ImGui.GetContentRegionAvail().X - gap * (cols - 1)) / cols;
        var h = 104 * S;
        var d = ImGui.GetWindowDrawList();
        for (var i = 0; i < list.Count; i++)
        {
            var m = list[i];
            var a = o + new Vector2(i % cols * (w + gap), i / cols * (h + gap));
            var b = a + new Vector2(w, h);
            var k = m.SoldOut ? .4f : 1;
            var x = a.X + 104 * S;
            Fill(d, a, b, A(Panel, .92f), 0, 0, 14 * S);
            if (!Photo(d, a, new(a.X + 92 * S, b.Y), m.Picture, m.Focus))
            {
                d.AddRectFilled(a, new(a.X + 92 * S, b.Y), A(tint, .13f));
                Mid(d, Face.BigIcon, 32 * S, new(a.X + 46 * S, a.Y + h / 2), A(tint, .8f * k), Food(m.Group));
            }

            if (m.SoldOut)
                d.AddRectFilled(a, new(a.X + 92 * S, b.Y), A(Dark, .6f));
            Grime(d, a, b - new Vector2(14 * S, 0), 400 + i, .5f, A(White, .06f), A(Dark, .5f));
            Line(d, a, b, A(tint, .45f * k), 1.2f * S, 0, 0, 14 * S);
            d.AddRectFilled(a, new(a.X + 4 * S, b.Y), A(tint, k));
            var pz = Size(Face.Title, 18 * S, m.Price);
            Text(d, Face.Title, 18 * S, new(b.X - pz.X - 12 * S, a.Y + 10 * S), A(Gold, k), m.Price);
            d.PushClipRect(new(x, a.Y), new(b.X - pz.X - 20 * S, a.Y + 34 * S), true);
            Text(d, Face.Title, 20 * S, new(x, a.Y + 9 * S), A(White, k), m.Name);
            d.PopClipRect();
            d.PushClipRect(new(x, a.Y + 34 * S), b - new Vector2(8, 5) * S, true);
            d.AddText(ImGui.GetFont(), ImGui.GetFontSize() * .92f, new(x, a.Y + 37 * S), A(Grey, k), m.About,
                w - 118 * S);
            d.PopClipRect();
            if (m.SoldOut)
            {
                var z = Size(Face.Title, 15 * S, "SOLD OUT");
                var q = new Vector2(a.X + 48 * S - z.X / 2 - 6 * S, a.Y + h / 2 - 11 * S);
                d.AddRectFilled(q, q + z + new Vector2(12, 4) * S, Red);
                Text(d, Face.Title, 15 * S, q + new Vector2(6, 2) * S, Dark, "SOLD OUT");
            }
        }
        ImGui.SetCursorScreenPos(o + new Vector2(0, (list.Count + cols - 1) / cols * (h + gap)));
        ImGui.Dummy(default);
        ImGui.EndChild();
    }

    private static string Food(string g)
    {
        g = g.ToLowerInvariant();
        return g.Contains("cocktail") || g.Contains("wine") ? "\uf561"
            : g.Contains("drink") || g.Contains("beer") ? "\uf0fc"
            : g.Contains("dessert") || g.Contains("cake") ? "\uf1fd"
            : g.Contains("service") ? "\uf4c4"
            : g.Contains("special") ? "\uf005"
            : g.Contains("tea") || g.Contains("coffee") ? "\uf0f4"
            : "\uf2e7";
    }

    private static bool Photo(ImDrawListPtr d, Vector2 a, Vector2 b, string name, float focus)
    {
        if (Picture(name) is not { } t || t.size.X <= 0 || t.size.Y <= 0)
            return false;
        var box = b - a;
        var k = Math.Max(box.X / t.size.X, box.Y / t.size.Y);
        var part = box / (t.size * k);
        var from = (Vector2.One - part) * focus;
        d.AddImage(t.id, a, b, from, from + part);
        return true;
    }

    private void MenuEditor(Venue v)
    {
        var tint = Tint("Menu");
        var full = ImGui.GetContentRegionAvail();
        var left = 224 * S;
        var at = ImGui.GetCursorScreenPos();
        var half = (left - 8 * S) / 2;
        Pane("list", new(left, full.Y), true);
        half = (ImGui.GetContentRegionAvail().X - 8 * S) / 2;
        if (Button("Add item", tint, "\uf067", half, false, v.Menu.Count < Share.MaxDishes))
        {
            var last = v.Menu.FirstOrDefault(m => m.Id == dish);
            var n = new Dish
            {
                Name = "New item",
                Group = last?.Group ?? "Drinks"
            };
            p.Do(() => v.Menu.Insert(last == null ? v.Menu.Count : v.Menu.IndexOf(last) + 1, n));
            dish = n.Id;
            look = false;
            p.Changed();
        }
        ImGui.SameLine();
        if (Button(look ? "Edit" : "Preview", Gold, look ? "\uf304" : "\uf06e", half))
            look = !look;
        Tip("Shows the menu the way guests see it.");
        if (v.Menu.Count == 0)
            Note("Add your first drink or dish.", Grey);
        foreach (var g in v.Menu.GroupBy(
            m => m.Group.Trim().Length > 0 ? m.Group.Trim() : "Other", StringComparer.OrdinalIgnoreCase))
        {
            Head(g.Key, tint);
            foreach (var m in g)
                if (Row("m" + m.Id, m.Name.Length > 0 ? m.Name : "(no name)", Food(m.Group), tint, dish == m.Id,
                    m.SoldOut))
                {
                    dish = m.Id;
                    look = false;
                }
        }
        ImGui.EndChild();
        ImGui.GetWindowDrawList()
            .AddLine(at + new Vector2(left + 9 * S, 0), at + new Vector2(left + 9 * S, full.Y), A(tint, .2f), S);
        ImGui.SetCursorScreenPos(at + new Vector2(left + 20 * S, 0));
        var size = new Vector2(full.X - left - 20 * S, full.Y);
        Pane("one", size, !look);
        if (look)
            MenuCard(v, ImGui.GetContentRegionAvail());
        else if (v.Menu.FirstOrDefault(m => m.Id == dish) is { } c)
        {
            ImGui.PushID(c.Id);
            Dish(v, c, tint);
            ImGui.PopID();
        }
        else if (v.Menu.Count > 0)
            Note("Pick an item on the left.", Grey);
        ImGui.EndChild();
    }

    private void Dish(Venue v, Dish c, uint tint)
    {
        var o = ImGui.GetCursorScreenPos();
        var box = new Vector2(120, 120) * S;
        var d = ImGui.GetWindowDrawList();
        if (!Photo(d, o, o + box, c.Picture, c.Focus))
        {
            d.AddRectFilled(o, o + box, A(tint, .13f));
            Mid(d, Face.BigIcon, 42 * S, o + box / 2, A(tint, .8f), Food(c.Group));
        }

        Line(d, o, o + box, tint, 1.4f * S);
        ImGui.SetCursorScreenPos(o + new Vector2(136 * S, 0));
        Pane("top", new(ImGui.GetContentRegionAvail().X, box.Y), false, true);
        if (Button(busy ? "Loading" : c.Picture.Length > 0 ? "Change picture" : "Add picture", tint, "\uf03e", 0,
            false, !busy))
            files.OpenFileDialog("Choose a picture", "Pictures{.png,.jpg,.jpeg,.webp,.bmp}", (ok, path) =>
            {
                if (ok)
                    Load(n => c.Picture = n, path, Pictures.Dish);
            });
        if (c.Picture.Length > 0)
        {
            ImGui.SameLine();
            if (Button("Remove", Red, "\uf00d"))
            {
                c.Picture = "";
                p.Changed();
            }
        }
        var so = c.SoldOut;
        if (Switch("Sold out", ref so, Red))
        {
            c.SoldOut = so;
            p.Changed();
        }

        if (c.Picture.Length > 0)
        {
            ImGui.SameLine(0, 16 * S);
            var f = c.Focus;
            ImGui.SetNextItemWidth(130 * S);
            if (ImGui.SliderFloat("Crop", ref f, 0, 1, "%.2f"))
            {
                c.Focus = Math.Clamp(f, 0, 1);
                p.Changed();
            }
        }
        void Shift(int by) => p.Do(() =>
        {
            var same = v.Menu.Where(m => m.Group.Trim().Equals(c.Group.Trim(), StringComparison.OrdinalIgnoreCase))
                .ToList();
            var i = same.IndexOf(c) + by;
            if (i < 0 || i >= same.Count)
                return;
            int x = v.Menu.IndexOf(c), y = v.Menu.IndexOf(same[i]);
            (v.Menu[x], v.Menu[y]) = (v.Menu[y], v.Menu[x]);
            p.Changed();
        });
        if (Button("Up", Grey, "\uf077"))
            Shift(-1);
        ImGui.SameLine();
        if (Button("Down", Grey, "\uf078"))
            Shift(1);
        ImGui.SameLine();
        if (Button("##gone", Red, "\uf2ed", 32 * S, false, ImGui.GetIO().KeyCtrl))
        {
            p.Do(() => v.Menu.Remove(c));
            p.Changed();
        }

        Tip("Hold Ctrl to delete.");
        ImGui.EndChild();
        ImGui.SetCursorScreenPos(o + new Vector2(0, box.Y + 8 * S));
        Said();
        Field("Name", "Midnight Special", c.Name, 40, s => c.Name = s);
        Field("Group", "Drinks, food, services...", c.Group, 24, s => c.Group = s);
        var n = 0;
        foreach (var g in Groups.Concat(v.Menu.Select(m => m.Group.Trim())).Where(g => g.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase).Take(12))
        {
            if (n++ > 0)
            {
                ImGui.SameLine(0, 5 * S);
                if (ImGui.GetContentRegionAvail().X < 30 * S + Size(Face.Title, 17 * S, g.ToUpperInvariant()).X)
                    ImGui.NewLine();
            }

            if (Button(g + "##g", tint, "", 0, g.Equals(c.Group.Trim(), StringComparison.OrdinalIgnoreCase)))
            {
                c.Group = g;
                p.Changed();
            }
        }

        Field("Price", "5,000 gil", c.Price, 24, s => c.Price = s);
        Field("Description", "Dark rum, black cherry and a little smoke.", c.About, 160, s => c.About = s);
    }

    private string editing = "", hire = "";
    private bool look;
    private bool busy;

    private void Profiles(Venue v)
    {
        var full = ImGui.GetContentRegionAvail();
        var left = 224 * S;
        var at = ImGui.GetCursorScreenPos();
        var room = v.People.Count < Share.MaxPeople;
        Pane("list", new(left, full.Y), true);
        ImGui.SetNextItemWidth(ImGui.GetContentRegionAvail().X - 40 * S);
        var enter = ImGui.InputTextWithHint(
            "##hire", "Staff: Name@World", ref hire, 50, ImGuiInputTextFlags.EnterReturnsTrue);
        ImGui.SameLine();
        if ((Button("##add", Pink, "\uf067", 32 * S, false, room) || enter) && room)
        {
            var w = hire.Trim().Split('@');
            var id = w.Length == 2 ? p.WorldId(w[1].Trim()) : (ushort)0;
            if (id == 0 || !Share.IsName(w[0].Trim()))
                Tell("Write it like this: Ann Bee@Sargatanas");
            else
            {
                Hire(v, w[0].Trim(), id);
                hire = "";
            }
        }

        ImGui.SetNextItemWidth(-1);
        if (ImGui.BeginCombo("##near", "Pick someone who is here"))
        {
            foreach (var g in p.Near.Where(g => Share.IsName(g.Name) && v.People.All(x => (x.Name, x.World) != g))
                .OrderBy(g => g.Name))
                if (ImGui.Selectable($"{g.Name}, {p.WorldName(g.World)}") && room)
                    Hire(v, g.Name, g.World);
            ImGui.EndCombo();
        }
        Said();
        foreach (var w in Everyone(v))
            if (Row(w.Key, w.Name, w.Npc != null ? "\uf544" : "\uf007", w.Tint, editing == w.Key, !w.Card.Show))
                editing = w.Key;
        ImGui.EndChild();
        ImGui.GetWindowDrawList()
            .AddLine(at + new Vector2(left + 9 * S, 0), at + new Vector2(left + 9 * S, full.Y), A(Blue, .2f), S);
        ImGui.SetCursorScreenPos(at + new Vector2(left + 20 * S, 0));
        var size = new Vector2(full.X - left - 20 * S, full.Y);
        if (Everyone(v).FirstOrDefault(w => w.Key == editing) is not { Card: not null } c)
        {
            Pane("one", size, true);
            Note("Pick a profile on the left.", Grey);
            ImGui.EndChild();
            return;
        }
        Pane("one", size, !look);
        if (Button(look ? "Edit" : "Preview", Blue, look ? "\uf304" : "\uf06e"))
            look = !look;
        Tip("Shows the page the way guests see it.");
        ImGui.SameLine();
        var show = c.Card.Show;
        if (Switch("Guests can see it", ref show, Green))
        {
            c.Card.Show = show;
            p.Changed();
        }

        if (c.Person != null)
        {
            ImGui.SameLine();
            if (Button("##fire", Red, "\uf2ed", 32 * S, false, ImGui.GetIO().KeyCtrl))
            {
                p.Do(() => v.People.Remove(c.Person));
                p.Changed();
            }

            Tip("Hold Ctrl to delete this profile.");
        }

        if (look)
            Page(c, ImGui.GetContentRegionAvail());
        else
            Edit(c);
        ImGui.EndChild();
    }

    private void Hire(Venue v, string name, ushort world)
    {
        editing = $"p{name}@{world}";
        look = false;
        if (v.People.Any(x => x.Name == name && x.World == world))
            return;
        p.Do(() => v.People.Add(new Person { Name = name, World = world }));
        p.Changed();
    }

    private bool Row(string id, string name, string icon, uint tint, bool on, bool faint = false)
    {
        var hit = ImGui.InvisibleButton("row" + id, new(ImGui.GetContentRegionAvail().X, 36 * S));
        var a = ImGui.GetItemRectMin();
        var b = ImGui.GetItemRectMax();
        var d = ImGui.GetWindowDrawList();
        var hot = ImGui.IsItemHovered();
        Fill(d, a, b, on ? A(tint, .22f) : A(Panel2, hot ? 1 : .75f), 0, 0, 9 * S, 0);
        Line(d, a + new Vector2(.5f), b - new Vector2(.5f), A(tint, on ? 1 : .35f), 1.2f * S, 0, 0, 9 * S, 0);
        Mid(d, Face.Icon, 14 * S, new(a.X + 20 * S, (a.Y + b.Y) / 2), faint ? Grey : tint, icon);
        d.PushClipRect(a, b - new Vector2(8 * S, 0), true);
        Plain(d, new(a.X + 38 * S, (a.Y + b.Y - PlainSize(name).Y) / 2), faint ? Grey : White, name);
        d.PopClipRect();
        return hit;
    }

    private void Field(string label, string hint, string value, int max, Action<string> set)
    {
        ImGui.TextColored(V(Grey), label);
        ImGui.SetNextItemWidth(-1);
        var t = value;
        if (ImGui.InputTextWithHint("##" + label, hint, ref t, max))
        {
            set(Share.Text(t, max));
            p.Changed();
        }
    }

    private void Edit(Who w)
    {
        var c = w.Card;
        ImGui.PushID(w.Key);
        var o = ImGui.GetCursorScreenPos();
        var box = new Vector2(120, 160) * S;
        var d = ImGui.GetWindowDrawList();
        Portrait(d, o, o + box, c, w.Tint, w.Npc != null, Tone(0x120C22), 14 * S);
        Line(d, o, o + box, w.Tint, 1.4f * S, 0, 0, 14 * S, 0);
        ImGui.SetCursorScreenPos(o + new Vector2(136 * S, 0));
        Pane("top", new(ImGui.GetContentRegionAvail().X, box.Y), false, true);
        if (Button(busy ? "Loading" : c.Picture.Length > 0 ? "Change picture" : "Add picture", Blue, "\uf03e", 0,
            false, !busy))
            files.OpenFileDialog("Choose a picture", "Pictures{.png,.jpg,.jpeg,.webp,.bmp}", (ok, path) =>
            {
                if (ok)
                    Load(n => c.Picture = n, path, Pictures.Card);
            });
        if (c.Picture.Length > 0)
        {
            ImGui.SameLine();
            if (Button("Remove", Red, "\uf00d"))
            {
                c.Picture = "";
                p.Changed();
            }
            var f = c.Focus;
            ImGui.SetNextItemWidth(170 * S);
            if (ImGui.SliderFloat("Crop position", ref f, 0, 1, "%.2f"))
            {
                c.Focus = Math.Clamp(f, 0, 1);
                p.Changed();
            }
        }
        else
            Note("Tall pictures work best. PNG, JPG, WebP or BMP.", Grey);
        Said();
        ImGui.EndChild();
        ImGui.SetCursorScreenPos(o + new Vector2(0, box.Y + 8 * S));
        Field("Role", "Bartender, courtesan, security...", c.Job, 40, s => c.Job = s);
        Field("One line in their own words", "What will it be tonight?", c.Line, 120, s => c.Line = s);
        ImGui.TextColored(V(Grey), $"Details, one per row, like \"Race: Au Ra\" (up to {Share.MaxFacts})");
        var t = string.Join("\n", c.Facts);
        if (ImGui.InputTextMultiline("##facts", ref t, 1500, new Vector2(-1, ImGui.GetTextLineHeight() * 4 + 14 * S)))
        {
            c.Facts = t.Split('\n').Take(Share.MaxFacts).Select(s => Share.Text(s, Share.MaxText)).ToList();
            p.Changed();
        }

        ImGui.TextColored(V(Grey), "About");
        var ab = c.About;
        if (ImGui.InputTextMultiline(
            "##about", ref ab, Share.MaxAbout, new Vector2(-1, ImGui.GetTextLineHeight() * 8 + 14 * S)))
        {
            c.About = Share.Long(ab);
            p.Changed();
        }
        ImGui.PopID();
    }

    private void Load(Action<string> set, string path, int side)
    {
        busy = true;
        System.Threading.Tasks.Task.Run(async () =>
        {
            try
            {
                var n = await Pictures.Add(path, side);
                p.Do(() =>
                {
                    set(n);
                    busy = false;
                    p.Changed();
                });
            }
            catch (Exception e)
            {
                Plugin.Log.Warning(e, "picture");
                p.Do(() =>
                {
                    busy = false;
                    Tell("That picture could not be opened.");
                });
            }
        });
    }

    private static readonly (string name, string[] labels)[] Presets =
        [("Syncshell", ["Syncshell ID", "Syncshell password"]), ("Carrd", ["Carrd"]), ("Discord", ["Discord"]),
        ("Opening times", ["Opening times"]), ("Address", ["Address"]), ("Other", [""])];

    private bool seen;

    private void VenuePage(Venue v)
    {
        if (Button(seen ? "Edit" : "Preview", Gold, seen ? "\uf304" : "\uf06e"))
            seen = !seen;
        Tip("Shows the page the way guests see it.");
        if (seen)
        {
            Info(v);
            return;
        }

        Head("About", Gold);
        var t = v.About;
        if (ImGui.InputTextMultiline(
            "##va", ref t, Share.MaxAbout, new Vector2(-1, ImGui.GetTextLineHeight() * 6 + 14 * S)))
        {
            v.About = Share.Long(t);
            p.Changed();
        }

        Head("Details", Gold);
        Note("Web addresses get an Open button. Anything else, like a syncshell ID, can be copied with one click.",
            Grey);
        for (var i = 0; i < Presets.Length; i++)
        {
            if (i > 0)
                ImGui.SameLine(0, 5 * S);
            var q = Presets[i];
            if (Button(q.name + "##add", Gold, "\uf067", 0, false,
                v.Details.Count + q.labels.Length <= Share.MaxDetails))
            {
                p.Do(() => v.Details.AddRange(q.labels.Select(l => new Detail { Label = l })));
                p.Changed();
            }
        }

        for (var i = 0; i < v.Details.Count; i++)
        {
            var x = v.Details[i];
            ImGui.PushID("e" + i);
            var l = x.Label;
            ImGui.SetNextItemWidth(170 * S);
            if (ImGui.InputTextWithHint("##l", "Label", ref l, 30))
            {
                x.Label = Share.Text(l, 30);
                p.Changed();
            }
            ImGui.SameLine();
            var w = x.Value;
            ImGui.SetNextItemWidth(ImGui.GetContentRegionAvail().X - 120 * S);
            if (ImGui.InputTextWithHint("##v", Hint(x.Label), ref w, 200))
            {
                x.Value = Share.Text(w, 200);
                p.Changed();
            }

            var at = i;
            ImGui.SameLine();
            if (Button("##u", Grey, "\uf077", 32 * S, false, i > 0))
            {
                p.Do(() => (v.Details[at], v.Details[at - 1]) = (v.Details[at - 1], v.Details[at]));
                p.Changed();
            }
            ImGui.SameLine();
            if (Button("##x", Red, "\uf00d", 32 * S))
            {
                p.Do(() => v.Details.Remove(x));
                p.Changed();
            }
            ImGui.PopID();
        }
        Note("Everyone who has the venue file can read this, also later. Change the syncshell password if the file goes further than you want.", Grey);
    }

    private static string Hint(string l)
    {
        l = l.ToLowerInvariant();
        return l.Contains("carrd") ? "yourvenue.carrd.co"
            : l.Contains("discord") ? "discord.gg/..."
            : l.Contains("password") ? "Password"
            : l.Contains("sync") ? "ID"
            : l.Contains("address") ? "Mist, Ward 5, Plot 12"
            : l.Contains("time") ? "Fri and Sat, 8 PM to midnight ST"
            : "Text or web address";
    }
}

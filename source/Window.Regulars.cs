using System;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using static VenueNpcs.Skin;

namespace VenueNpcs;

public sealed partial class Window
{
    private string? who;
    private string newcomer = "";

    private void Regulars(Venue v)
    {
        var full = ImGui.GetContentRegionAvail();
        var left = 224 * S;
        var at = ImGui.GetCursorScreenPos();
        var room = v.Regulars.Count < Share.MaxRegulars;
        Pane("list", new(left, full.Y), true);
        ImGui.SetNextItemWidth(ImGui.GetContentRegionAvail().X - 40 * S);
        var enter = ImGui.InputTextWithHint(
            "##new", "Full character name", ref newcomer, 40, ImGuiInputTextFlags.EnterReturnsTrue);
        ImGui.SameLine();
        if ((Button("##add", Orange, "\uf067", 32 * S, false, room) || enter) && room)
            Join(v, newcomer);
        var here = p.Around.Values.Where(
            g => v.Regulars.All(r => !r.Name.Equals(g.Name, StringComparison.OrdinalIgnoreCase)))
            .Select(g => g.Name).Order().ToList();
        ImGui.SetNextItemWidth(-1);
        if (ImGui.BeginCombo("##here", "Pick someone who is here"))
        {
            if (here.Count == 0)
                ImGui.TextDisabled("Nobody new is here");
            foreach (var g in here)
                if (ImGui.Selectable(g) && room)
                    Join(v, g);
            ImGui.EndCombo();
        }
        if (Button($"Staff, no reactions ({v.Staff.Count})", Gold, "\uf502", ImGui.GetContentRegionAvail().X, who == null))
            who = null;
        foreach (var r in v.Regulars.OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase).ToList())
        {
            var on = who == r.Name;
            if (ImGui.InvisibleButton("reg" + r.Name, new(ImGui.GetContentRegionAvail().X, 36 * S)))
                who = r.Name;
            var a = ImGui.GetItemRectMin();
            var b = ImGui.GetItemRectMax();
            var d = ImGui.GetWindowDrawList();
            var hot = ImGui.IsItemHovered();
            Fill(d, a, b, on ? A(Orange, .22f) : A(Panel2, hot ? 1 : .75f), 0, 0, 9 * S, 0);
            Line(d, a + new Vector2(.5f), b - new Vector2(.5f), A(Orange, on ? 1 : .35f), 1.2f * S, 0, 0, 9 * S, 0);
            Mid(d, Face.Icon, 14 * S, new(a.X + 20 * S, (a.Y + b.Y) / 2), Orange, "\uf005");
            d.PushClipRect(a, b - new Vector2(8 * S, 0), true);
            Plain(d, new(a.X + 38 * S, (a.Y + b.Y - PlainSize(r.Name).Y) / 2), White, r.Name);
            d.PopClipRect();
        }
        ImGui.EndChild();
        ImGui.GetWindowDrawList()
            .AddLine(at + new Vector2(left + 9 * S, 0), at + new Vector2(left + 9 * S, full.Y), A(Orange, .2f), S);
        ImGui.SetCursorScreenPos(at + new Vector2(left + 20 * S, 0));
        Pane("one", new(full.X - left - 20 * S, full.Y), true);
        if (v.Regulars.FirstOrDefault(r => r.Name == who) is { } c)
        {
            ImGui.PushID("r" + c.Name);
            if (Button("Say greeting", Cyan, "\uf075"))
                p.Try(c, Say.Greet);
            ImGui.SameLine();
            if (Button("Say goodbye", Pink, "\uf075"))
                p.Try(c, Say.Bye);
            ImGui.SameLine();
            if (Button("##del", Red, "\uf2ed", 32 * S, false, ImGui.GetIO().KeyCtrl))
            {
                p.Do(() => v.Regulars.Remove(c));
                p.Changed();
            }

            Tip("Hold Ctrl to remove.");
            Head("Greeting", Cyan);
            Rows("One line per row, {name} = first name", c.Greet, x => c.Greet = x);
            Pick("Gesture", c.Move, false, "Same as everyone", x => c.Move = x);
            Head("Goodbye", Pink);
            Rows("One line per row##b", c.Bye, x => c.Bye = x);
            Note("Leave a box empty to use the normal lines. Only NPCs who greet people use these. When a regular arrives with others, they are greeted on their own.", Grey);
            if (v.Staff.Any(s => s.Equals(c.Name, StringComparison.OrdinalIgnoreCase)))
                Note("This person is also on the staff list, so they are never greeted.", Gold);
            ImGui.PopID();
        }
        else
        {
            Note("Regulars get lines of their own. Add someone by name, or pick them from the people here.", Grey);
            Ignored(v);
        }

        Note("Names and lines here are part of the file you share, so guests who import it can read them.", Grey);
        ImGui.EndChild();
    }

    private void Join(Venue v, string name)
    {
        name = Share.Text(name.Trim(), 40).Trim();
        if (name.Length == 0)
            return;
        if (v.Regulars.FirstOrDefault(r => r.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) is { } old)
        {
            who = old.Name;
            return;
        }
        p.Do(() => v.Regulars.Add(
            new Regular { Name = name, Greet = ["Welcome back, {name}! Your usual spot?"],
            Bye = ["See you soon, {name}!"] }));
        who = name;
        newcomer = "";
        p.Changed();
    }
}

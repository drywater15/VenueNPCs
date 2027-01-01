using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using static VenueNpcs.Skin;

namespace VenueNpcs;

public sealed partial class Window
{
    public static Func<string,
        (ImTextureID id, Vector2 size)?> Picture = n => Pictures.Get(n) is { } w ? (w.Handle, w.Size) : null;
    private static void Portrait(ImDrawListPtr d, Vector2 a, Vector2 b, Card c, uint tint, bool npc, uint behind,
        float cut)
    {
        var box = b - a;
        if (Picture(c.Picture) is { } t && t.size.X > 0 && t.size.Y > 0)
        {
            var k = Math.Max(box.X / t.size.X, box.Y / t.size.Y);
            var part = box / (t.size * k);
            var from = (Vector2.One - part) * c.Focus;
            d.AddImage(t.id, a, b, from, from + part);
        }
        else
        {
            d.AddRectFilledMultiColor(a, b, Tone(0x17122B), Tone(0x17122B), Tone(0x17122B), Tone(0x17122B));
            d.AddRectFilledMultiColor(a, b, A(tint, .05f), A(tint, .05f), A(tint, .30f), A(tint, .30f));
            for (var y = a.Y + 10 * S; y < b.Y; y += 14 * S)
                d.AddLine(new(a.X, y), new(b.X, y), A(tint, .07f), S);
            Mid(d, Face.BigIcon, Math.Min(box.X, box.Y) * .42f, (a + b) / 2, A(tint, .8f), npc ? "\uf544" : "\uf007");
        }
        if (cut > 0)
            d.AddTriangleFilled(b + new Vector2(1), new(b.X + 1, b.Y - cut), new(b.X - cut, b.Y + 1), behind);
        Grime(d, a, b - new Vector2(cut, cut), 55, .45f, A(White, .08f), A(0, .35f));
        Scratch(d, a, b - new Vector2(0, cut), 56, 5, A(White, .10f));
    }

    private readonly record struct Who(string Key, string Name, Card Card, Npc? Npc, Person? Person)
    {
        public uint Tint => Npc != null ? Cyan : Pink;
    }

    private static List<Who> Everyone(Venue v) =>
        v.People.Select(x => new Who($"p{x.Name}@{x.World}", x.Name, x.Card, null, x))
        .Concat(v.Npcs.Select(n => new Who("n" + n.Id, n.Name, n.Card, n, null))).ToList();
    private string? seeing;

    private void Browse(Venue v)
    {
        var all = Everyone(v).Where(w => w.Card.Show).ToList();
        var full = ImGui.GetContentRegionAvail();
        if (all.FirstOrDefault(w => w.Key == seeing) is { Card: not null } one)
        {
            if (Button("Back", Grey, "\uf060"))
            {
                seeing = null;
                return;
            }
            Page(one, ImGui.GetContentRegionAvail());
            return;
        }

        Pane("grid", full, true);
        if (all.Count == 0)
            Note("The owner has not added any profiles yet.", Grey);
        var n = 4;
        var gap = 12 * S;
        var w0 = (ImGui.GetContentRegionAvail().X - gap * (n - 1) - 4 * S) / n;
        var h0 = 212 * S;
        var at = ImGui.GetCursorScreenPos();
        var i = 0;
        foreach (var x in all.OrderByDescending(x => x.Person != null && p.IsHere(x.Person))
            .ThenBy(x => x.Npc != null).ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase))
        {
            var a = at + new Vector2(i % n * (w0 + gap), i / n * (h0 + gap));
            i++;
            var b = a + new Vector2(w0, h0);
            ImGui.SetCursorScreenPos(a);
            if (ImGui.InvisibleButton("who" + x.Key, b - a))
                seeing = x.Key;
            var d = ImGui.GetWindowDrawList();
            var hot = ImGui.IsItemHovered();
            var foot = b.Y - 54 * S;
            Portrait(d, a, new(b.X, foot), x.Card, x.Tint, x.Npc != null, Tone(0x120C22), 0);
            Fill(d, new(a.X, foot), b, A(Panel2, 1), 0, 0, 14 * S);
            d.AddRectFilled(new(a.X, foot), new(b.X, foot + 2 * S), x.Tint);
            d.PushClipRect(a, b - new Vector2(6 * S, 0), true);
            Text(d, Face.Title, 19 * S, new(a.X + 12 * S, foot + 9 * S), White, x.Name);
            Plain(d, new(a.X + 12 * S, foot + 31 * S), Grey, x.Card.Job.Length > 0 ? x.Card.Job
                : x.Npc != null ? "NPC"
                : "Staff", .85f);
            d.PopClipRect();
            if (x.Person != null && p.IsHere(x.Person))
            {
                Fill(d, a + new Vector2(8, 8) * S, a + new Vector2(66, 26) * S, Tone(0x0A0812, .85f), 0, 0, 5 * S, 0);
                d.AddCircleFilled(a + new Vector2(17, 17) * S, 3 * S, Green, 10);
                Plain(d, a + new Vector2(25, 10) * S, Green, "Here", .85f);
            }

            Line(d, a, b, A(x.Tint, hot ? 1 : .5f), (hot ? 2 : 1.2f) * S, 0, 0, 14 * S);
        }
        ImGui.SetCursorScreenPos(at + new Vector2(0, (i + n - 1) / n * (h0 + gap)));
        ImGui.Dummy(default);
        ImGui.EndChild();
    }

    private void Page(Who w, Vector2 size)
    {
        var c = w.Card;
        var at = ImGui.GetCursorScreenPos();
        var d = ImGui.GetWindowDrawList();
        var pw = Math.Min(270 * S, size.X * .4f);
        var a = at + new Vector2(2 * S);
        var b = at + new Vector2(pw, Math.Min(size.Y - 4 * S, pw * 1.42f));
        var cut = 22 * S;
        Portrait(d, a, b, c, w.Tint, w.Npc != null, Tone(0x120C22), cut);
        Line(d, a, b, w.Tint, 1.8f * S, 0, 0, cut);
        d.AddRectFilled(a + new Vector2(0, 14 * S), a + new Vector2(4 * S, 60 * S), w.Tint);
        ImGui.SetCursorScreenPos(at + new Vector2(pw + 20 * S, 0));
        Pane("text", new(size.X - pw - 20 * S, size.Y), true);
        d = ImGui.GetWindowDrawList();
        Glitch(d, 32 * S, ImGui.GetCursorScreenPos() + new Vector2(2 * S, 0), w.Name);
        ImGui.Dummy(new(0, 36 * S));
        var here = w.Person != null && p.IsHere(w.Person);
        var job = c.Job.Length > 0 ? c.Job : w.Npc != null ? "NPC" : "Staff";
        var o = ImGui.GetCursorScreenPos();
        Text(d, Face.Title, 18 * S, o, w.Tint, job.ToUpperInvariant());
        if (w.Person != null)
        {
            var x = o.X + Size(Face.Title, 18 * S, job.ToUpperInvariant()).X + 16 * S;
            d.AddCircleFilled(new(x, o.Y + 10 * S), 3.5f * S, here ? Green : Grey, 12);
            Plain(d, new(x + 9 * S, o.Y + 2 * S), here ? Green : Grey, here ? "Here now" : "Not in the room", .95f);
        }
        ImGui.Dummy(new(0, 20 * S));
        if (c.Line.Length > 0)
            Note($"\"{c.Line}\"", White);
        var facts = c.Facts.Where(f => f.Trim().Length > 0).ToList();
        if (facts.Count > 0)
        {
            Head("Details", w.Tint);
            foreach (var f in facts)
            {
                var k = f.IndexOf(':');
                var l = k > 0 ? f[..k].Trim() : "";
                var y = ImGui.GetCursorPosX();
                if (l.Length > 0)
                {
                    ImGui.TextColored(V(Grey), Letters.Show(l));
                    ImGui.SameLine(y + 120 * S);
                }

                Note(k > 0 ? f[(k + 1)..].Trim() : f.Trim(), White);
            }
        }
        if (c.About.Trim().Length > 0)
        {
            Head("About", w.Tint);
            Note(c.About.Trim(), White);
        }

        ImGui.EndChild();
    }

    private void Info(Venue v)
    {
        Head(v.Title, Gold);
        Note(v.About.Trim().Length > 0 ? v.About.Trim() : "The owner has not written anything here yet.",
            v.About.Trim().Length > 0 ? White : Grey);
        Links(v);
    }

    private string? leaving;
    private string copied = "";
    private double copiedUntil;

    private void Links(Venue v)
    {
        var all = v.Details.Where(x => x.Value.Trim().Length > 0).ToList();
        if (all.Count == 0)
            return;
        Head("Details", Gold);
        var i = 0;
        foreach (var x in all)
        {
            ImGui.PushID("d" + i++);
            var url = Share.Link(x.Value);
            var a = ImGui.GetCursorScreenPos();
            var w = ImGui.GetContentRegionAvail().X;
            var h = 38 * S;
            var d = ImGui.GetWindowDrawList();
            var b = a + new Vector2(w, h);
            Fill(d, a, b, A(Panel, .85f), 0, 0, 9 * S);
            Line(d, a, b, A(Gold, .28f), S, 0, 0, 9 * S);
            d.AddRectFilled(a, new(a.X + 3 * S, b.Y), Gold);
            Mid(d, Face.Icon, 14 * S, new(a.X + 21 * S, a.Y + h / 2), Gold, Symbol(x, url));
            Text(d, Face.Title, 17 * S, new(a.X + 40 * S, a.Y + 11 * S), White,
                x.Label.Length > 0 ? x.Label.ToUpperInvariant() : url != null ? "LINK" : "INFO");
            var bw = (url != null ? 176 : 90) * S;
            d.PushClipRect(new(a.X + 220 * S, a.Y), new(b.X - bw - 8 * S, b.Y), true);
            Plain(d, new(a.X + 220 * S, a.Y + (h - ImGui.GetFontSize()) / 2), url != null ? Grey : White,
                url != null ? url["https://".Length..].TrimEnd('/') : x.Value.Trim());
            d.PopClipRect();
            ImGui.SetCursorScreenPos(new(b.X - bw, a.Y + 4 * S));
            if (url != null)
            {
                if (Button("Open", Gold, "\uf35d", 80 * S))
                    leaving = url;
                ImGui.SameLine(0, 6 * S);
            }
            var key = x.Label + x.Value;
            if (Button(copied == key && p.Now < copiedUntil ? "Copied" : "Copy", Grey, "", 80 * S))
            {
                ImGui.SetClipboardText(url ?? x.Value.Trim());
                copied = key;
                copiedUntil = p.Now + 2;
            }
            ImGui.SetCursorScreenPos(new(a.X, b.Y + 5 * S));
            ImGui.Dummy(default);
            ImGui.PopID();
            if (url != null && leaving == url)
            {
                Note("This opens in your web browser:  " + url, White);
                if (Button("Open it", Green, "\uf00c"))
                {
                    leaving = null;
                    Dalamud.Utility.Util.OpenLink(url);
                }

                ImGui.SameLine();
                if (Button("Stay here", Red))
                    leaving = null;
            }
        }
    }

    private static string Symbol(Detail x, string? url)
    {
        var l = x.Label.ToLowerInvariant();
        return url?.Contains("discord") == true || l.Contains("discord") ? "\uf086"
            : l.Contains("password") ? "\uf084"
            : l.Contains("sync") ? "\uf021"
            : l.Contains("address") || l.Contains("where") ? "\uf3c5"
            : l.Contains("open") || l.Contains("hour") || l.Contains("time") || l.Contains("schedule") ? "\uf017"
            : url != null ? "\uf0ac"
            : "\uf05a";
    }
}

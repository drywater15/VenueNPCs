using System;
using System.IO;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using static VenueNpcs.Skin;

namespace VenueNpcs;

public sealed partial class Window
{
    private void Ignored(Venue v)
    {
        Head("Staff, no reactions", Gold);
        Note("NPCs do not talk to these people. Everybody with a profile is left alone too.", Grey);
        ImGui.SetNextItemWidth(240 * S);
        ImGui.InputTextWithHint("###staff", "Full character name", ref staff, 40);
        ImGui.SameLine();
        if (Button("Add", Gold, "\uf067") && staff.Trim().Length > 0 && v.Staff.Count < Share.MaxStaff)
        {
            v.Staff.Add(Share.Text(staff.Trim(), 40));
            staff = "";
            p.Changed();
        }

        Note("These names are part of the file you share.", Grey);
        for (var i = 0; i < v.Staff.Count; i++)
        {
            ImGui.PushID(i);
            var gone = Button("##x", Red, "\uf00d", 30 * S);
            ImGui.SameLine();
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted(v.Staff[i]);
            ImGui.PopID();
            if (gone)
            {
                v.Staff.RemoveAt(i--);
                p.Changed();
            }
        }
    }

    private void Names(Venue v)
    {
        var all = v.People.Select(x => ($"{x.Name}@{p.WorldName(x.World)}", "Profile", (Action)(() => v.People.Remove(x))))
            .Concat(v.Regulars.Select(x => (x.Name, "Regular", (Action)(() => v.Regulars.Remove(x)))))
            .Concat(v.Staff.Select(x => (x, "Never greeted", (Action)(() => v.Staff.Remove(x)))))
            .Concat(v.Npcs.Where(n => n.ModsFrom.Length > 0).Select(n => ($"{n.ModsFrom}@{p.WorldName(n.ModsWorld)}", $"Mods of {n.Name}", (Action)(() =>
            {
                n.ModsFrom = "";
                n.ModsWorld = 0;
                p.Mods.Notes.Remove(n.Id);
                p.Reload(n);
            })))).ToList();
        Head("Names in your venue file", Gold);
        if (all.Count == 0)
        {
            Note("None. Nobody's character name is in there, unless you wrote it into a text yourself.", Grey);
            return;
        }
        Note("Everyone with your chip can read these. Hold Ctrl and press the bin to take one out, then publish or save the file again.", Grey);
        var left = ImGui.GetCursorPosX();
        for (var i = 0; i < all.Count; i++)
        {
            var (name, where, remove) = all[i];
            ImGui.PushID("name" + i);
            if (Button("##out", Red, "\uf2ed", 32 * S, false, ImGui.GetIO().KeyCtrl))
                p.Do(() =>
                {
                    remove();
                    p.Changed();
                });
            Tip(where == "Profile" ? "Hold Ctrl. This deletes their whole profile page." : "Hold Ctrl.");
            ImGui.SameLine();
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted(Letters.Show(name));
            ImGui.SameLine(left + 300 * S);
            ImGui.TextColored(V(Grey), Letters.Show(where));
            ImGui.PopID();
        }
    }

    private int page;

    private void Sharing()
    {
        if (Plugin.Admin)
            Tabs("share", ["Files", "Server", "Owner key", "Manual", "Chat rules"], ref page, Pink);
        var own = Plugin.Admin && p.Here is { } h && p.Mine(h) ? p.Here : null;
        if (Plugin.Admin && page == 4)
        {
            Filter(own);
            return;
        }

        if (Plugin.Admin && page == 3)
        {
            Manual(own);
            return;
        }
        if (Plugin.Admin && page == 1)
        {
            if (own != null)
                Server(own);
            else
            {
                Note(p.Here != null ? "Only the owner of this venue can set up its server."
                    : "Stand inside a venue you set up. You can already read the manual, though.", Grey);
                if (Button("Server setup manual", Violet, "\uf02d"))
                    page = 3;
            }

            return;
        }
        if (Plugin.Admin && page == 2)
        {
            Keys(p.Here);
            Said();
            return;
        }
        if (own is { } v)
        {
            Head("Send", Pink);
            Note($"Send \"{v.Title}\" to a guest. They import it once, and the NPCs appear whenever they enter this room. New guests can get a ready-made tablet instead.", Grey);
            if (Button("Save as a file", Pink, "\uf0c7"))
                files.SaveFileDialog(
                    "Save venue", ".venue",
                    new string (v.Title.Select(c => char.IsLetterOrDigit(c) || c == ' ' ? c : '_').ToArray()),
                    ".venue", (ok, path) =>
                {
                    if (ok)
                        Attempt(() =>
                        {
                            File.WriteAllText(path, Pictures.Pack(v, p.Cfg.Keys[v.Owner]));
                            Tell($"Saved, {new FileInfo(path).Length / 1024} KB.");
                        });
                });
            ImGui.SameLine();
            if (Button("Make a guest tablet (.zip)", Cyan, "\uf3fa"))
                files.SaveFileDialog(
                    "Save guest tablet", ".zip",
                    "Venue Guest Tablet "
                    + new string (v.Title.Where(c => char.IsLetterOrDigit(c) || c == ' ').ToArray()), ".zip",
                    (ok, path) =>
                {
                    if (ok)
                        Attempt(() =>
                        {
                            Tablet.Export(v, path, p.Cfg.Keys[v.Owner]);
                            p.Changed();
                            Tell($"Saved, {new FileInfo(path).Length / 1024} KB. Send it to your guests as it is.");
                        });
                });
            Tip("The guest plugin with this venue, its design and its profiles already inside.");
            ImGui.SameLine();
            if (Button("Copy as a code", Pink, "\uf0c5"))
            {
                var code = Share.PackSigned(v, p.Cfg.Keys[v.Owner]);
                p.Changed();
                ImGui.SetClipboardText(code);
                Tell($"Copied, {code.Length} characters.{(v.Cards.Any(c => c.Picture.Length > 0) || v.Menu.Any(m => m.Picture.Length > 0) ? " Pictures only travel in the file." : "")}{(code.Length > 1990 ? " That is too long for one Discord message, so send the file." : "")}");
            }
        }
        else if (!Plugin.Admin)
            Note("Every venue is a chip: the .venue file you got from its owner. Insert it once, and the venue is there whenever you walk in.", Grey);
        if (own != null)
            Names(own);
        Head(Plugin.Admin ? "Import" : "Insert a chip", Cyan);
        if (Button("From a file", Cyan, "\uf07c"))
            files.OpenFileDialog("Choose a venue file", ".venue", (ok, path) =>
            {
                if (ok)
                    Attempt(() =>
                    {
                        if (new FileInfo(path).Length > Share.MaxFile)
                            throw new InvalidDataException("That file is too large.");
                        pending = Share.Unpack(File.ReadAllText(path));
                        note = "";
                    });
            });
        ImGui.SameLine();
        if (Button("From a copied code", Cyan, "\uf0ea"))
            Attempt(() =>
            {
                pending = Share.Unpack(ImGui.GetClipboardText());
                note = "";
            });
        if (pending is { } q)
            Reader(q);
        Said();
        if (p.Notice is { } nn)
            Note(nn, Red);
        Head(Plugin.Admin ? "Your venues" : "Your chips", Violet);
        foreach (var x in p.Venues.ToList())
            Chip(x);
        if (p.Venues.Count == 0)
            Note("None yet.", Grey);
        ModSettings();
    }

    private void Reader(Venue q)
    {
        var old = p.Venues.FirstOrDefault(x => x.Place == q.Place);
        Note($"\"{q.Title}\" with {q.Npcs.Count} NPC(s) and {q.People.Count} staff.{(old != null ? $" This replaces \"{old.Title}\", which you have for the same room." : "")}", White);
        if (Lock.Refuse(old, q) is { } no)
        {
            Note(no, Red);
            if (Button("OK", Grey))
                pending = null;
            return;
        }

        if (q.Owner.Length > 0)
            Note($"Signed by its owner, code {Lock.Code(q.Owner)}.{(old != null && old.Owner == q.Owner && q.Stamp < old.Stamp ? " Careful: this is older than what you have." : "")}", Green);
        else
            Note("Not signed. It was made with an old version, so nobody can tell whether it was changed.", Gold);
        var live = q.Server.Length > 0 && q.Owner.Length > 0;
        if (live)
            Note($"It gets live updates from the owner's own server while you are inside the venue. That server sees your internet address, like any website. If you write in its chat, others see your character name.", White);
        void In(bool on)
        {
            pending = null;
            Tell("Inserted.");
            p.Do(() =>
            {
                p.Insert(q, on);
                p.Import(q);
            });
        }

        if (Button("Insert", Green, "\uf2db"))
            In(true);
        ImGui.SameLine();
        if (live && Button("Insert without updates", Gold))
            In(false);
        if (live)
            ImGui.SameLine();
        if (Button("Cancel", Red))
            pending = null;
    }

    private void Chip(Venue x)
    {
        ImGui.PushID(x.Place);
        var a = ImGui.GetCursorScreenPos();
        var w = ImGui.GetContentRegionAvail().X;
        var h = 58 * S;
        var b = a + new Vector2(w, h);
        var d = ImGui.GetWindowDrawList();
        var server = x.Server.Length > 0 && x.Owner.Length > 0;
        var mine = Plugin.Admin && p.Mine(x);
        var live = server && p.Inserted(x);
        var here = x == p.Here;
        var tint = live ? Green : Grey;
        Fill(d, a, b, A(Panel, .9f), 0, 0, 12 * S);
        Line(d, a, b, A(tint, .45f), 1.2f * S, 0, 0, 12 * S);
        var o = a + new Vector2(live || !server ? 8 : 18, 9) * S;
        var e = o + new Vector2(40, 40) * S;
        d.AddRectFilled(a, new(a.X + 6 * S, b.Y), A(tint, .8f));
        for (var i = 0; i < 5; i++)
        {
            var y = o.Y + (5 + i * 7) * S;
            d.AddRectFilled(new(o.X - 4 * S, y), new(o.X, y + 3 * S), A(Gold, .8f));
            d.AddRectFilled(new(e.X, y), new(e.X + 4 * S, y + 3 * S), A(Gold, .8f));
        }
        d.AddRectFilled(o, e, Tone(0x0A0812));
        d.AddRect(o, e, tint, 0, ImDrawFlags.None, 1.4f * S);
        Mid(d, Face.Icon, 17 * S, (o + e) / 2, tint, live ? "\uf1eb" : "\uf2db");
        Grime(d, o, e, x.Place.Length, 1.4f, A(White, .1f), A(0, .5f));
        var status = mine ? "Yours. Published from this tablet"
            : !server ? "No server, this copy stays as it is"
            : !live ? $"Ejected, copy from {Live.When(x.Stamp)}"
            : !here ? "Connects when you are there"
            : p.Live.State switch
        {
            Live.Link.On => "Live",
            Live.Link.Connecting => "Connecting",
            Live.Link.Lost => "No answer, trying again",
            _ => "Waiting"
        };
        if (mine && !server)
            status = "Yours, without a server";
        var right = b.X - ((server && !mine ? 146 : 0) + 48) * S;
        d.PushClipRect(a, new(right, b.Y), true);
        Text(d, Face.Title, 19 * S, a + new Vector2(72, 9) * S, White, x.Title + (here ? "   (you are here)" : ""));
        Plain(d, a + new Vector2(72, 34) * S, live && here && p.Live.State == Live.Link.On ? Green : Grey,
            $"{status}   |   code {Lock.Code(x.Owner)}", .88f);
        d.PopClipRect();
        ImGui.SetCursorScreenPos(new(right + 8 * S, a.Y + 14 * S));
        if (server && !mine)
        {
            if (Button(live ? "Eject" : "Insert", live ? Gold : Green, live ? "\uf052" : "\uf2db", 130 * S))
                p.Do(() => p.Insert(x, !live));
            Tip(live ? "Stops talking to the server. You keep this copy." : "Gets live updates again.");
            ImGui.SameLine(0, 8 * S);
        }

        if (Button("##r", Red, "\uf2ed", 32 * S, false, ImGui.GetIO().KeyCtrl))
            p.Do(() => p.Forget(x));
        Tip("Hold Ctrl to throw it away.");
        ImGui.SetCursorScreenPos(new(a.X, b.Y + 6 * S));
        ImGui.Dummy(default);
        ImGui.PopID();
    }
}

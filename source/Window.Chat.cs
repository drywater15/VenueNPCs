using System;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using static VenueNpcs.Skin;

namespace VenueNpcs;

public sealed partial class Window
{
    private string typed = "";
    private long lastLine;
    private bool refocus;

    private void Chatroom(ImDrawListPtr d, Vector2 a, Vector2 b)
    {
        var tint = Icon(Theme, "Chat");
        var live = p.Live;
        var v = p.Here;
        var mine = Plugin.Admin && v != null && p.Mine(v);
        Fill(d, a, b, Tone(0x0D0A1A, .86f), 0, 0, 14 * S, 0);
        Line(d, a, b, A(tint, .6f), 1.2f * S, 0, 0, 14 * S, 0);
        var bar = a + new Vector2(0, 28 * S);
        d.AddRectFilled(a, new(b.X, bar.Y), A(tint, .14f));
        var ts = Size(Face.Title, 18 * S, "CHATROOM");
        Fill(d, a, new(a.X + ts.X + 26 * S, bar.Y), tint, 0, 0, 9 * S, 0);
        Grime(d, a, new(a.X + ts.X + 16 * S, bar.Y), 23, 1.6f, A(White, .12f), A(Dark, .4f));
        Text(d, Face.Title, 18 * S, a + new Vector2(10 * S, 14 * S - ts.Y / 2), Dark, "CHATROOM");
        Bars(d, a + new Vector2(ts.X + 34 * S, 9 * S), 40 * S, 10 * S, A(tint, .5f), 61);

        var (why, how) = p.Twin ? ("PAUSED", "The Venue Admin Tablet is already on.") : v == null ? ("NO VENUE", "The chat opens when you are inside a venue.")
            : v.Server.Length == 0 || v.Owner.Length == 0
            ? ("LOCKED", mine ? "The chat needs a server. It is free, and the tablet sets it up for you."
            : "This venue has no server, so it has no chat.")
            : !p.Inserted(v) ? ("EJECTED", "Insert the chip of this venue to join the chat.")
            : live.CanChat ? ("", "")
            : live.State == Live.Link.On
            ? ("LOCKED", mine ? "Your server is from an older version. Update it under Share > Server."
            : "The server of this venue does not have the chat yet.")
            : live.State == Live.Link.Lost ? ("NO SIGNAL", "The server does not answer. Trying again.")
            : ("CONNECTING", "");
        if (why.Length > 0)
        {
            var m = new Vector2((a.X + b.X) / 2, (bar.Y + b.Y) / 2 - 24 * S);
            Hazard(d, new(a.X + 1, bar.Y), new(b.X - 1, bar.Y + 5 * S), A(Gold, .35f));
            Mid(d, Face.BigIcon, 30 * S, m - new Vector2(0, 26 * S), A(tint, .8f), why == "LOCKED" ? "\uf023"
                : why == "NO VENUE" ? "\uf3c5"
                : why == "EJECTED" ? "\uf052"
                : "\uf1eb");
            Mid(d, Face.Title, 24 * S, m + new Vector2(0, 8 * S), White, why);
            if (how.Length > 0)
            {
                var z = PlainSize(how, .92f);
                Plain(d, new(m.X - z.X / 2, m.Y + 25 * S), Grey, how, .92f);
            }
            if (why == "LOCKED" && mine)
            {
                ImGui.SetCursorScreenPos(new(m.X - 82 * S, m.Y + 50 * S));
                if (Button("Set up my server##chat", Violet, "\uf02d", 164 * S))
                {
                    app = App.Share;
                    page = 1;
                }
            }

            return;
        }

        if (live.Boss)
        {
            ImGui.SetCursorScreenPos(new(b.X - 36 * S, a.Y - S));
            if (Button("##wipe", Red, "\uf2ed", 32 * S, false, ImGui.GetIO().KeyCtrl))
                live.Wipe();
            Tip("Hold Ctrl to clear the chat for everyone.");
            ImGui.SetCursorScreenPos(new(b.X - 72 * S, a.Y - S));
            if (Button("##filter", Gold, "\uf3ed", 32 * S))
            {
                app = App.Share;
                page = 4;
            }
            Tip("Blocked words, staff badges and muted people");
        }

        var chat = live.Chat;
        ImGui.SetCursorScreenPos(new(a.X + 10 * S, bar.Y + 6 * S));
        Pane("chatlog", new(b.X - a.X - 14 * S, b.Y - bar.Y - 50 * S), true, true);
        var down = ImGui.GetScrollY() >= ImGui.GetScrollMaxY() - 4 * S;
        if (chat.Length == 0)
            Note("Nobody has said anything yet. The chat resets every day at 15:00 UTC, together with the game.",
                Grey);
        foreach (var l in chat)
        {
            if (live.Hidden.Contains(l.Who) && !l.Own)
                continue;
            ImGui.PushID(l.I.ToString());
            ImGui.BeginGroup();
            ImGui.TextColored(V(A(Grey, .7f)),
                DateTimeOffset.FromUnixTimeMilliseconds(Math.Clamp(l.T, 0, 253402300799999))
                .LocalDateTime.ToString("HH:mm"));
            ImGui.SameLine(0, 6 * S);
            if (l.Own)
                Plate("OWNER", Gold);
            else if (l.Badge.Length > 0)
                Plate(l.Badge.ToUpperInvariant(), Pink);

            ImGui.TextColored(V(l.Own ? Gold : l.Badge.Length > 0 ? Pink : l.Name == p.Me.Name ? Green : tint), Letters.Show(l.Name));
            ImGui.SameLine(0, 7 * S);
            Wrapped(l.Text);
            ImGui.EndGroup();
            if (ImGui.IsItemHovered())
            {
                if (l.World.Length > 0)
                    ImGui.SetTooltip($" {l.Name}@{l.World} \n Right click for more ");
                if (ImGui.IsMouseReleased(ImGuiMouseButton.Right))
                    ImGui.OpenPopup("line");
            }

            ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, new Vector2(10, 8) * S);
            if (ImGui.BeginPopup("line"))
            {
                if (ImGui.MenuItem("Copy"))
                    ImGui.SetClipboardText($"{l.Name}: {l.Text}");
                if (!l.Own && ImGui.MenuItem("Hide this person for me"))
                    live.Hidden.Add(l.Who);
                if (live.Boss)
                {
                    if (ImGui.MenuItem("Delete for everyone"))
                        live.Delete(l);
                    if (!l.Own && ImGui.MenuItem("Mute until the chat resets"))
                        live.Mute(l);
                    if (!l.Own && v != null && ImGui.BeginMenu("Give a staff badge"))
                    {
                        Hire(v, l);
                        ImGui.EndMenu();
                    }
                }
                ImGui.EndPopup();
            }

            ImGui.PopStyleVar();

            ImGui.PopID();
        }

        var newest = chat.Length > 0 ? chat[^1].I : 0;
        if (newest != lastLine && (down || lastLine == 0))
            ImGui.SetScrollHereY(1);
        lastLine = newest;
        ImGui.EndChild();

        if (live.Hint.Length > 0 && p.Now - live.HintAt < 4)
            Plain(d, new(a.X + 12 * S, b.Y - 50 * S), Gold, live.Hint, .9f);
        ImGui.SetCursorScreenPos(new(a.X + 10 * S, b.Y - 36 * S));
        ImGui.SetNextItemWidth(b.X - a.X - 66 * S);
        if (refocus)
        {
            ImGui.SetKeyboardFocusHere();
            refocus = false;
        }

        var enter = ImGui.InputTextWithHint(
            "##say", "Say something as " + (p.Me.Name.Length > 0 ? p.Me.Name : "you"), ref typed, 300,
            ImGuiInputTextFlags.EnterReturnsTrue);
        ImGui.SameLine(0, 6 * S);
        if ((Button("##send", tint, "\uf1d8", 36 * S) || enter) && typed.Trim().Length > 0 && p.Me.Name.Length > 0)
        {
            live.Say(typed.Trim(), p.Me.Name, p.WorldName(p.Me.World));
            typed = "";
            refocus = true;
        }
    }

    private static void Plate(string s, uint c)
    {
        var q = ImGui.GetCursorScreenPos();
        var o = Size(Face.Title, 13 * S, s);
        var d = ImGui.GetWindowDrawList();
        var h = ImGui.GetTextLineHeight();
        Fill(d, q + new Vector2(0, 1 * S), q + new Vector2(o.X + 8 * S, h), c);
        Text(d, Face.Title, 13 * S, q + new Vector2(4 * S, (h - o.Y) / 2 + .5f * S), Dark, s);
        ImGui.Dummy(new(o.X + 8 * S, h));
        ImGui.SameLine(0, 5 * S);
    }

    private string rank = "";
    private void Hire(Venue v, Live.Line l)
    {
        void Give(string s)
        {
            p.Live.Badge(l, s);
            rank = "";
            ImGui.CloseCurrentPopup();
        }
        var job = v.People.FirstOrDefault(x => x.Name == l.Name)?.Card.Job.Trim() ?? "";
        foreach (var x in new[] { job, "Staff", "Manager", "Security", "Host", "Bartender" }.Where(x => x.Length is > 0 and <= 16).Distinct())
            if (ImGui.MenuItem(x))
                Give(x);
        ImGui.SetNextItemWidth(150 * S);
        if (ImGui.InputTextWithHint("##rank", "Your own, then Enter", ref rank, 16, ImGuiInputTextFlags.EnterReturnsTrue)
            && rank.Trim().Length > 0)
            Give(rank.Trim());
    }

    private static void Wrapped(string s)
    {
        ImGui.PushStyleColor(ImGuiCol.Text, White);
        var cut = Letters.Fit(s, ImGui.GetContentRegionAvail().X, x => ImGui.CalcTextSize(Letters.Show(x)).X);
        ImGui.TextUnformatted(Letters.Show(s[..cut].Trim()));
        var rest = s[cut..].TrimStart();
        if (rest.Length > 0)
            Note(rest, White);
        ImGui.PopStyleColor();
    }

    private static void Stat(ImDrawListPtr d, Vector2 p, string v, string l, uint c)
    {
        Text(d, Face.Title, 32 * S, p, c, v);
        Text(d, Face.Title, 14 * S, p + new Vector2(0, 35 * S), Grey, l);
    }

    private void Inside(ImDrawListPtr d, Vector2 a, Vector2 b)
    {
        var dock = 62 * S;
        d.AddRectFilled(a, new(a.X + dock, b.Y), Tone(0x08060F, .85f));
        d.AddLine(new(a.X + dock, a.Y), new(a.X + dock, b.Y), A(Cyan, .25f), S);
        var y = a.Y + 12 * S;
        foreach (var t in Apps.Prepend((a: App.Home, name: "Home", icon: "\uf015", tint: White, sub: "")))
        {
            var p0 = new Vector2(a.X + 9 * S, y);
            var p1 = p0 + new Vector2(44, Apps.Length > 8 ? 40 : 44) * S;
            ImGui.SetCursorScreenPos(p0);
            if (ImGui.InvisibleButton("dock" + t.name, p1 - p0))
            {
                app = t.a;
                note = "";
            }

            var on = app == t.a;
            var hot = ImGui.IsItemHovered();
            if (hot)
                ImGui.SetTooltip(" " + t.name + " ");
            if (on || hot)
                Fill(d, p0, p1, A(t.tint, on ? .25f : .12f), 0, 0, 9 * S, 0);
            if (on)
            {
                Fill(d, p0, p1, t.tint, 0, 0, 9 * S, 0);
                Grime(d, p0, p1 - new Vector2(9 * S, 0), 77, 1.4f, A(White, .1f), A(Dark, .35f));
                d.AddRectFilled(new(a.X, p0.Y), new(a.X + 4 * S, p1.Y), t.tint);
            }

            Mid(d, Face.BigIcon, 20 * S, (p0 + p1) / 2, on ? Dark : hot ? t.tint : Grey, t.icon);
            y += (Apps.Length > 8 ? 44.5f : 52) * S;
        }
        var me = Apps.FirstOrDefault(t => t.a == app);
        if (me.name == null)
            return;
        Glitch(d, 30 * S, a + new Vector2(82, 10) * S, me.name.ToUpperInvariant());
        var tx = Size(Face.Title, 30 * S, me.name.ToUpperInvariant()).X;
        Bars(d, a + new Vector2(98 * S + tx, 22 * S), 60 * S, 12 * S, A(me.tint, .55f), (int)me.a);
        d.AddLine(a + new Vector2(168 * S + tx, 33 * S), new(b.X - 96 * S, a.Y + 33 * S), A(me.tint, .4f), S);
        Hazard(d, new(b.X - 90 * S, a.Y + 24 * S), new(b.X - 22 * S, a.Y + 34 * S), A(me.tint, .75f));

        ImGui.SetCursorScreenPos(a + new Vector2(82, 52) * S);
        Pane("page", new Vector2(b.X - a.X - 100 * S, b.Y - a.Y - 66 * S),
            app is not (App.Crew or App.Regulars or App.Profiles or App.Browse or App.Menu), true);
        if (p.Problem is { } err)
        {
            Note("Stopped after an error: " + err, Red);
            if (Button("Try again", Red))
                p.Do(p.Restart);
        }

        if (Plugin.Admin && p.Here is { } other && !p.Mine(other)
            && app is (App.Crew or App.Profiles or App.Regulars or App.Menu or App.Info or App.Style))
            Sealed(other);
        else
            switch (app)
            {
                case App.Crew:
                    if (Need())
                        Crew(p.Here!);
                    break;
                case App.Profiles:
                    if (Need())
                        Profiles(p.Here!);
                    break;
                case App.Browse:
                    if (Need())
                        Browse(p.Here!);
                    break;
                case App.Info:
                    if (Need())
                    {
                        if (Plugin.Admin)
                            VenuePage(p.Here!);
                        else
                            Info(p.Here!);
                    }
                    break;
                case App.Menu:
                    if (Need())
                    {
                        if (Plugin.Admin)
                            MenuEditor(p.Here!);
                        else
                            MenuCard(p.Here!, ImGui.GetContentRegionAvail());
                    }
                    break;
                case App.Regulars:
                    if (Need())
                        Regulars(p.Here!);
                    break;
                case App.Share:
                    Sharing();
                    break;
                case App.Test:
                    if (Need())
                        Test(p.Here!);
                    break;
                case App.Setup:
                    Setup();
                    break;
                case App.Style:
                    if (Need())
                        Style(p.Here!);
                    break;
            }

        ImGui.EndChild();
    }

    private void Pane(string id, Vector2 size, bool scroll, bool first = false)
    {
        ImGui.BeginChild(id, size, false, scroll ? ImGuiWindowFlags.None
            : ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse);
        if (!first)
            ImGui.SetWindowFontScale(p.Cfg.Size);
    }

    private bool Need()
    {
        if (p.Here != null)
            return true;
        if (p.Twin)
        {
            Note("The Venue Admin Tablet is already running, so this one is paused. You only need one of them.",
                Gold);
            return false;
        }

        if (p.Place == null)
        {
            Note("Waiting for the room to load. NPCs are put away during group pose and cutscenes.", Gold);
            return false;
        }

        if (!Plugin.Admin)
        {
            Note("You have no chip for this room. Insert one to see who works here.", White);
            if (Button("Insert a chip", Pink, "\uf2db"))
                app = App.Share;
            return false;
        }
        Note("There is no venue set up in this room yet.", White);
        if (Button("Set one up here", Cyan, "\uf067"))
            p.Do(() =>
            {
                if (p.Place != null && p.Here == null)
                    p.Create();
            });
        return false;
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using static VenueNpcs.Skin;

namespace VenueNpcs;

public sealed partial class Window
{
    private string address = "";
    private Venue? addressOf;

    private void Server(Venue v)
    {
        if (addressOf?.Place != v.Place)
        {
            addressOf = v;
            address = v.Server;
        }

        if (v.Server.Length > 0)
        {
            Head("Publish", Green);
            var sent = p.Cfg.Published.GetValueOrDefault(v.Owner);
            Note(sent == null ? "Nothing has been published from this tablet yet."
                : p.Unpublished ? $"You changed something since {Live.When(sent.Stamp)}. Guests see it once you publish."
                : $"Guests have your latest version, published {Live.When(sent.Stamp)}.",
                p.Unpublished || sent == null ? Gold
                : Green);
            if (Button(p.Live.Busy ? "Working" : "Publish now", Green, "\uf0ee", 0, false, !p.Live.Busy))
                p.Do(() =>
                {
                    if (p.Mine(v))
                        p.Live.Publish(v, p.Cfg.Keys[v.Owner]);
                });
            if (p.Live.Behind)
            {
                ImGui.SameLine();
                if (Button("Load the server's version", Gold, "\uf019", 0, false, !p.Live.Busy))
                    p.Live.Take(v);
                Tip("Replaces what you have here. Changes you did not publish are lost.");
            }

            if (p.Live.Message.Length > 0)
                Note(p.Live.Message, p.Live.Good ? Green : Red);
        }
        var old = v.Server.Length > 0 && p.Live.Checked && p.Live.Version < Cloud.Version;
        if (v.Server.Length == 0 || old || renew)
            Assistant(v, old);

        Head(v.Server.Length == 0 ? "Or use a server you already have" : "Your server", Cyan);
        ImGui.TextColored(V(Grey), "Address");
        if (p.Now > revealed)
            reveal = false;
        ImGui.SetNextItemWidth(ImGui.GetContentRegionAvail().X - 232 * S);
        if (ImGui.InputTextWithHint("##addr", "The address of your server", ref address, 150, reveal ? ImGuiInputTextFlags.None : ImGuiInputTextFlags.Password))
        {
            v.Server = Share.Address(address);
            p.Changed();
        }
        else if (!ImGui.IsItemActive() && v.Server.Length > 0 && Share.Address(address) != v.Server)
            address = v.Server;

        ImGui.SameLine();
        if (Button("##eye", Grey, reveal ? "\uf070" : "\uf06e", 34 * S))
            (reveal, revealed) = (!reveal, p.Now + 10);
        Tip(reveal ? "Hide it" : "Show it for ten seconds. It can contain your name, so not while you are streaming.");
        ImGui.SameLine();
        if (Button("Test connection", Cyan, "\uf1e6", 0, false, v.Server.Length > 0 && !p.Live.Busy))
            p.Live.Test(v);
        if (address.Trim().Length > 0 && v.Server.Length == 0)
            Note("That is not an address. Copy it from Cloudflare, it usually ends in workers.dev.", Gold);
        if (Live.Personal(v.Server))
        {
            Note("Your address could give away who you are. Cloudflare often makes the middle part from your email. The tablet hides it, but it is inside every venue file, so somebody who looks for it can find it.", Gold);
            if (Button("Change it on Cloudflare", Gold, "\uf08e"))
                Browse("https://dash.cloudflare.com/?to=/:account/workers-and-pages");
            ImGui.SameLine();
            ImGui.AlignTextToFramePadding();
            ImGui.TextColored(V(Grey), "How: Manual, \"Hide who I am\"");
        }

        if (Button("Help and manual", Violet, "\uf02d"))
            page = 3;
        if (v.Server.Length > 0 && !old && !renew)
        {
            ImGui.SameLine();
            if (Button("Set up again", Grey, "\uf2f1"))
                renew = true;
            Tip("If something is broken, or you want to use another Cloudflare account.");
        }
    }

    private bool reveal;
    private double revealed;
    private string key = "";
    private bool renew, working;
    private void Assistant(Venue v, bool old)
    {
        var busy = p.Live.Busy;
        if (working && !busy)
        {
            working = false;
            if (p.Live.Good && p.Live.Accounts.Count == 0)
            {
                key = "";
                renew = false;
            }
        }
        if (v.Server.Length == 0)
        {
            Head("Before you start", Gold);
            Note("Do not use anything personal: no private email, no real name, not your everyday account. A new email just for the venue is best. Do not stream or share your screen while you set this up.", White);
            Head("Set up my server", Green);
            Note("A server lets you update every guest's tablet with one button, and it opens the chatroom. It runs on your own free Cloudflare account. The tablet does the work, you only need to give it a key.", White);
            Step(1, "Make a Cloudflare account", "It is free. Use an email address without your real name in it, because Cloudflare can make your server address from it. Confirm the email they send you.", "Open Cloudflare", () => Browse("https://dash.cloudflare.com/sign-up"));
        }
        else
        {
            Head(old ? "Your server needs an update" : "Set up again", Gold);
            Note(old ? "This tablet can do more than your server. Updating keeps your venue, the chat rules and the staff badges."
                : "This repairs your server, or makes a new one if you use another account.", White);
        }

        var n = v.Server.Length == 0 ? 2 : 1;
        Step(n, "Make a key", "Everything is filled in already. Press Continue to summary, then Create Token, and copy the long code it shows you.", "Open the key page", () => Browse(Cloud.KeyPage));
        Step(n + 1, "Paste the key here", "It goes to Cloudflare only, and the tablet forgets it when it is done. Do not show it to anyone.", null, null);
        ImGui.Indent(42 * S);
        ImGui.SetNextItemWidth(300 * S);
        ImGui.InputTextWithHint("##key", "The code from Cloudflare", ref key, 250, ImGuiInputTextFlags.Password);
        ImGui.SameLine();
        var good = Cloud.Clean(key);
        if (Button(busy ? "Working" : v.Server.Length == 0 ? "Set up my server" : "Update my server", Green, "\uf0d0", 0, false, !busy && good != null))
        {
            working = true;
            p.Live.Install(v, good!);
        }
        if (key.Trim().Length > 0 && good == null)
            Note("That is not the whole key.", Gold);
        if (p.Live.Accounts.Count > 1 && good != null)
            foreach (var (id, name) in p.Live.Accounts)
            {
                ImGui.PushID(id);
                if (Button(name, Cyan, "", 0, false, !busy))
                {
                    working = true;
                    p.Live.Install(v, good, id);
                }

                ImGui.PopID();
            }

        if (v.Server.Length == 0 && p.Live.Message.Length > 0)
            Note(p.Live.Message, p.Live.Good ? Green : Red);
        ImGui.Unindent(42 * S);
        ImGui.Dummy(new(0, 4 * S));
    }

    private bool byHand;
    private void Manual(Venue? own)
    {
        Head("What this is for", Violet);
        Note("Without a server, you send everybody a new venue file whenever something changes. With one, you press Publish and their tablets update while they are in your venue. It also opens the chatroom on the home screen. It is optional, and guests never need an account.", White);
        Note("The server is yours alone, on your own Cloudflare account. The free plan is enough.", Grey);
        Head("Setup", Violet);
        Step(1, "Let the tablet do it", "Stand inside your venue and open the Server page. It takes you through it: make a free Cloudflare account, make a key, paste it. The tablet creates the server and publishes your venue.", "Go to Server", () => page = 1);
        Step(2, "Hand out the chip", "Save the venue file again and send that one. Files you sent before do not know about the server yet.", "Go to Files", () => page = 0);
        Step(3, "Publish your changes", "Press Publish now on the Server page whenever you changed something and want guests to see it.", "Go to Server##2", () => page = 1);

        Head("If something does not work", Gold);
        Fix("\"Cloudflare did not accept the key\"", "Make a new one with the button on the Server page and copy all of it. Cloudflare shows it only once.");
        Fix("\"Cloudflare says: ...\" something about your email", "Open the email Cloudflare sent you and confirm your address, then try again.");
        Fix("\"The server could not be reached\"", "A brand new server can need a few minutes. If it stays like that, press Set up again on the Server page.");
        Fix("\"OWNER setting is empty\" or \"a different owner code\"", "Press Set up again on the Server page. The tablet puts the right code in.");
        Fix("\"There is a version on the server that this tablet does not know\"", "Another manager published in the meantime. Load the server's version first, then make your changes again.");
        Fix("Guests still see the old version", "They need a chip you saved after setting up the server, it has to be inserted, and they have to be inside the venue.");
        Fix("The chat stays locked, or your server is from an older version", "The Server page offers an update. You need a new key for it, that takes a minute.");
        Fix("Hide who I am",
            "The middle part of your server address (the bit before workers.dev) belongs to your Cloudflare account and is often made from your email. On Cloudflare, open Workers & Pages and press Change next to Your subdomain. Pick something neutral. Then press Set up again on the Server page, save the venue file again and hand that one out. Old files have the old address in them. If you have other projects on that account, their addresses change too.");
        Fix("Somebody misbehaves in the chat",
            "Right click their message to delete it or to mute them until the next reset. Under Share > Chat rules you can also block words and links, slow the chat down, or close it for a while. The chat empties itself every day at 15:00 UTC.");
        Fix("Staff should stand out in the chat",
            "Right click one of their messages and give them a badge, with any text you like. It is tied to their tablet and that character, so nobody can copy it. If they get a new PC, just give it again. Take it away under Share > Chat rules.");
        Fix("You have more than one venue", "Every venue gets its own server. Do the setup again inside the other one, the tablet keeps them apart.");

        Head("Protect your privacy", Red);
        Note("Use a separate email for Cloudflare (and GitHub), without your real name, birthday or anything else about you. Cloudflare can turn the first part of it into your server address, and that address is in every venue file.", White);
        Note("Also keep real names, private links and personal pictures out of the venue name, menu, profiles and links. Everyone with your chip can read them.", White);
        Note("Guests: the server of a venue sees your internet address, like any website. Eject the chip if you do not want that.", Grey);
        Head("Keep this safe", Red);
        Note("The Cloudflare key can change every server on your Cloudflare account. The tablet does not save it. You can delete it on Cloudflare after the setup and make a new one when you need it.", White);
        if (Button("Show my keys on Cloudflare", Gold, "\uf08e"))
            Browse("https://dash.cloudflare.com/profile/api-tokens");
        Note("Your owner key is something else. Whoever has it and its password can change your venue. Save a copy of it, and never upload it to GitHub or Cloudflare.", White);
        if (Button("Go to Owner key", Gold, "\uf084"))
            page = 2;

        Head("By hand", Grey);
        Switch("I would rather do it myself, with GitHub", ref byHand, Grey);
        if (!byHand)
            return;
        Step(1, "Make both accounts", "Use an email without your real name, and a neutral user name. Your copy on GitHub is public unless you tick private. You need one account on GitHub, which keeps your copy of the server script, and one on Cloudflare, which runs it.", "Open GitHub", () => Browse("https://github.com/signup"));
        Step(2, "Copy your owner code", own != null ? "It tells the server that only you may publish. The code is not secret." : "Stand inside your venue to copy it.", "Copy owner code", () =>
        {
            ImGui.SetClipboardText(own!.Owner);
            Tell("Owner code copied.");
        }, own != null);
        Said();
        Step(3, "Create the server", "Connect GitHub when it asks. If there is a field called OWNER, paste the owner code there. Leave everything else as it is, also the boxes under Advanced settings, and press Deploy.", "Open the setup page", () => Browse(Site.Deploy));
        Step(4, "Check the owner code", "If there was no such field: on Cloudflare, open Workers & Pages, choose your server, then Settings. Under Variables and Secrets, add a Secret named OWNER with your owner code, and press Deploy.", null, null);
        Step(5, "Connect the tablet", "Copy the address of the server, it ends in workers.dev. Paste it on the Server page and press Test connection.", "Go to Server##3", () => page = 1);
        Note("To update it later, replace src/index.js in your copy on GitHub with the new file.", Grey);
        if (Button("Open the new server file", Grey, "\uf08e"))
            Browse(Site.Script);
    }

    private static void Fix(string what, string how)
    {
        Note(what, White);
        ImGui.Indent(14 * S);
        Note(how, Grey);
        ImGui.Unindent(14 * S);
        ImGui.Dummy(new(0, 4 * S));
    }

    private static void Browse(string url) => Dalamud.Utility.Util.OpenLink(url);

    private static void Step(int n, string title, string text, string? button, Action? act, bool can = true)
    {
        var a = ImGui.GetCursorScreenPos();
        var d = ImGui.GetWindowDrawList();
        Fill(d, a, a + new Vector2(30, 30) * S, Violet, 0, 0, 8 * S);
        Mid(d, Face.Title, 19 * S, a + new Vector2(15, 15) * S, Dark, n.ToString());
        ImGui.SetCursorScreenPos(a + new Vector2(42 * S, 0));
        ImGui.BeginGroup();
        var o = ImGui.GetCursorScreenPos();
        Text(d, Face.Title, 19 * S, o + new Vector2(0, 4 * S), White, title);
        ImGui.Dummy(new(0, 24 * S));
        Note(text, Grey);
        if (button != null && Button(button, Violet, "", 0, false, can))
            act!();
        ImGui.EndGroup();
        ImGui.Dummy(new(0, 4 * S));
    }

    private void Tell(string s)
    {
        note = s;
        noteUntil = p.Now + 12;
    }

    private void Said()
    {
        if (note.Length > 0 && p.Now < noteUntil)
            Note(note, Gold);
    }

    private void Attempt(Action a)
    {
        try
        {
            a();
        }
        catch (Exception e)
        {
            Tell(e is FormatException or System.Text.Json.JsonException ? "That is not a venue code." : e.Message);
            Plugin.Log.Warning(e, "share");
        }
    }

    private void Test(Venue v)
    {
        Switch("Fast test: count minutes as seconds", ref p.Quick, Green);
        ImGui.SameLine(0, 24 * S);
        if (Button("Forget everyone", Pink, "\uf12d"))
            p.Do(p.Forget);
        Note("The times are set for each NPC, under Crew > Chat. The fast test only counts on this PC.", Grey);
        if (!v.Npcs.Any(n => n.Talks && n.Show))
            Note("Nobody here talks yet. Turn on Chat options for an NPC.", Gold);
        Head("In sight", Green);
        if (ImGui.BeginTable("g", 4, ImGuiTableFlags.RowBg | ImGuiTableFlags.BordersInnerH))
        {
            foreach (var h in new[]
            {
                "Guest",
                "Here for",
                "In the circle of",
                "Last spoken to"
            }

            )
                ImGui.TableSetupColumn(h);
            ImGui.TableHeadersRow();
            foreach (var (id, g) in p.Around.OrderBy(x => x.Value.Name).ToList())
            {
                var talkers = v.Npcs.Where(n => n.Talks && n.Show && p.Circles.ContainsKey(n.Id)).ToList();
                var near = talkers.Where(n => p.Circles[n.Id].Holds(id)).Select(n => n.Name).ToList();
                var last = talkers.Select(n => (n.Name, t: p.Circles[n.Id].Spoke(id))).Where(x => x.t != null).OrderByDescending(x => x.t).FirstOrDefault();
                ImGui.TableNextRow();
                ImGui.TableNextColumn();
                ImGui.TextUnformatted(Letters.Show(g.Name));
                ImGui.TableNextColumn();
                ImGui.TextUnformatted(Time(p.Now - g.Since));
                ImGui.TableNextColumn();
                ImGui.TextColored(V(near.Count > 0 ? Green : Grey), near.Count > 0 ? Letters.Show(string.Join(", ", near)) : "-");
                ImGui.TableNextColumn();
                ImGui.TextUnformatted(last.t is { } t ? $"{Letters.Show(last.Name)}, {Time(p.Now - t)} ago" : "-");
            }

            ImGui.EndTable();
        }
    }

    private static Theme Copy(Theme t) => new()
    {
        Main = t.Main,
        Second = t.Second,
        Third = t.Third,
        Frame = t.Frame,
        Screen = t.Screen,
        Wear = t.Wear,
        Icons = new(t.Icons),
        V = t.V
    };

    private void Colours(Theme t)
    {
        void One(string label, uint now, Action<uint> set)
        {
            var c = new Vector3(now >> 16 & 255, now >> 8 & 255, now & 255) / 255;
            ImGui.SetNextItemWidth(170 * S);
            if (ImGui.ColorEdit3(label, ref c, ImGuiColorEditFlags.DisplayHex))
            {
                set(Rgb(c.X * 255 + .5f, c.Y * 255 + .5f, c.Z * 255 + .5f));
                p.Changed();
            }
        }

        var x = ImGui.GetCursorPosX();
        One("Main", t.Main, c => t.Main = c);
        ImGui.SameLine(x + 290 * S);
        One("Frame", t.Frame, c => t.Frame = c);
        One("Second", t.Second, c => t.Second = c);
        ImGui.SameLine(x + 290 * S);
        One("Screen", t.Screen, c => t.Screen = c);
        One("Third", t.Third, c => t.Third = c);
        ImGui.SameLine(x + 290 * S);
        if (Button("Start over", Grey, "\uf2ea"))
        {
            var n = new Theme();
            (t.Main, t.Second, t.Third, t.Frame, t.Screen) = (n.Main, n.Second, n.Third, n.Frame, n.Screen);
            p.Changed();
        }
        var wear = t.Wear * 100;
        ImGui.SetNextItemWidth(260 * S);
        if (ImGui.SliderFloat("Wear and dirt", ref wear, 0, 100, "%.0f%%"))
        {
            t.Wear = Math.Clamp(wear / 100, 0, 1);
            p.Changed();
        }
        Head("Heading font", Violet);
        for (var f = 0; f < Fonts.Length; f++)
        {
            if (f > 0)
                ImGui.SameLine();
            if (Button(Fonts[f].name, Violet, "", 120 * S, t.Font == f))
            {
                t.Font = f;
                p.Changed();
            }
        }
        Head("Icons", Violet);
        var names = Plugin.Admin ? Share.IconNames : ["Crew", "Menu", "Venue", "Share", "Setup"];
        var x1 = ImGui.GetCursorPosX();
        var i = 0;
        var per = 5;
        foreach (var n in names)
        {
            if (i % per > 0)
                ImGui.SameLine(x1 + i % per * 148 * S);
            i++;
            var u = Icon(t, n);
            var c = new Vector3(u & 255, u >> 8 & 255, u >> 16 & 255) / 255;
            if (ImGui.ColorEdit3("##i" + n, ref c, ImGuiColorEditFlags.NoInputs))
            {
                t.Icons[n] = Rgb(c.X * 255 + .5f, c.Y * 255 + .5f, c.Z * 255 + .5f);
                p.Changed();
            }

            var icon = Apps.FirstOrDefault(q => q.name == n || n == "Share" && q.a == App.Share).icon ?? "";
            ImGui.SameLine(0, 6 * S);
            var o = ImGui.GetCursorScreenPos();
            var h = ImGui.GetFrameHeight();
            Mid(ImGui.GetWindowDrawList(), Face.Icon, 14 * S, o + new Vector2(10 * S, h / 2), u, icon);
            Plain(ImGui.GetWindowDrawList(), o + new Vector2(24 * S, 6 * S), White, n);
            ImGui.Dummy(new(90 * S, h));
        }

        if (Button("All in the main colour", Cyan))
        {
            foreach (var n in names)
                t.Icons[n] = t.Main;
            p.Changed();
        }

        ImGui.SameLine();
        if (Button("Back to normal", Grey, "\uf2ea"))
        {
            t.Icons.Clear();
            p.Changed();
        }
    }

    private static readonly (string name, uint main, uint second, uint third, uint frame, uint screen)[] Sets =
        [("Rust", 0xFF5140, 0x4FD1C0, 0xE3C15A, 0x2A2726, 0x110D0D),
        ("Neon", 0x23E6F2, 0xFF3D81, 0xFFC23D, 0x23222E, 0x120C22),
        ("Absinthe", 0x7CFF6B, 0x2FD9A0, 0xE6FF5C, 0x1F2822, 0x0A1810),
        ("Glacier", 0x8FD8FF, 0x6C8CFF, 0xE3F4FF, 0x28303A, 0x0B1626),
        ("Velvet", 0xE7B65C, 0xC0395E, 0xF3DFA8, 0x2B2023, 0x1E0A14),
        ("Mono", 0xDADDE6, 0x9298A8, 0xFFFFFF, 0x26272B, 0x0E0F12), ];

    private void Style(Venue v)
    {
        var t = v.Look;
        Head("Ready-made", Violet);
        for (var i = 0; i < Sets.Length; i++)
        {
            var q = Sets[i];
            if (i > 0)
                ImGui.SameLine();
            var on = (t.Main, t.Second, t.Third, t.Frame, t.Screen) == (q.main, q.second, q.third, q.frame, q.screen);
            if (ImGui.InvisibleButton("set" + q.name, new(112 * S, 46 * S)))
            {
                (t.Main, t.Second, t.Third, t.Frame, t.Screen) = (q.main, q.second, q.third, q.frame, q.screen);
                p.Changed();
            }

            var a = ImGui.GetItemRectMin();
            var b = ImGui.GetItemRectMax();
            var d = ImGui.GetWindowDrawList();
            var hot = ImGui.IsItemHovered();
            Fill(d, a, b, C(q.screen), 0, 0, 10 * S, 0);
            Line(d, a, b, on ? White : A(C(q.main), hot ? 1 : .6f), (on ? 2 : 1.2f) * S, 0, 0, 10 * S, 0);
            Plain(d, a + new Vector2(10, 7) * S, White, q.name);
            var k = 0;
            foreach (var c in new[]
            {
                q.main,
                q.second,
                q.third,
                q.frame
            }
            )
            {
                d.AddRectFilled(a + new Vector2(10 + k * 20, 30) * S, a + new Vector2(26 + k * 20, 37) * S, C(c));
                k++;
            }
        }

        Backdrop(v, t);
        Head("Colours", Violet);
        Colours(t);
    }

    private void Backdrop(Venue v, Theme t)
    {
        Head("Background", Violet);
        Tabs("scene", ["Skyline", "Picture", "Plain"], ref scene, Violet);
        if (sceneOf != v)
        {
            sceneOf = v;
            scene = t.Scene;
        }

        if (scene != t.Scene)
        {
            t.Scene = scene;
            p.Changed();
        }

        if (t.Scene != 1)
        {
            Note(t.Scene == 0 ? "A city under smog and rain, in your colours." : "A quiet blend of your colours.",
                Grey);
            return;
        }

        if (Button(busy ? "Loading" : t.Picture.Length > 0 ? "Change picture" : "Add picture", Violet, "\uf03e", 0,
            false, !busy))
            files.OpenFileDialog("Choose a background", "Pictures{.png,.jpg,.jpeg,.webp,.bmp}", (ok, path) =>
            {
                if (ok)
                    Load(n => t.Picture = n, path, Pictures.Wall);
            });
        if (t.Picture.Length > 0)
        {
            ImGui.SameLine();
            if (Button("Remove", Red, "\uf00d"))
            {
                t.Picture = "";
                p.Changed();
            }

            ImGui.SameLine();
            var all = t.Everywhere;
            if (Switch("Behind the apps too", ref all, Violet))
            {
                t.Everywhere = all;
                p.Changed();
            }

            var x = ImGui.GetCursorPosX();
            void Bar(string l, float v, float lo, float hi, Action<float> set, bool second)
            {
                if (second)
                    ImGui.SameLine(x + 330 * S);
                ImGui.SetNextItemWidth(200 * S);
                if (ImGui.SliderFloat(l, ref v, lo, hi, "%.2f"))
                {
                    set(Math.Clamp(v, lo, hi));
                    p.Changed();
                }
            }
            Bar("Zoom", t.Zoom, 1, 4, y => t.Zoom = y, false);
            Bar("Colour tint", t.Tint, 0, .8f, y => t.Tint = y, true);
            Bar("Left and right", t.Across, 0, 1, y => t.Across = y, false);
            Bar("Up and down", t.Focus, 0, 1, y => t.Focus = y, true);
            var dim = t.Dim;
            ImGui.SetNextItemWidth(200 * S);
            if (ImGui.SliderFloat("Darken", ref dim, 0, .9f, "%.2f"))
            {
                t.Dim = Math.Clamp(dim, 0, .9f);
                p.Changed();
            }
        }
        else
            Note("Wide pictures work best. Guests see the same background.", Grey);
        Said();
    }

    private int scene;
    private Venue? sceneOf;

    private static readonly string[] Hans = ["Japanese style", "Traditional Chinese style", "Simplified Chinese style", "Korean style"];
    private float size = -1;

    private void Setup()
    {
        Head("NPCs", Violet);
        var on = p.Cfg.On;
        if (Switch("Show NPCs", ref on, Green))
        {
            p.Cfg.On = on;
            p.Changed();
        }
        if (Plugin.Admin && p.Here is { } v && p.Mine(v))
        {
            Head("Venue name", Violet);
            var t = v.Title;
            ImGui.SetNextItemWidth(300 * S);
            if (ImGui.InputText("##title", ref t, 60))
            {
                v.Title = t;
                p.Changed();
            }
        }

        if (!Plugin.Admin)
        {
            Head("My colours", Violet);
            var own = p.Cfg.Own != null;
            if (Switch("Use my own colours", ref own, Violet))
            {
                p.Cfg.Own = own ? Copy(p.Look) : null;
                p.Changed();
            }
            if (p.Cfg.Own is { } o)
                Colours(o);
            else
                Note("The tablet follows the design of the venue.", Grey);
        }

        if (Plugin.Admin)
        {
            Head("Live updates", Violet);
            Note("With your own free server, guests get your changes by themselves and the chatroom opens.",
                Grey);
            if (Button("Server setup manual", Violet, "\uf02d"))
            {
                app = App.Share;
                page = 3;
            }
        }
        Head("Languages", Violet);
        ImGui.SetNextItemWidth(300 * S);
        if (ImGui.BeginCombo("##han", Hans[Math.Clamp(p.Cfg.Han, 0, 3)]))
        {
            for (var k = 0; k < Hans.Length; k++)
                if (ImGui.Selectable(Hans[k], k == p.Cfg.Han))
                {
                    p.Cfg.Han = k;
                    p.Changed();
                }

            ImGui.EndCombo();
        }
        Note("Names and messages show up in the script they were written in. The same Chinese character is drawn a little differently in each country, so pick the one you are used to.", Grey);
        Head("Pop-out", Violet);
        foreach (var side in new[] { false, true })
        {
            if (side)
                ImGui.SameLine();
            if (Button(side ? "Right side" : "Left side", Violet, side ? "\uf101" : "\uf100", 140 * S, p.Cfg.Right == side) && p.Cfg.Right != side)
            {
                p.Cfg.Right = side;
                slide = 0;
                p.Changed();
            }
        }
        Note($"Click the arrow to put the tablet away or pull it out, or type {Plugin.Command}. Drag the arrow to move it up or down.", Grey);
        Head("Tablet size", Violet);
        if (size < 0)
            size = p.Cfg.Size;
        ImGui.SetNextItemWidth(300 * S);
        ImGui.SliderFloat("##size", ref size, .7f, 1.6f, "%.2f");
        if (ImGui.IsItemDeactivatedAfterEdit())
        {
            p.Cfg.Size = Math.Clamp(size, .7f, 1.6f);
            size = -1;
            p.Changed();
        }
    }

    private static string Time(double s) => s < 60 ? $"{s:0}s" : $"{(int)s / 60}m {(int)s % 60}s";

    private static void Tip(string s)
    {
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            ImGui.SetTooltip(" " + s + " ");
    }
}

//Please do not reupload without explicit permission
using System;
using System.IO;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.GameFonts;
using Dalamud.Interface.ImGuiFileDialog;
using Dalamud.Interface.ManagedFontAtlas;
using static VenueNpcs.Skin;

namespace VenueNpcs;

public sealed partial class Window : IDisposable
{
    private enum App
    {
        Home,
        Crew,
        Share,
        Test,
        Setup,
        Regulars,
        Profiles,
        Browse,
        Info,
        Style,
        Menu
    }

    private uint Tint(string app) => Icon(Theme, app);
    private (App a, string name, string icon, uint tint, string sub)[] Apps => Plugin.Admin
        ? [(App.Crew, "Crew", "\uf500", Tint("Crew"), "NPCs and looks"),
        (App.Profiles, "Profiles", "\uf2c1", Tint("Profiles"), "Pages and staff"),
        (App.Regulars, "Regulars", "\uf005", Tint("Regulars"), "Lines, staff"),
        (App.Menu, "Menu", "\uf561", Tint("Menu"), "Drinks, food"),
        (App.Info, "Venue", "\uf54e", Tint("Venue"), "About, links"),
        (App.Share, "Share", "\uf1e0", Tint("Share"), "Send, import"),
        (App.Test, "Radar", "\uf519", Tint("Radar"), "Who is here"),
        (App.Style, "Style", "\uf53f", Tint("Style"), "Your design"),
        (App.Setup, "Setup", "\uf013", Tint("Setup"), "This tablet"), ]
        : [(App.Browse, "Crew", "\uf500", Tint("Crew"), "Who works here"),
        (App.Menu, "Menu", "\uf561", Tint("Menu"), "Drinks and food"),
        (App.Info, "Venue", "\uf54e", Tint("Venue"), "Info and links"),
        (App.Share, "Chips", "\uf2db", Tint("Share"), "Your venues"),
        (App.Setup, "Setup", "\uf013", Tint("Setup"), "This tablet"), ];

    private const float W = 900, H = 580;

    private readonly Plugin p;
    private readonly FileDialogManager files = new();
    private readonly IFontHandle? icons, clock;
    private readonly IFontHandle[] titles = [];
    private readonly Letters? letters;
    private App app;
    private int part;
    private string? picked;
    private string filter = "", note = "", staff = "";
    private float step = 0.1f;
    private Venue? pending;
    private double noteUntil, readAt;

    public Window(Plugin plugin, bool fonts = true)
    {
        p = plugin;
        if (!fonts)
            return;
        var at = Plugin.Pi.UiBuilder.FontAtlas;
        icons = at.NewDelegateFontHandle(
            e => e.OnPreBuild(t => t.AddFontAwesomeIconFont(new SafeFontConfig { SizePx = 38 })));
        titles = [.. new[]
        {
            GameFontFamilyAndSize.TrumpGothic34, GameFontFamilyAndSize.Jupiter46,
            GameFontFamilyAndSize.Axis36, GameFontFamilyAndSize.MiedingerMid36
        }.Select(x => at.NewGameFontHandle(new GameFontStyle(x)))];
        letters = new Letters(() => p.Cfg.Han);
        clock = at.NewGameFontHandle(new GameFontStyle(GameFontFamilyAndSize.TrumpGothic68));
        Use = f => f switch
        {
            Face.Icon => Plugin.Pi.UiBuilder.IconFontHandle.Push(),
            Face.BigIcon => icons.Available ? icons.Push() : Plugin.Pi.UiBuilder.IconFontHandle.Push(),
            Face.Title => titles[Lettering].Available ? titles[Lettering].Push() : null,
            _ => clock.Available ? clock.Push() : null,
        };
    }

    public void Dispose()
    {
        icons?.Dispose();
        foreach (var t in titles)
            t.Dispose();
        letters?.Dispose();
        clock?.Dispose();
    }

    public void Draw()
    {
        files.Draw();
        if (!Open || Plugin.Client?.IsLoggedIn == false)
            return;
        S = Math.Clamp(Global(), .5f, 4) * Math.Clamp(p.Cfg.Size, .7f, 1.6f);
        T = p.Now;
        Wear(Theme);
        for (var i = 0; i < ImGui.GetIO().InputQueueCharacters.Size; i++)
            Letters.Need(((char)ImGui.GetIO().InputQueueCharacters[i]).ToString());
        if (p.Now > readAt)
        {
            readAt = p.Now + 2;
            Letters.Need(typed + (p.Here is { } h ? Share.Plain(h) : ""));
        }

        letters?.Tick(p.Now);
        using var letter = letters?.Push();
        Push();
        var edge = new Vector2(12 * S);
        var full = new Vector2(W, H) * S + edge * 2;
        if (Dock(full) is not { } place)
        {
            Pop();
            return;
        }

        ImGui.SetNextWindowPos(place, ImGuiCond.Always);
        ImGui.SetNextWindowSize(full, ImGuiCond.Always);
        ImGui.SetNextWindowViewport(ImGui.GetMainViewport().ID);
        if (front)
            ImGui.SetNextWindowFocus();
        front = false;
        if (ImGui.Begin(Plugin.Title + "###venuetablet",
            ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoBackground | ImGuiWindowFlags.NoScrollWithMouse
            | ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoMove | ImGuiWindowFlags.NoSavedSettings))
        {
            ImGui.SetWindowFontScale(p.Cfg.Size);
            var d = ImGui.GetWindowDrawList();
            var a = ImGui.GetWindowPos() + edge;
            var b = a + new Vector2(W, H) * S;
            Body(d, a, b);
            var sa = a + new Vector2(20, 20) * S;
            var sb = b - new Vector2(20, 20) * S;
            var cut = 26 * S;
            Fill(d, sa, sb, Dark, 0, 0, cut);
            var ta = sa + new Vector2(0, 26 * S);
            if (app == App.Home)
                Wall(d, ta, sb, false);
            else
            {
                d.AddRectFilledMultiColor(ta, sb, Tone(0x0D0A1A), Tone(0x120C24), Tone(0x1A0F2E), Tone(0x0B0A18));
                if (Paper is { Scene: 1, Everywhere: true })
                    Wall(d, ta, sb, true);
            }
            Bar(d, sa, new(sb.X, sa.Y + 26 * S));
            if (app == App.Home)
                Home(d, sa + new Vector2(0, 26 * S), sb);
            else
                Inside(d, sa + new Vector2(0, 26 * S), sb);
            Glass(d, sa, sb);
            d.AddTriangleFilled(
                sb + new Vector2(1), new(sb.X + 1, sb.Y - cut), new(sb.X - cut, sb.Y + 1), Metal(0x191823));
            Line(d, sa, sb, A(0, .9f), 3 * S, 0, 0, cut);
            Line(d, sa, sb, A(Cyan, .45f), 1.2f * S, 0, 0, cut);
        }
        ImGui.End();
        Pop();
        if (app == App.Crew && part == 3 && Plugin.Admin && p.Here?.Npcs.FirstOrDefault(x => x.Id == picked) is { Talks: true } n)
            Ring(n.Area, n.AreaSize, Cyan);
    }

    private Theme Theme => p.Cfg.Own ?? p.Look;
    private Theme Paper => p.Look;

    private void Wall(ImDrawListPtr d, Vector2 a, Vector2 b, bool behind)
    {
        var t = Paper;
        if (t.Scene == 1 && Picture(t.Picture) is { } pic && pic.size.X > 0 && pic.size.Y > 0)
        {
            var box = b - a;
            var k = Math.Max(box.X / pic.size.X, box.Y / pic.size.Y) * Math.Max(1, t.Zoom);
            var part = box / (pic.size * k);
            var from = (Vector2.One - part) * new Vector2(t.Across, t.Focus);
            d.AddImage(pic.id, a, b, from, from + part);
            if (t.Tint > 0)
                d.AddRectFilled(a, b, A(C(Bright(Theme.Main)), t.Tint * .6f));
            d.AddRectFilled(a, b, A(Dark, behind ? Math.Max(t.Dim, .8f) : t.Dim));
            return;
        }

        if (behind)
            return;
        if (t.Scene == 0)
            City(d, a, b);
        else
        {
            d.AddRectFilledMultiColor(a, b, Tone(0x0B0820), Tone(0x120C24), Tone(0x24103A), Tone(0x0D0A1A));
            d.AddRectFilledMultiColor(a, b, 0, 0, A(Cyan, .10f), A(Pink, .14f));
        }
    }

    private void Bar(ImDrawListPtr d, Vector2 a, Vector2 b)
    {
        d.AddRectFilled(a, b, Tone(0x08060F));
        d.AddLine(new(a.X, b.Y), b, A(Cyan, .3f), S);
        var y = (a.Y + b.Y) / 2;
        var px = 15 * S;
        Text(d, Face.Title, px, new(a.X + 14 * S, y - px / 2), White, DateTime.Now.ToString("HH:mm"));
        var (state, c) = p.Twin ? ("PAUSED", Gold)
            : p.Problem != null ? ("ERROR", Red)
            : !p.Cfg.On ? ("NPCS OFF", Grey)
            : p.Place == null ? ("STANDBY", Gold)
            : p.Here == null ? ("NO VENUE", Gold)
            : p.Live.State switch
        {
            Live.Link.On => ("LIVE", Green),
            Live.Link.Connecting => ("LINKING", Gold),
            Live.Link.Lost => ("NO SIGNAL", Gold),
            _ => ("OFFLINE COPY", Grey)};
        if (Plugin.Admin && p.Here is { } own && p.Problem == null && p.Cfg.On && p.Mine(own))
            (state, c) = p.Unpublished ? ("NOT PUBLISHED", Gold) : ("ONLINE", Green);
        var x = a.X + 62 * S;
        var sz = Size(Face.Title, px, state);
        d.AddRectFilled(new(x, y - 8 * S), new(x + sz.X + 14 * S, y + 8 * S),
            A(c, T % 2 < 1 || state is not ("ONLINE" or "LIVE") ? 1 : .8f));
        Text(d, Face.Title, px, new(x + 7 * S, y - sz.Y / 2), Dark, state);
        Bars(d, new(x + sz.X + 22 * S, y - 5 * S), 46 * S, 10 * S, A(Grey, .35f), 9);
        if (p.Here is { } v)
            Mid(d, Face.Title, px, new((a.X + b.X) / 2, y), Grey, Called(v).ToUpperInvariant());
        x = b.X - 32 * S;
        ImGui.SetCursorScreenPos(new(x - 4 * S, a.Y));
        if (ImGui.InvisibleButton("close", new(28 * S, 26 * S)))
            Open = pulled = false;
        Tip($"Close it completely, {Plugin.Command} brings it back. The arrow only puts it away.");
        Mid(d, Face.Icon, 14 * S, new(x + 10 * S, y), ImGui.IsItemHovered() ? Pink : Grey, "\uf00d");
        x -= 34 * S;
        d.AddRect(new(x, y - 5 * S), new(x + 20 * S, y + 5 * S), Grey, 0, ImDrawFlags.None, S);
        d.AddRectFilled(new(x + 2 * S, y - 3 * S), new(x + 15 * S, y + 3 * S), Cyan);
        d.AddRectFilled(new(x + 20 * S, y - 2 * S), new(x + 22 * S, y + 2 * S), Grey);
        x -= 26 * S;
        for (var i = 0; i < 4; i++)
            d.AddRectFilled(new(x + i * 5 * S, y + 5 * S - (i + 1) * 2.6f * S), new(x + i * 5 * S + 3 * S, y + 5 * S),
                i < (p.Here == null ? 1 : p.Live.State is Live.Link.Lost or Live.Link.Connecting ? 2 : 4) ? Cyan
                : A(Grey, .4f));
    }

    private void Home(ImDrawListPtr d, Vector2 a, Vector2 b)
    {
        var w = b.X - a.X;
        var Apps = this.Apps;
        var c0 = new Vector2(b.X - 326 * S, a.Y + 152 * S);
        var c1 = c0 + new Vector2(296, 112) * S;
        var time = DateTime.Now.ToString("HH:mm");
        var cs = Size(Face.Clock, 96 * S, time);
        Glitch(d, 96 * S, new(c1.X - cs.X - 4 * S, a.Y + 14 * S), time, Face.Clock);
        var day = DateTime.Now.ToString("dddd", System.Globalization.CultureInfo.InvariantCulture).ToUpperInvariant();
        var date = DateTime.Now.ToString("d MMMM", System.Globalization.CultureInfo.InvariantCulture)
            .ToUpperInvariant();
        var ds = Size(Face.Title, 19 * S, day);
        var dp = new Vector2(c0.X, a.Y + 44 * S);
        Fill(d, dp, dp + ds + new Vector2(20, 6) * S, Cyan, 0, 0, 8 * S);
        Grime(d, dp, dp + ds + new Vector2(12, 6) * S, 17, 2, A(White, .1f), A(Dark, .4f));
        Text(d, Face.Title, 19 * S, dp + new Vector2(9, 3) * S, Dark, day);
        Text(d, Face.Title, 26 * S, dp + new Vector2(1, 34) * S, White, date);

        Fill(d, c0, c1, Tone(0x0D0A1A, .82f), 0, 0, 14 * S, 0);
        Line(d, c0, c1, A(Cyan, .6f), 1.2f * S, 0, 0, 14 * S, 0);
        d.AddRectFilled(c0, new(c0.X + 4 * S, c0.Y + 34 * S), Pink);
        var name = p.Here is { } vv ? Called(vv) : p.Place == null ? "Loading room" : "No venue here";
        d.PushClipRect(c0, c1 - new Vector2(10 * S, 0), true);
        Text(d, Face.Title, 24 * S, c0 + new Vector2(16, 9) * S, White, name);
        d.PopClipRect();
        if (p.Here is { } v)
        {
            if (ModCard(d, c0, v))
            {
            }
            else if (!Plugin.Admin)
            {
                Stat(d, c0 + new Vector2(16, 46) * S, $"{v.Cards.Count(x => x.Show)}", "CREW", Cyan);
                Stat(d, c0 + new Vector2(110, 46) * S, $"{v.People.Count(x => x.Card.Show && p.IsHere(x))}",
                    "STAFF HERE", Green);
            }
            else
            {
                Stat(d, c0 + new Vector2(16, 46) * S, $"{p.Actors.Values.Count(x => x.Live)}/{v.Npcs.Count}", "NPCS",
                    Cyan);
                Stat(d, c0 + new Vector2(110, 46) * S, $"{p.Around.Count}",
                    "GUESTS", Green);
                Stat(d, c0 + new Vector2(204, 46) * S, $"{v.Npcs.Count(n => n.Talks && n.Show)}", "TALKING", Gold);
            }
        }
        else
        {
            Plain(d, c0 + new Vector2(16, 42) * S, Grey, p.Twin ? "The Venue Admin Tablet is already on."
                : p.Place == null ? "Hidden in group pose and cutscenes."
                : Plugin.Admin ? "Set up this room as a venue:"
                : "Got a chip for this room?");
            if (!Plugin.Admin)
            {
                ImGui.SetCursorScreenPos(c0 + new Vector2(16, 67) * S);
                if (Button("Insert a chip", Pink, "\uf2db"))
                    app = App.Share;
            }
            else if (p.Place != null)
            {
                ImGui.SetCursorScreenPos(c0 + new Vector2(16, 67) * S);
                if (Button("Set up here", Cyan, "\uf067"))
                {
                    p.Do(() =>
                    {
                        if (p.Place != null && p.Here == null)
                            p.Create();
                    });
                    app = App.Crew;
                }
            }
        }
        var top = b.Y - 26 * S - (Apps.Length > 5 ? 2 : Apps.Length > 3 ? 2 : 1) * 102 * S + 10 * S;
        Chatroom(d, a + new Vector2(30, 20) * S, new(c0.X - 16 * S, Math.Max(top - 16 * S, c1.Y)));

        var many = Apps.Length > 8;
        var cols = many ? 5 : Apps.Length > 6 ? 4 : 3;
        var gap = 10 * S;
        var x0 = a.X + 30 * S;
        var tw = (w - 60 * S - gap * (cols - 1)) / cols;
        var th = 92 * S;
        var rows = (Apps.Length + cols - 1) / cols;
        var y0 = b.Y - 26 * S - rows * th - (rows - 1) * gap;
        for (var i = 0; i < Apps.Length; i++)
        {
            var t = Apps[i];
            var p0 = new Vector2(x0 + i % cols * (tw + gap), y0 + i / cols * (th + gap));
            var p1 = p0 + new Vector2(tw, th);
            ImGui.SetCursorScreenPos(p0);
            if (ImGui.InvisibleButton(t.name, p1 - p0))
            {
                app = t.a;
                note = "";
            }

            var hot = ImGui.IsItemHovered();
            var cut = 16 * S;
            var ink = hot ? Dark : t.tint;
            var side = p0.X + (many ? 50 : 66) * S;
            Fill(d, p0 + new Vector2(3 * S), p1 + new Vector2(3 * S), A(0, .45f), 0, 0, cut);
            Fill(d, p0, p1, hot ? t.tint : Tone(0x0A0812, .93f), 0, 0, cut);
            if (!hot)
            {
                d.AddRectFilled(p0, new(side, p1.Y), A(t.tint, .13f));
                Line(d, p0, p1, A(t.tint, .55f), 1.2f * S, 0, 0, cut);
            }
            d.AddRectFilled(p0, new(p0.X + 5 * S, p1.Y), hot ? A(Dark, .5f) : t.tint);
            d.AddLine(new(side, p0.Y + 8 * S), new(side, p1.Y - 8 * S), A(ink, .35f), S);
            Grime(d, p0, p1 - new Vector2(cut, 0), 100 + i, hot ? 1.1f : .7f, A(White, .07f),
                A(Dark, hot ? .30f : .6f));
            Scratch(d, p0, p1 - new Vector2(0, cut), 200 + i, 4, A(hot ? Dark : White, .12f));
            if (hot && T % .8 < .13)
                d.AddRectFilled(new(p0.X - 7 * S, p0.Y + 30 * S), new(p1.X + 7 * S, p0.Y + 37 * S), t.tint);
            Mid(d, Face.BigIcon, (many ? 25 : 34) * S, new((p0.X + 5 * S + side) / 2, (p0.Y + p1.Y) / 2), ink,
                t.icon);
            Text(d, Face.Title, (many ? 22 : 27) * S, new(side + 9 * S, p0.Y + (many ? 26 : 22) * S), hot ? Dark
                : White, t.name.ToUpperInvariant());
            Plain(d, new(side + 9 * S, p0.Y + 54 * S), hot ? A(Dark, .85f) : Grey, t.sub, many ? .76f : .82f);
            Text(d, Face.Title, 13 * S, new(p1.X - 24 * S, p0.Y + 6 * S), A(ink, .8f), $"{i + 1:00}");
            Bars(d, new(side + 9 * S, p0.Y + 9 * S), 40 * S, 6 * S, A(ink, .5f), 300 + i);
        }
    }

    private static string Called(Venue v) => v.Title.Trim().Length > 0 ? v.Title : "Unnamed venue";

    private void Sealed(Venue v)
    {
        var a = ImGui.GetCursorScreenPos();
        var w = ImGui.GetContentRegionAvail().X;
        var d = ImGui.GetWindowDrawList();
        var b = a + new Vector2(w, 34 * S);
        Fill(d, a, b, A(Gold, .13f), 0, 0, 9 * S);
        Line(d, a, b, A(Gold, .6f), S, 0, 0, 9 * S);
        Text(d, Face.Icon, 14 * S, a + new Vector2(12, 10) * S, Gold, "\uf023");
        Plain(d, new(a.X + 34 * S, a.Y + (34 * S - ImGui.GetFontSize()) / 2), White,
            "This venue belongs to somebody else. You can look, but not change it.");
        ImGui.Dummy(new(w, 34 * S));
        switch (app)
        {
            case App.Profiles:
                Browse(v);
                break;
            case App.Menu:
                MenuCard(v, ImGui.GetContentRegionAvail());
                break;
            case App.Info:
                Pane("info", ImGui.GetContentRegionAvail(), true);
                Info(v);
                ImGui.EndChild();
                break;
            default:
                Note("Are you a manager here? Ask the owner for the owner key and its password, and load it under Share, Owner key.", Grey);
                if (Button("Go to Share", Pink, "\uf1e0"))
                    app = App.Share;
                break;
        }
    }

    private string pass = "";

    private void Keys(Venue? v)
    {
        Head("Owner key", Gold);
        var mine = v != null && p.Mine(v);
        Note(mine ? "Only this key can change the venue. Save a copy in case you lose this PC, or give it to a manager you trust. Whoever has the key and the password can edit everything." : "Got the owner key from the owner? Type its password, then load the file.", Grey);
        ImGui.SetNextItemWidth(230 * S);
        ImGui.InputTextWithHint(
            "##pass", mine ? $"Password, {Lock.MinPassword} or more characters" : "Password", ref pass, 100,
            ImGuiInputTextFlags.Password);
        ImGui.SameLine();
        if (mine && Button("Save key", Gold, "\uf084", 0, false, pass.Length >= Lock.MinPassword))
        {
            var word = pass;
            var o = v!.Owner;
            files.SaveFileDialog("Save owner key", ".venuekey", "Owner key", ".venuekey", (ok, path) =>
            {
                if (ok)
                    Attempt(() =>
                    {
                        File.WriteAllText(path, Lock.Export(o, p.Cfg.Keys[o], word));
                        pass = "";
                        Tell("Key saved. Keep it private, and never put it in a guest file.");
                    });
            });
        }

        if (mine)
            ImGui.SameLine();
        if (Button("Load key", Cyan, "\uf07c", 0, false, pass.Length > 0))
        {
            var word = pass;
            files.OpenFileDialog("Load owner key", ".venuekey", (ok, path) =>
            {
                if (ok)
                    Attempt(() =>
                    {
                        if (new FileInfo(path).Length > 4000)
                            throw new InvalidDataException("That is not an owner key.");
                        var k = Lock.Import(File.ReadAllText(path), word);
                        p.Cfg.Keys[k.Public] = k.Secret;
                        pass = "";
                        p.Changed();
                        Tell("Key loaded. You can edit the venues it belongs to.");
                    });
            });
        }
    }
}

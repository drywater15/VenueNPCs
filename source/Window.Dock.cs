using System;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using static VenueNpcs.Skin;

namespace VenueNpcs;

public sealed partial class Window
{
    private bool pulled;
    private float slide;
    private float grab = -1;
    private bool moved, front;
    private long read = -1;

    public bool Open
    {
        get => p.Cfg.Handle;
        set
        {
            if (p.Cfg.Handle == value)
                return;
            p.Cfg.Handle = value;
            p.Changed();
        }
    }

    public void Show()
    {
        Open = pulled = front = true;
    }

    public void Toggle()
    {
        if (Open && pulled)
            pulled = false;
        else
            Show();
    }

    private Vector2? Dock(Vector2 size)
    {
        var step = Math.Clamp(ImGui.GetIO().DeltaTime, 0, .1f) / .22f;
        slide = Math.Clamp(slide + (pulled ? step : -step), 0, 1);
        var ease = 1 - MathF.Pow(1 - slide, 3);
        var screen = ImGui.GetMainViewport();
        var right = p.Cfg.Right;
        var margin = 12 * S;
        var room = Math.Max(0, screen.Size.Y - size.Y);
        var y = screen.Pos.Y + (screen.Size.Y > size.Y ? room * Math.Clamp(p.Cfg.Height, 0, 1) : 0);
        var shown = (size.X - margin) * ease;
        var x = right ? screen.Pos.X + screen.Size.X - shown : screen.Pos.X + shown - size.X;
        Arrow(right, right ? x + margin * ease : x + size.X - margin * ease, y + size.Y / 2, room);
        return slide > 0 ? new Vector2(x, y) : null;
    }

    private void Arrow(bool right, float at, float middle, float room)
    {
        var size = new Vector2(26, 118) * S;
        var screen = ImGui.GetMainViewport();
        var x = Math.Clamp(right ? at - size.X : at, screen.Pos.X, screen.Pos.X + screen.Size.X - size.X);
        ImGui.SetNextWindowPos(new(x, middle - size.Y / 2), ImGuiCond.Always);
        ImGui.SetNextWindowSize(size, ImGuiCond.Always);
        ImGui.SetNextWindowViewport(screen.ID);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowMinSize, new Vector2(1));
        if (ImGui.Begin("###venuearrow", ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoBackground | ImGuiWindowFlags.NoMove
            | ImGuiWindowFlags.NoSavedSettings | ImGuiWindowFlags.NoFocusOnAppearing | ImGuiWindowFlags.NoNav))
        {
            ImGui.SetWindowFontScale(p.Cfg.Size);
            var a = ImGui.GetWindowPos();
            var b = a + size;
            var d = ImGui.GetWindowDrawList();
            ImGui.SetCursorScreenPos(a);
            ImGui.InvisibleButton("arrow", size);
            var hot = ImGui.IsItemHovered();
            Drag(room);

            var cut = 11 * S;
            var (l, r) = right ? (cut, 0f) : (0f, cut);
            Fill(d, a, b, hot ? Cyan : Shell, l, r, r, l);
            Fill(d, a + new Vector2(2 * S), b - new Vector2(2 * S), hot ? A(Dark, .15f) : Metal(0x191823), l, r, r, l);
            Grime(d, a + new Vector2(3, 12) * S, b - new Vector2(3, 12) * S, 501, .5f, A(White, .07f), A(Dark, .5f));
            var line = right ? a.X + 3 * S : b.X - 5 * S;
            d.AddRectFilled(new(line, a.Y + 16 * S), new(line + 2 * S, b.Y - 16 * S), A(hot ? Dark : Cyan, .8f));
            var c = (a + b) / 2;
            Mid(d, Face.Icon, 15 * S, c, hot ? Dark : White, pulled == right ? "\uf054" : "\uf053");
            Hazard(d, new(a.X + 7 * S, b.Y - 22 * S), new(b.X - 7 * S, b.Y - 17 * S), A(hot ? Dark : Gold, .6f));

            var news = News();
            if (news > 0 && slide < 1)
            {
                var q = new Vector2(c.X, a.Y + 25 * S);
                d.AddCircleFilled(q, 8.5f * S, Pink, 20);
                Mid(d, Face.Title, 13 * S, q, Dark, news > 9 ? "9+" : news.ToString());
            }
            if (hot && grab < 0)
                ImGui.SetTooltip(pulled ? " Put the tablet away " : news > 0 ? $" Pull the tablet out \n {news} new in the chat " : " Pull the tablet out ");
        }
        ImGui.End();
        ImGui.PopStyleVar();
    }

    private void Drag(float room)
    {
        var mouse = ImGui.GetMousePos().Y;
        if (ImGui.IsItemActivated())
        {
            grab = mouse;
            moved = false;
        }
        if (grab >= 0 && ImGui.IsItemActive() && (moved || MathF.Abs(mouse - grab) > 5 * S) && room > 0)
        {
            moved = true;
            p.Cfg.Height = Math.Clamp(p.Cfg.Height + (mouse - grab) / room, 0, 1);
            grab = mouse;
        }
        if (!ImGui.IsItemDeactivated())
            return;
        if (moved)
            p.Changed();
        else if (ImGui.IsItemHovered())
        {
            pulled = !pulled;
            front = pulled;
        }
        grab = -1;
    }

    private int News()
    {
        var chat = p.Live.Chat;
        var last = chat.Length > 0 ? chat[^1].I : 0;
        if (!p.Live.CanChat)
            read = -1;
        else if (read < 0 || slide >= 1 && app == App.Home)
            read = last;
        return read < 0 || last <= read ? 0
            : chat.Count(l => l.I > read && l.Name != p.Me.Name && (l.Own || !p.Live.Hidden.Contains(l.Who)));
    }
}

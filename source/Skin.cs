using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace VenueNpcs;

public static class Skin
{
    public enum Face
    {
        Icon,
        BigIcon,
        Title,
        Clock
    }

    public static Func<Face, IDisposable?> Use = _ => null;
    public static Func<float> Global = () => Dalamud.Interface.Utility.ImGuiHelpers.GlobalScale;
    public static float S = 1;
    public static double T;

    public static uint Cyan = C(0x23E6F2), Pink = C(0xFF3D81), Gold = C(0xFFC23D), Violet, Orange, Blue;
    public static float Worn = .6f;
    private static uint frame = 0x23222E, screen = 0x120C22;
    public static readonly uint Green = C(0x86D992), Red = C(0xFF5A5A), White = C(0xF1ECE6), Grey = C(0xA39C98);
    public static uint Dark => Tone(0x0A0812);
    public static uint Panel => Tone(0x151225);
    public static uint Panel2 => Tone(0x1E1933);
    public static uint Shell => Metal(0x23222E);
    public static uint Shell2 => Metal(0x3A394A);

    public static uint Tone(uint rgb, float a = 1) => C(Shift(rgb, 0x120C22, screen), a);
    public static uint Metal(uint rgb, float a = 1) => C(Shift(rgb, 0x23222E, frame), a);

    private static uint Shift(uint c, uint from, uint to)
    {
        if (from == to)
            return c;
        uint r = 0;
        // I wrote this section while drunk
        for (var i = 0; i < 24; i += 8)
        {
            float x = c >> i & 255, f = from >> i & 255, t = to >> i & 255;
            r |= (uint)Math.Clamp((t * x / f + t + (x - f)) / 2, 0, 255) << i;
        }

        return r;
    }

    public static uint Bright(uint c)
    {
        float r = c >> 16 & 255, g = c >> 8 & 255, b = c & 255, l = .3f * r + .59f * g + .11f * b;
        if (l >= 125)
            return c;
        var up = 125 - l;
        return Rgb(r + up, g + up, b + up);
    }

    public static uint Dim(uint c, float max)
    {
        float r = c >> 16 & 255, g = c >> 8 & 255, b = c & 255, m = Math.Max(r, Math.Max(g, b));
        return m <= max ? c : Rgb(r * max / m, g * max / m, b * max / m);
    }

    public static uint Rgb(float r, float g, float b) =>
        (uint)Math.Clamp(r, 0, 255) << 16 | (uint)Math.Clamp(g, 0, 255) << 8 | (uint)Math.Clamp(b, 0, 255);

    public static void Wear(Theme t)
    {
        Cyan = C(Bright(t.Main));
        Pink = C(Bright(t.Second));
        Gold = C(Bright(t.Third));
        frame = Dim(t.Frame, 150);
        screen = Dim(t.Screen, 46);
        Worn = t.Wear;
        Lettering = Math.Clamp(t.Font, 0, Fonts.Length - 1);
        Blue = Icon(t, "Profiles");
        Orange = Icon(t, "Regulars");
        Violet = Icon(t, "Style");
    }

    public static uint Icon(Theme t, string app) => t.Icons.TryGetValue(app, out var c) ? C(Bright(c)) : app switch
    {
        "Profiles" or "Share" or "Menu" => Pink,
        "Regulars" or "Radar" or "Venue" => Gold,
        "Setup" => Grey,
        _ => Cyan
    };

    private static uint R(int a, int b = 0)
    {
        var h = (uint)a * 374761393u + (uint)b * 668265263u;
        h = (h ^ h >> 13) * 1274126177u;
        return h ^ h >> 16;
    }

    private static float F(int a, int b = 0) => (R(a, b) & 0xFFFF) / 65535f;

    public static uint C(uint rgb, float a = 1) =>
        ((uint)(Math.Clamp(a, 0, 1) * 255) << 24) | (rgb & 0xFF) << 16 | (rgb & 0xFF00) | (rgb >> 16 & 0xFF);
    public static uint A(uint c, float a) => (c & 0xFFFFFF) | (uint)(Math.Clamp(a, 0, 1) * 255) << 24;
    public static Vector4 V(uint c) => ImGui.ColorConvertU32ToFloat4(c);

    private static void Path(ImDrawListPtr d, Vector2 a, Vector2 b, float tl, float tr, float br, float bl)
    {
        d.PathClear();
        d.PathLineTo(new(a.X, a.Y + tl));
        if (tl > 0)
            d.PathLineTo(new(a.X + tl, a.Y));
        d.PathLineTo(new(b.X - tr, a.Y));
        if (tr > 0)
            d.PathLineTo(new(b.X, a.Y + tr));
        d.PathLineTo(new(b.X, b.Y - br));
        if (br > 0)
            d.PathLineTo(new(b.X - br, b.Y));
        d.PathLineTo(new(a.X + bl, b.Y));
        if (bl > 0)
            d.PathLineTo(new(a.X, b.Y - bl));
    }

    public static void Fill(ImDrawListPtr d, Vector2 a, Vector2 b, uint c, float tl = 0, float tr = 0, float br = 0,
        float bl = 0)
    {
        Path(d, a, b, tl, tr, br, bl);
        d.PathFillConvex(c);
    }

    public static void Line(ImDrawListPtr d, Vector2 a, Vector2 b, uint c, float w = 1, float tl = 0, float tr = 0,
        float br = 0, float bl = 0)
    {
        Path(d, a, b, tl, tr, br, bl);
        d.PathStroke(c, ImDrawFlags.Closed, w);
    }

    public static readonly (string name, float size)[] Fonts =
        [("Condensed", 1), ("Serif", .8f), ("Clean", .74f), ("Wide", .56f)];
    public static int Lettering;

    private static IDisposable? Pick(Face f, ref string s, out float k)
    {
        k = 1;
        var x = Use(f);
        if (f is Face.Icon or Face.BigIcon)
            return x;
        if (f == Face.Title && x != null)
            k = Fonts[Lettering].size;
        var odd = false;
        foreach (var c in s)
            if (c > '~')
            {
                odd = true;
                break;
            }

        if (!odd)
            return x;
        try
        {
            s = s.Normalize(System.Text.NormalizationForm.FormKC);
        }
        catch (ArgumentException)
        {
        }
        s = Letters.Show(s);
        foreach (var c in s)
            if (c > ' ' && !Has(c))
            {
                x?.Dispose();
                k = .8f;
                return null;
            }

        return x;
    }

    private static unsafe bool Has(char c) => ImGui.GetFont().FindGlyphNoFallback(c) != null;

    public static Vector2 Size(Face f, float px, string s)
    {
        using var _ = Pick(f, ref s, out var k);
        return ImGui.CalcTextSize(s) * new Vector2(k, 1) * (px / ImGui.GetFontSize());
    }

    public static void Text(ImDrawListPtr d, Face f, float px, Vector2 p, uint c, string s)
    {
        using var _ = Pick(f, ref s, out var k);
        d.AddText(ImGui.GetFont(), px * k, p + new Vector2(0, px * (1 - k) / 2), c, s);
    }

    public static void Mid(ImDrawListPtr d, Face f, float px, Vector2 mid, uint c, string s)
    {
        var z = Size(f, px, s);
        Text(d, f, px, mid - z / 2, c, s);
    }

    public static void Plain(ImDrawListPtr d, Vector2 p, uint c, string s, float size = 1) =>
        d.AddText(ImGui.GetFont(), ImGui.GetFontSize() * size, p, c, Letters.Show(s));
    public static Vector2 PlainSize(string s, float size = 1) => ImGui.CalcTextSize(Letters.Show(s)) * size;

    public static void Glitch(ImDrawListPtr d, float px, Vector2 p, string s, Face f = Face.Title)
    {
        var z = Size(f, px, s);
        var beat = (int)(T * 9);
        var bad = T % 6 < .35;
        Text(d, f, px, p + new Vector2(2, 1.5f) * S, A(Cyan, .55f), s);
        for (var i = 0; i < 5; i++)
        {
            var y0 = p.Y + z.Y * i / 5;
            var y1 = p.Y + z.Y * (i + 1) / 5;
            var off = i == 3 ? 1.5f * S : 0;
            if (bad)
                off += (F(beat, i) - .5f) * 14 * S;
            d.PushClipRect(new(p.X - 20 * S, y0), new(p.X + z.X + 20 * S, y1), true);
            Text(d, f, px, p + new Vector2(off, 0), White, s);
            d.PopClipRect();
        }
    }

    public static void Grime(ImDrawListPtr d, Vector2 a, Vector2 b, int seed, float amount, uint light, uint dark)
    {
        amount *= Worn;
        if (amount <= 0)
            return;
        var z = b - a;
        var n = (int)(z.X * z.Y / (S * S) / 260 * amount);
        n = Math.Min(n, 900);
        for (var i = 0; i < n; i++)
        {
            var q = a + new Vector2(F(seed, i * 3), F(seed, i * 3 + 1)) * z;
            var k = R(seed, i * 3 + 2);
            var w = (k % 23 == 0 ? 7 + k % 17 : 1 + k % 2) * S;
            var c = (k >> 8) % 3 == 0 ? light : dark;
            d.AddRectFilled(q, new(Math.Min(q.X + w, b.X), Math.Min(q.Y + (1 + (k >> 12) % 2) * S, b.Y)), c);
        }
    }

    public static void Scratch(ImDrawListPtr d, Vector2 a, Vector2 b, int seed, int count, uint c)
    {
        d.PushClipRect(a, b, true);
        for (var i = 0; i < count * Worn; i++)
        {
            var q = a + new Vector2(F(seed, i * 5), F(seed, i * 5 + 1)) * (b - a);
            var len = (12 + F(seed, i * 5 + 2) * 90) * S;
            var dir = new Vector2(.94f, (F(seed, i * 5 + 3) - .7f) * .9f);
            d.AddLine(q, q + dir * len, c, S);
            if (i % 3 == 0)
                d.AddLine(q + new Vector2(3, 2) * S, q + new Vector2(3, 2) * S + dir * len * .5f, A(c, .06f), S);
        }
        d.PopClipRect();
    }

    public static void Hazard(ImDrawListPtr d, Vector2 a, Vector2 b, uint c)
    {
        d.PushClipRect(a, b, true);
        var h = b.Y - a.Y;
        for (var x = a.X - h; x < b.X; x += h * 1.5f)
            d.AddQuadFilled(new(x + h, a.Y), new(x + h * 1.7f, a.Y), new(x + h * .7f, b.Y), new(x, b.Y), c);
        d.PopClipRect();
    }

    public static void Bars(ImDrawListPtr d, Vector2 p, float w, float h, uint c, int seed)
    {
        var x = 0f;
        for (var i = 0; x < w; i++)
        {
            var k = (1 + R(seed, i) % 3) * S;
            if (i % 2 == 0)
                d.AddRectFilled(p + new Vector2(x, 0), p + new Vector2(Math.Min(x + k, w), h), c);
            x += k;
        }
    }

    public static bool Button(string label, uint tint, string icon = "", float width = 0, bool on = false,
        bool enabled = true)
    {
        var show = label.Split("##")[0].ToUpperInvariant();
        var fs = 17 * S;
        var ic = 13 * S;
        var pad = 13 * S;
        var text = show.Length > 0 ? Size(Face.Title, fs, show) : default;
        var gap = icon.Length > 0 && show.Length > 0 ? 8 * S : 0;
        var iw = icon.Length > 0 ? Size(Face.Icon, ic, icon).X : 0;
        var size = new Vector2(
            width > 0 ? width : width < 0 ? ImGui.GetContentRegionAvail().X : text.X + iw + gap + pad * 2, 30 * S);
        if (!enabled)
            ImGui.BeginDisabled();
        var hit = ImGui.InvisibleButton(label, size);
        if (!enabled)
            ImGui.EndDisabled();
        var hot = enabled && ImGui.IsItemHovered();
        var full = on || hot;
        var a = ImGui.GetItemRectMin();
        var b = ImGui.GetItemRectMax();
        var d = ImGui.GetWindowDrawList();
        var k = enabled ? 1 : .35f;
        var cut = 9 * S;
        if (enabled && ImGui.IsItemActive())
        {
            a += new Vector2(S);
            b += new Vector2(S);
        }

        Fill(d, a, b, full ? tint : Tone(0x0A0812, .92f), 0, 0, cut);
        if (!full)
        {
            Fill(d, a, b, A(tint, .13f * k), 0, 0, cut);
            Line(d, a, b, A(tint, .5f * k), S, 0, 0, cut);
        }

        d.AddRectFilled(a, new(a.X + 4 * S, b.Y), full ? A(Dark, .55f) : A(tint, k));
        Grime(d, a, b - new Vector2(cut, 0), label.Length * 7, full ? .7f : .35f, A(White, .08f),
            A(Dark, full ? .28f : .5f));
        if (hot && T % .9 < .12)
        {
            var y = a.Y + 9 * S;
            d.AddRectFilled(new(a.X - 5 * S, y), new(b.X + 5 * S, y + 4 * S), tint);
        }
        var c = full ? Dark : A(White, k);
        var x = a.X + 2 * S + (size.X - text.X - iw - gap) / 2;
        var m = (a.Y + b.Y) / 2;
        if (icon.Length > 0)
            Text(d, Face.Icon, ic, new(x, m - ic / 2), full ? Dark : A(tint, k), icon);
        if (show.Length > 0)
            Text(d, Face.Title, fs, new(x + iw + gap, m - text.Y / 2), c, show);
        return hit && enabled;
    }

    public static bool Switch(string label, ref bool on, uint tint)
    {
        var show = label.Split("##")[0];
        var h = 20 * S;
        var w = 44 * S;
        var t = PlainSize(show);
        var up = 5 * S;
        var hit = ImGui.InvisibleButton(label, new Vector2(w + 9 * S + t.X, h + up * 2));
        if (hit)
            on = !on;
        var hot = ImGui.IsItemHovered();
        var a = ImGui.GetItemRectMin() + new Vector2(0, up);
        var d = ImGui.GetWindowDrawList();
        var b = a + new Vector2(w, h);
        d.AddRectFilled(a, b, Tone(0x0A0812, .92f));
        if (on)
            Hazard(d, a + new Vector2(2 * S), b - new Vector2(2 * S), A(tint, .30f));
        d.AddRect(a, b, on ? tint : A(Grey, hot ? .9f : .5f), 0, ImDrawFlags.None, S);
        var k = on ? b.X - 20 * S : a.X + 3 * S;
        Fill(d, new(k, a.Y + 3 * S), new(k + 17 * S, b.Y - 3 * S), on ? tint : Grey, 0, 0, 5 * S);
        for (var i = 0; i < 3; i++)
            d.AddRectFilled(new(k + (4 + i * 3) * S, a.Y + 6 * S), new(k + (5 + i * 3) * S, b.Y - 6 * S),
                A(Dark, .7f));
        Plain(d, new(b.X + 9 * S, a.Y + (h - t.Y) / 2), hot ? White : A(White, .85f), show);
        return hit;
    }

    public static void Head(string s, uint tint)
    {
        ImGui.Dummy(new(0, 3 * S));
        s = s.ToUpperInvariant();
        var p = ImGui.GetCursorScreenPos();
        var d = ImGui.GetWindowDrawList();
        var w = ImGui.GetContentRegionAvail().X;
        var h = 20 * S;
        var z = Size(Face.Title, 16 * S, s);
        var e = p.X + z.X + 24 * S;
        Fill(d, p, new(e, p.Y + h), tint, 0, 0, 8 * S);
        Grime(d, p, new(e - 8 * S, p.Y + h), s.Length * 13, 1.6f, A(White, .12f), A(Dark, .4f));
        Text(d, Face.Title, 16 * S, new(p.X + 9 * S, p.Y + (h - z.Y) / 2), Dark, s);
        Bars(d, new(e + 6 * S, p.Y + 6 * S), 34 * S, 8 * S, A(tint, .5f), s.Length * 31);
        var x = e + 48 * S;
        if (x < p.X + w - 20 * S)
        {
            d.AddLine(new(x, p.Y + h - S), new(p.X + w - 40 * S, p.Y + h - S), A(tint, .30f), S);
            Hazard(d, new(p.X + w - 34 * S, p.Y + h - 5 * S), new(p.X + w - 2 * S, p.Y + h), A(tint, .5f));
        }

        ImGui.Dummy(new(0, h + 3 * S));
    }

    public static void Note(string s, uint c)
    {
        ImGui.PushStyleColor(ImGuiCol.Text, c);
        if (Letters.AnyRight(s))
            foreach (var row in s.Split('\n'))
                Backwards(row);
        else
        {
            Letters.Need(s);
            ImGui.PushTextWrapPos(0);
            ImGui.TextUnformatted(s);
            ImGui.PopTextWrapPos();
        }
        ImGui.PopStyleColor();
    }

    private static void Backwards(string s)
    {
        do
        {
            var w = ImGui.GetContentRegionAvail().X;
            var cut = Letters.Fit(s, w, x => ImGui.CalcTextSize(Letters.Show(x)).X);
            if (cut == 0)
                cut = s.Length;
            var line = Letters.Show(s[..cut].Trim());
            if (Letters.StartsRight(s))
                ImGui.SetCursorPosX(ImGui.GetCursorPosX() + Math.Max(0, w - ImGui.CalcTextSize(line).X));
            ImGui.TextUnformatted(line);
            s = s[cut..].TrimStart();
        } while (s.Length > 0);
    }

    public static void Tabs(string id, string[] names, ref int at, uint tint)
    {
        var g = 3 * S;
        var w = (ImGui.GetContentRegionAvail().X - g * (names.Length - 1)) / names.Length;
        var p = ImGui.GetCursorScreenPos();
        var d = ImGui.GetWindowDrawList();
        var h = 28 * S;
        for (var i = 0; i < names.Length; i++)
        {
            var a = p + new Vector2((w + g) * i, 0);
            ImGui.SetCursorScreenPos(a);
            if (ImGui.InvisibleButton($"{id}{i}", new(w, h)))
                at = i;
            var b = a + new Vector2(w, h);
            var on = at == i;
            Fill(d, a, b, on ? tint : Tone(0x0A0812, .9f), 0, 0, 8 * S);
            if (on)
                Grime(d, a, b - new Vector2(8 * S, 0), i + 40, 1, A(White, .1f), A(Dark, .35f));
            else
                Line(d, a, b, A(tint, ImGui.IsItemHovered() ? .8f : .3f), S, 0, 0, 8 * S);
            Mid(d, Face.Title, 16 * S, (a + b) / 2, on ? Dark : ImGui.IsItemHovered() ? White : Grey,
                names[i].ToUpperInvariant());
        }
        d.AddRectFilled(p + new Vector2(0, h + 2 * S), p + new Vector2((w + g) * names.Length - g, h + 3 * S),
            A(tint, .5f));
        ImGui.SetCursorScreenPos(p + new Vector2(0, h + 8 * S));
        ImGui.Dummy(default);
    }

    private static int colours, vars;

    public static void Push()
    {
        colours = vars = 0;
        void K(ImGuiCol k, uint c)
        {
            ImGui.PushStyleColor(k, c);
            colours++;
        }
        K(ImGuiCol.Text, White);
        K(ImGuiCol.TextDisabled, Grey);
        K(ImGuiCol.FrameBg, A(Panel2, .9f));
        K(ImGuiCol.FrameBgHovered, Tone(0x2B2450));
        K(ImGuiCol.FrameBgActive, Tone(0x352C63));
        K(ImGuiCol.Border, A(Cyan, .35f));
        K(ImGuiCol.ChildBg, 0);
        K(ImGuiCol.WindowBg, 0);
        K(ImGuiCol.PopupBg, Tone(0x110D1F, .98f));
        K(ImGuiCol.SliderGrab, Cyan);
        K(ImGuiCol.SliderGrabActive, Pink);
        K(ImGuiCol.CheckMark, Cyan);
        K(ImGuiCol.Header, A(Pink, .35f));
        K(ImGuiCol.HeaderHovered, A(Pink, .25f));
        K(ImGuiCol.HeaderActive, A(Pink, .5f));
        K(ImGuiCol.Button, A(Cyan, .15f));
        K(ImGuiCol.ButtonHovered, A(Cyan, .3f));
        K(ImGuiCol.ButtonActive, A(Cyan, .6f));
        K(ImGuiCol.ScrollbarBg, A(White, .03f));
        K(ImGuiCol.ScrollbarGrab, A(Cyan, .35f));
        K(ImGuiCol.ScrollbarGrabHovered, A(Cyan, .6f));
        K(ImGuiCol.ScrollbarGrabActive, Cyan);
        K(ImGuiCol.TextSelectedBg, A(Pink, .45f));
        K(ImGuiCol.TableHeaderBg, A(Cyan, .14f));
        K(ImGuiCol.TableRowBg, 0);
        K(ImGuiCol.TableRowBgAlt, A(White, .03f));
        K(ImGuiCol.TableBorderLight, A(Cyan, .2f));
        K(ImGuiCol.TableBorderStrong, A(Cyan, .3f));
        void F(ImGuiStyleVar k, float v)
        {
            ImGui.PushStyleVar(k, v);
            vars++;
        }
        void P(ImGuiStyleVar k, float x, float y)
        {
            ImGui.PushStyleVar(k, new Vector2(x, y));
            vars++;
        }

        F(ImGuiStyleVar.WindowBorderSize, 0);
        F(ImGuiStyleVar.FrameBorderSize, S);
        F(ImGuiStyleVar.FrameRounding, 0);
        F(ImGuiStyleVar.ScrollbarSize, 9 * S);
        F(ImGuiStyleVar.ScrollbarRounding, 0);
        F(ImGuiStyleVar.GrabMinSize, 12 * S);
        F(ImGuiStyleVar.GrabRounding, 0);
        F(ImGuiStyleVar.PopupRounding, 0);
        P(ImGuiStyleVar.WindowPadding, 0, 0);
        P(ImGuiStyleVar.FramePadding, 8 * S, 6 * S);
        P(ImGuiStyleVar.ItemSpacing, 8 * S, 7 * S);
        P(ImGuiStyleVar.ItemInnerSpacing, 6 * S, 4 * S);
        P(ImGuiStyleVar.CellPadding, 6 * S, 4 * S);
    }

    public static void Pop()
    {
        ImGui.PopStyleVar(vars);
        ImGui.PopStyleColor(colours);
    }

    public static void Body(ImDrawListPtr d, Vector2 a, Vector2 b)
    {
        float l = 34 * S, s = 8 * S;
        Vector2 P(float x, float y) => a + new Vector2(x, y) * S;
        for (var i = 4; i >= 1; i--)
            Line(d, a - new Vector2(i * 2 * S), b + new Vector2(i * 2 * S), A(0, .16f), 3 * S, s, l, s, l);
        Fill(d, new(b.X - 3 * S, a.Y + 96 * S), new(b.X + 6 * S, a.Y + 150 * S), Metal(0x3A394A));
        Fill(d, new(b.X - 3 * S, a.Y + 160 * S), new(b.X + 6 * S, a.Y + 186 * S), A(Cyan, .9f));
        for (var i = 0; i < 6; i++)
            d.AddLine(new(b.X, a.Y + (102 + i * 8) * S), new(b.X + 6 * S, a.Y + (102 + i * 8) * S), A(Dark, .7f),
                2 * S);
        Fill(d, a, b, Shell, s, l, s, l);
        Fill(d, a + new Vector2(3 * S), b - new Vector2(3 * S), Metal(0x191823), s, l - S, s, l - S);
        d.AddRectFilled(a + new Vector2(0, s), P(12, 120), Metal(0x12121A));
        d.AddRectFilled(new(b.X - 12 * S, b.Y - 120 * S), b - new Vector2(0, s), Metal(0x12121A));
        for (var i = 0; i < 9; i++)
        {
            d.AddLine(P(2, 20 + i * 11), P(10, 14 + i * 11), Metal(0x2C2B38), 2 * S);
            d.AddLine(new(b.X - 10 * S, b.Y - (20 + i * 11) * S), new(b.X - 2 * S, b.Y - (26 + i * 11) * S),
                Metal(0x2C2B38), 2 * S);
        }

        Grime(d, a + new Vector2(12 * S, 4 * S), new(b.X - 36 * S, a.Y + 19 * S), 1, 3, A(White, .10f), A(0, .35f));
        Grime(d, new(a.X + 36 * S, b.Y - 19 * S), b - new Vector2(12 * S, 4 * S), 2, 3, A(White, .10f), A(0, .35f));
        Grime(d, P(4, 40), new(a.X + 19 * S, b.Y - 40 * S), 3, 3, A(White, .10f), A(0, .35f));
        Grime(d, new(b.X - 19 * S, a.Y + 40 * S), new(b.X - 4 * S, b.Y - 20 * S), 4, 3, A(White, .10f), A(0, .35f));
        for (var i = 0; i < 46 * Worn; i++)
        {
            var top = i % 2 == 0;
            var x = a.X + (44 + F(9, i) * 800) * S;
            var w = (4 + F(10, i) * 26) * S;
            var y = top ? a.Y : b.Y - 2 * S;
            if (x + w > b.X - 44 * S)
                continue;
            d.AddRectFilled(new(x, y), new(x + w, y + (1 + R(11, i) % 2) * S), Metal(0x77768A, .75f));
        }

        Line(d, a, b, Metal(0x55546A), 1.5f * S, s, l, s, l);
        Line(d, a + new Vector2(6 * S), b - new Vector2(6 * S), A(Dark, .8f), S, s, l - 3 * S, s, l - 3 * S);
        var t0 = new Vector2(a.X + 60 * S, b.Y - 15 * S);
        var t1 = t0 + new Vector2(118, 10) * S;
        d.AddRectFilled(t0, t1, A(Dark, .9f));
        Hazard(d, t0, t1, A(Gold, .85f));
        Grime(d, t0, t1, 21, 9, A(0, .55f), A(0, .55f));
        Text(d, Face.Title, 11 * S, new(b.X - 214 * S, b.Y - 16 * S), Metal(0x9A99AE), "VT-07  SER 4471-C");
        Bars(d, new(b.X - 116 * S, b.Y - 14 * S), 62 * S, 8 * S, Metal(0x9A99AE), 5);
        for (var i = 0; i < 12; i++)
            d.AddRectFilled(P(150 + i * 7, 7), P(153 + i * 7, 14), A(0, .75f));
        d.AddRectFilled(P(60, 8), P(140, 12), A(Cyan, .85f));
        Grime(d, P(60, 7), P(140, 13), 22, 8, A(0, .6f), A(0, .6f));
        foreach (var q in new[]
        {
            P(22, 11),
            new Vector2(b.X - 46 * S, a.Y + 11 * S),
            new Vector2(a.X + 46 * S, b.Y - 10 * S),
            new Vector2(b.X - 22 * S, b.Y - 11 * S)
        }

        )
        {
            d.AddCircleFilled(q, 4.5f * S, A(0, .6f), 6);
            d.AddCircleFilled(q, 3.4f * S, Metal(0x4A495C), 6);
            d.AddLine(q - new Vector2(2, 1) * S, q + new Vector2(2, 1) * S, A(0, .8f), 1.2f * S);
        }
        Scratch(d, a, new(b.X, a.Y + 20 * S), 30, 9, A(White, .10f));
        Scratch(d, new(a.X, b.Y - 20 * S), b, 31, 9, A(White, .10f));
    }

    public static void City(ImDrawListPtr d, Vector2 a, Vector2 b)
    {
        var mid = a.Y + (b.Y - a.Y) * .62f;
        d.AddRectFilledMultiColor(a, new(b.X, mid), Tone(0x0A0812), Tone(0x0A0812), Tone(0x2B2450), Tone(0x241440));
        d.AddRectFilledMultiColor(new(a.X, mid), b, Tone(0x241440), Tone(0x2B2450), Tone(0x0A0812), Tone(0x0A0812));
        d.AddRectFilledMultiColor(
            new(a.X, a.Y + (b.Y - a.Y) * .30f), new(b.X, mid), A(Cyan, 0), A(Cyan, 0), A(Cyan, .22f), A(Cyan, .10f));
        for (var i = 0; i < 2; i++)
        {
            var o = new Vector2(a.X + (260 + i * 390) * S, b.Y - 120 * S);
            var g = (float)Math.Sin(T * .13 + i * 2) * .35f - .1f;
            d.AddTriangleFilled(
                o, o + new Vector2(g - .09f, -1) * 420 * S, o + new Vector2(g + .09f, -1) * 420 * S, A(White, .022f));
        }

        for (var layer = 0; layer < 3; layer++)
        {
            var x = a.X;
            var i = 0;
            var c = layer switch
            {
                0 => Tone(0x241440),
                1 => Tone(0x15111F),
                _ => Tone(0x07060C)};
            while (x < b.X)
            {
                var h = R(layer + 60, i++);
                var w = (22 + h % 46) * S;
                var top = b.Y - ((layer == 0 ? 210 : layer == 1 ? 130 : 46)
                    + (h >> 8) % (layer == 2 ? 34u : 120u)) * S;
                var e = Math.Min(x + w, b.X);
                d.AddRectFilled(new(x, top), new(e, b.Y), c);
                if (h % 3 == 0)
                    d.AddRectFilled(new(x + 5 * S, top - 9 * S), new(Math.Min(x + 17 * S, e), top), c);
                if (h % 4 == 1)
                {
                    d.AddLine(new((x + e) / 2, top), new((x + e) / 2, top - 30 * S), c, 2 * S);
                    if (T % 2 < 1)
                        d.AddCircleFilled(new((x + e) / 2, top - 30 * S), 1.6f * S, A(Cyan, .9f), 6);
                }
                if (layer == 1 && h % 5 == 0 && e - x > 26 * S)
                {
                    var q = new Vector2(x + 5 * S, top + 14 * S);
                    var lit = R((int)(T * 7), i) % 13 != 0;
                    d.AddRectFilled(q, q + new Vector2(11, 52) * S,
                        A((h >> 4) % 2 == 0 ? Pink : Gold, lit ? .55f : .15f));
                    for (var k = 0; k < 5; k++)
                        d.AddRectFilled(q + new Vector2(3, 5 + k * 9) * S, q + new Vector2(8, 10 + k * 9) * S,
                            A(Dark, .7f));
                }
                if (layer > 0)
                    for (var wy = 0; top + (10 + wy * 9) * S < b.Y - 4 * S; wy++)
                        for (var wx = 0; x + (6 + wx * 8) * S < e - 5 * S; wx++)
                        {
                            var q = R(i * 97 + wx, wy + layer * 50);
                            if (q % 9 != 0)
                                continue;
                            var o = new Vector2(x + (6 + wx * 8) * S, top + (10 + wy * 9) * S);
                            d.AddRectFilled(o, o + new Vector2(3, 3) * S,
                                A((q >> 5) % 4 == 0 ? Cyan : Gold, layer == 2 ? .55f : .30f));
                        }

                x += w + (h >> 12) % 4 * S;
            }
            if (layer < 2)
                d.AddRectFilledMultiColor(
                    new(a.X, b.Y - 210 * S), b, A(Cyan, 0), A(Cyan, 0), A(Cyan, .10f), A(Cyan, .06f));
        }
        for (var i = 0; i < 90; i++)
        {
            var sp = 420 + F(80, i) * 380;
            var y = a.Y + (float)((F(81, i) * 900 + T * sp) % ((b.Y - a.Y) / S + 30)) * S - 20 * S;
            var x = a.X + F(82, i) * (b.X - a.X);
            if (y > a.Y && y < b.Y - 14 * S)
                d.AddLine(new(x, y), new(x - 2 * S, y + 13 * S), A(White, .10f), S);
        }
    }

    public static void Glass(ImDrawListPtr d, Vector2 a, Vector2 b)
    {
        for (var y = a.Y; y < b.Y; y += 3 * S)
            d.AddLine(new(a.X, y), new(b.X, y), A(0, .15f), 1);
        Scratch(d, a, b, 70, 16, A(White, .055f));
        Grime(d, a, b, 71, .35f, A(White, .05f), A(0, .30f));
        d.AddRectFilledMultiColor(a, new(a.X + 70 * S, b.Y), A(0, .30f * Worn), A(0, 0), A(0, 0), A(0, .30f * Worn));
        d.AddRectFilledMultiColor(new(b.X - 70 * S, a.Y), b, A(0, 0), A(0, .30f * Worn), A(0, .30f * Worn), A(0, 0));
        if (Worn > .3f)
        {
            var o = new Vector2(b.X, a.Y + 60 * S);
            Vector2 Q(float x, float y) => o + new Vector2(x, y) * S;
            foreach (var (p, q) in new[]
            {
                (Q(0, 0), Q(-26, 12)),
                (Q(-26, 12), Q(-38, 34)),
                (Q(-26, 12), Q(-52, 6)),
                (Q(0, 0), Q(-14, 30)),
                (Q(-14, 30), Q(-20, 62)),
                (Q(0, 0), Q(-20, -18))
            }

            )
            {
                d.AddLine(p, q, A(White, .26f), S);
                d.AddLine(p + new Vector2(1.5f * S), q + new Vector2(1.5f * S), A(0, .4f), S);
            }
        }
        if (T % 5.3 < .14 && Worn > 0)
        {
            var y = a.Y + F((int)(T / 5.3), 3) * (b.Y - a.Y - 30 * S);
            d.AddRectFilled(new(a.X, y), new(b.X, y + 7 * S), A(Cyan, .16f));
            d.AddRectFilled(new(a.X + 80 * S, y + 9 * S), new(b.X, y + 11 * S), A(Pink, .20f));
        }
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Dalamud;
using Dalamud.Interface.ManagedFontAtlas;

namespace VenueNpcs;

public sealed class Letters : IDisposable
{
    private static readonly ushort[] Basic =
        [0x20, 0x17F, 0x2010, 0x2027, 0x2030, 0x205E, 0x20A0, 0x20BF, 0x2122, 0x2122, 0xE020, 0xE0DB, 0];

    private static readonly HashSet<char> seen = [];
    private static bool more;

    private readonly IFontAtlas atlas;
    private readonly IFontHandle font;
    private readonly Func<int> han;
    private ushort[] want = [];
    private int style;
    private double next;

    public Letters(Func<int> hanStyle)
    {
        han = hanStyle;
        style = Math.Clamp(han(), 0, 3);
        atlas = Plugin.Pi.UiBuilder.CreateFontAtlas(FontAtlasAutoRebuildMode.Async, true, "letters");
        font = atlas.NewDelegateFontHandle(e => e.OnPreBuild(Build));
    }

    public void Dispose()
    {
        font.Dispose();
        atlas.Dispose();
    }

    public IDisposable? Push() => font.Available ? font.Push() : null;

    public static void Need(string s)
    {
        foreach (var c in s)
            if (c > 0x17F && !char.IsSurrogate(c) && !char.IsControl(c) && !(c >= 0xE000 && c < 0xF900)
                && seen.Count < 6000 && seen.Add(c))
                more = true;
    }

    public void Tick(double now)
    {
        if (now < next || !more && style == Math.Clamp(han(), 0, 3))
            return;
        next = now + 1.5;
        more = false;
        style = Math.Clamp(han(), 0, 3);
        want = Ranges(seen);
        atlas.BuildFontsAsync().ContinueWith(t => Plugin.Log.Warning(t.Exception, "Fonts"),
            System.Threading.Tasks.TaskContinuationOptions.OnlyOnFaulted);
    }

    public static ushort[] Ranges(IEnumerable<char> letters)
    {
        var r = new List<ushort>();
        foreach (var c in letters.OrderBy(c => c))
            if (r.Count > 0 && r[^1] == c - 1)
                r[^1] = c;
            else
                r.AddRange([c, c]);
        r.Add(0);
        return [.. r];
    }

    private void Build(IFontAtlasBuildToolkitPreBuild t)
    {
        var px = Plugin.Pi.UiBuilder.FontDefaultSizePx;
        var main = t.AddDalamudDefaultFont(px, Basic);
        t.Font = main;
        var need = want;
        if (need.Length < 2)
            return;

        SafeFontConfig With(int no) => new() { SizePx = px, GlyphRanges = need, MergeFont = main, FontNo = no };
        if (Any(need, 0x1100, 0x11FF) || Any(need, 0x2E80, 0xD7FF) || Any(need, 0xF900, 0xFAFF)
            || Any(need, 0xFE30, 0xFE4F) || Any(need, 0xFF00, 0xFFEF))
            foreach (var no in new[] { style, 0, 1, 2, 3 }.Distinct())
                Try(() => t.AddDalamudAssetFont(DalamudAsset.NotoSansCjkMedium, With(no)));

        var dir = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
        void File(string name, params (int a, int b)[] scripts)
        {
            var path = Path.Combine(dir, name);
            if (scripts.Any(x => Any(need, x.a, x.b)) && System.IO.File.Exists(path))
                Try(() => t.AddFontFromFile(path, With(0)));
        }

        (int, int)[] west = [(0x180, 0x74F), (0x10A0, 0x10FF), (0x1C80, 0x1CBF), (0x1E00, 0x1FFF), (0xFB00, 0xFEFF)];
        File("segoeui.ttf", west);
        File("tahoma.ttf", west);
        File("LeelawUI.ttf", (0x0E00, 0x0EFF));
        File("gadugi.ttf", (0x13A0, 0x167F), (0x18B0, 0x18FF), (0xAB70, 0xABBF));
        File("ebrima.ttf", (0x1200, 0x139F), (0x2D30, 0x2DDF), (0xA500, 0xA63F));
        File("seguisym.ttf", (0x2000, 0x2BFF));
    }

    private static bool Any(ushort[] r, int a, int b)
    {
        for (var i = 0; i + 1 < r.Length; i += 2)
            if (r[i] <= b && r[i + 1] >= a)
                return true;
        return false;
    }

    private static void Try(Action a)
    {
        try
        {
            a();
        }
        catch (Exception e)
        {
            Plugin.Log.Debug(e, "A font could not be loaded");
        }
    }

    // is hindi right to left too? go check idiot

    private static readonly Dictionary<char, (char alone, char end, char start, char mid)> Shapes = MakeShapes();

    private static Dictionary<char, (char, char, char, char)> MakeShapes()
    {
        var d = new Dictionary<char, (char, char, char, char)>();
        var at = 0xFE80;
        void Add(string letters, int forms)
        {
            foreach (var c in letters)
            {
                var f = (char)at;
                d[c] = forms == 1 ? (f, f, '\0', '\0') : forms == 2 ? (f, (char)(at + 1), '\0', '\0')
                    : (f, (char)(at + 1), (char)(at + 2), (char)(at + 3));
                at += forms;
            }
        }
        Add("\u0621", 1);
        Add("\u0622\u0623\u0624\u0625", 2);
        Add("\u0626", 4);
        Add("\u0627", 2);
        Add("\u0628", 4);
        Add("\u0629", 2);
        Add("\u062A\u062B\u062C\u062D\u062E", 4);
        Add("\u062F\u0630\u0631\u0632", 2);
        Add("\u0633\u0634\u0635\u0636\u0637\u0638\u0639\u063A\u0641\u0642\u0643\u0644\u0645\u0646\u0647", 4);
        Add("\u0648\u0649", 2);
        Add("\u064A", 4);
        d['\u067E'] = ('\uFB56', '\uFB57', '\uFB58', '\uFB59');
        d['\u0679'] = ('\uFB66', '\uFB67', '\uFB68', '\uFB69');
        d['\u0686'] = ('\uFB7A', '\uFB7B', '\uFB7C', '\uFB7D');
        d['\u0688'] = ('\uFB88', '\uFB89', '\0', '\0');
        d['\u0698'] = ('\uFB8A', '\uFB8B', '\0', '\0');
        d['\u0691'] = ('\uFB8C', '\uFB8D', '\0', '\0');
        d['\u06A9'] = ('\uFB8E', '\uFB8F', '\uFB90', '\uFB91');
        d['\u06AF'] = ('\uFB92', '\uFB93', '\uFB94', '\uFB95');
        d['\u06BA'] = ('\uFB9E', '\uFB9F', '\0', '\0');
        d['\u06BE'] = ('\uFBAA', '\uFBAB', '\uFBAC', '\uFBAD');
        d['\u06C1'] = ('\uFBA6', '\uFBA7', '\uFBA8', '\uFBA9');
        d['\u06D2'] = ('\uFBAE', '\uFBAF', '\0', '\0');
        d['\u06CC'] = ('\uFBFC', '\uFBFD', '\uFBFE', '\uFBFF');
        d['\u0640'] = ('\u0640', '\u0640', '\u0640', '\u0640');
        return d;
    }

    public static bool Right(char c) => c is >= '\u0590' and <= '\u08FF' or >= '\uFB1D' and <= '\uFDFF' or >= '\uFE70' and <= '\uFEFC';
    public static bool AnyRight(string s)
    {
        foreach (var c in s)
            if (Right(c))
                return true;
        return false;
    }

    public static bool StartsRight(string s)
    {
        foreach (var c in s)
            if (Right(c))
                return true;
            else if (char.IsLetter(c))
                return false;
        return false;
    }

    public static string Show(string s)
    {
        if (AnyRight(s))
            s = Turn(Shape(s));
        Need(s);
        return s;
    }

    public static string Shape(string s)
    {
        s = new string(s.Where(c => c is not (>= '\u064B' and <= '\u065F' or '\u0670')).ToArray());
        var b = new StringBuilder();
        for (var i = 0; i < s.Length; i++)
        {
            if (!Shapes.TryGetValue(s[i], out var f))
            {
                b.Append(s[i]);
                continue;
            }
            var before = i > 0 && Shapes.TryGetValue(s[i - 1], out var q) && q.start != '\0' && f.end != f.alone
                || s[i] == '\u0640';
            if (s[i] == '\u0644' && i + 1 < s.Length && "\u0622\u0623\u0625\u0627".IndexOf(s[i + 1]) is >= 0 and var k)
            {
                b.Append((char)(0xFEF5 + k * 2 + (before ? 1 : 0)));
                i++;
                continue;
            }

            var after = f.start != '\0' && i + 1 < s.Length && Shapes.TryGetValue(s[i + 1], out var n) && n.end != n.alone
                || f.start != '\0' && i + 1 < s.Length && s[i + 1] == '\u0640';
            b.Append(before ? after ? f.mid : f.end : after ? f.start : f.alone);
        }

        return b.ToString();
    }

    public static string Turn(string s)
    {
        var b = StartsRight(s) ? 1 : 0;
        var lv = new int[s.Length];
        for (var i = 0; i < s.Length; i++)
            lv[i] = Right(s[i]) ? 1 : char.IsLetterOrDigit(s[i]) ? b * 2 : "()[]{}".Contains(s[i]) ? b : -1;
        for (var i = 0; i < s.Length; i++)
        {
            if (lv[i] >= 0)
                continue;
            var j = i;
            while (j < s.Length && lv[j] < 0)
                j++;
            var l = i > 0 ? lv[i - 1] : b;
            var r = j < s.Length ? lv[j] : b;
            for (; i < j; i++)
                lv[i] = l == r ? l : b;
            i--;
        }
        var o = s.ToCharArray();
        for (var i = 0; i < o.Length; i++)
            if (lv[i] % 2 == 1 && "()[]{}<>\u00AB\u00BB".IndexOf(o[i]) is >= 0 and var k)
                o[i] = "()[]{}<>\u00AB\u00BB"[k ^ 1];
        for (var level = 2; level > 0; level--)
            for (var i = 0; i < o.Length; i++)
            {
                if (lv[i] < level)
                    continue;
                var j = i;
                while (j < o.Length && lv[j] >= level)
                    j++;
                Array.Reverse(o, i, j - i);
                Array.Reverse(lv, i, j - i);
                i = j;
            }

        return new string(o);
    }

    public static bool Breaks(char c) => c == ' ' || c is >= '\u2E80' and <= '\uA4CF' or >= '\uF900' and <= '\uFAFF' or >= '\uFF00' and <= '\uFFEF';

    public static int Fit(string s, float width, Func<string, float> measure)
    {
        var cut = 0;
        for (var i = 1; i <= s.Length; i++)
            if (i == s.Length || s[i] == ' ' || Breaks(s[i - 1]) && s[i - 1] != ' ')
            {
                if (measure(s[..i]) > width)
                    break;
                cut = i;
            }
        return cut;
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Text.Json;

namespace VenueNpcs;

public enum Role
{
    Receptionist,
    Idle
}

public sealed class Look
{
    public byte[] Customize { get; set; } = [];
    public ulong[] Gear { get; set; } = [];
    public ushort Glasses { get; set; }
    public ulong MainHand { get; set; }
    public ulong OffHand { get; set; }
    public bool Visor { get; set; }
    public bool HideEars { get; set; }
}

public sealed class Theme
{
    public uint Main { get; set; } = 0xFF5140;
    public uint Second { get; set; } = 0x4FD1C0;
    public uint Third { get; set; } = 0xE3C15A;
    public uint Frame { get; set; } = 0x2A2726;
    public uint Screen { get; set; } = 0x110D0D;
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int Font { get; set; }
    public int Scene { get; set; }
    public string Picture { get; set; } = "";
    public float Focus { get; set; } = 0.5f;
    public float Across { get; set; } = 0.5f;
    public float Zoom { get; set; } = 1;
    public float Tint { get; set; }
    public float Wear { get; set; } = 0.6f;
    public Dictionary<string, uint> Icons { get; set; } = [];
    public int V { get; set; }
    public float Dim { get; set; } = 0.25f;
    public bool Everywhere { get; set; } = true;
}

public sealed class Card
{
    public bool Show { get; set; } = true;
    public string Job { get; set; } = "";
    public string Line { get; set; } = "";
    public string About { get; set; } = "";
    public List<string> Facts { get; set; } = [];
    public string Picture { get; set; } = "";
    public float Focus { get; set; } = 0.3f;
}

public sealed class Person
{
    public string Name { get; set; } = "";
    public ushort World { get; set; }
    public Card Card { get; set; } = new();
}

public sealed class Npc
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string Name { get; set; } = "NPC";
    public Role Role { get; set; }

    [System.Text.Json.Serialization.JsonIgnore]
    public bool Talks { get => Role == Role.Receptionist; set => Role = value ? Role.Receptionist : Role.Idle; }
    public bool Show { get; set; } = true;
    public float X { get; set; }
    public float Y { get; set; }
    public float Z { get; set; }
    public float Turn { get; set; }
    public ushort Idle { get; set; }
    public ushort GreetMove { get; set; }
    public ushort ByeMove { get; set; }
    public bool ShowWeapon { get; set; }
    public Card Card { get; set; } = new();
    public Look? Look { get; set; }
    public string ModsFrom { get; set; } = "";
    public ushort ModsWorld { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Pack? Pack { get; set; }
    public int Way { get; set; }
    public bool HasArea { get; set; }
    public float AreaX { get; set; }
    public float AreaY { get; set; }
    public float AreaZ { get; set; }
    public float AreaSize { get; set; } = 3;
    internal Vector3 Area => HasArea ? new(AreaX, AreaY, AreaZ) : new(X, Y, Z);
    public float Stay { get; set; } = 5;
    public float Again { get; set; } = 10;
    public float Quiet { get; set; } = 30;
    public float Linger { get; set; } = 0.8f;
    public List<string> Chats { get; set; } = [];
    public List<string> Greet { get; set; } = [];
    public List<string> GreetMany { get; set; } = [];
    public List<string> Bye { get; set; } = [];
    public List<string> ByeMany { get; set; } = [];
}

public sealed class Regular
{
    public string Name { get; set; } = "";
    public List<string> Greet { get; set; } = [];
    public List<string> Bye { get; set; } = [];
    public ushort Move { get; set; }
}

public sealed class Dish
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string Name { get; set; } = "";
    public string Group { get; set; } = "Drinks";
    public string Price { get; set; } = "";
    public string About { get; set; } = "";
    public string Picture { get; set; } = "";
    public float Focus { get; set; } = 0.5f;
    public bool SoldOut { get; set; }
}

public sealed class Detail
{
    public string Label { get; set; } = "";
    public string Value { get; set; } = "";
}

public sealed class Venue
{
    public string Title { get; set; } = "My venue";
    public string Place { get; set; } = "";
    public string Owner { get; set; } = "";
    public string Server { get; set; } = "";
    public long Stamp { get; set; }
    public bool HasDoor { get; set; }
    public float DoorX { get; set; }
    public float DoorY { get; set; }
    public float DoorZ { get; set; }
    public float DoorSize { get; set; } = 2.5f;
    public float StayMinutes { get; set; } = 5;
    public float CooldownMinutes { get; set; } = 10;
    public List<string> Staff { get; set; } = [];
    public List<Regular> Regulars { get; set; } = [];
    public List<Person> People { get; set; } = [];
    public Theme Look { get; set; } = new();
    public string About { get; set; } = "";
    public string Discord { get; set; } = "";
    public List<Detail> Details { get; set; } = [];
    public List<Dish> Menu { get; set; } = [];
    public Dictionary<string, byte[]>? Pictures { get; set; }
    internal IEnumerable<Card> Cards => Npcs.Select(n => n.Card).Concat(People.Select(x => x.Card));
    public List<Npc> Npcs { get; set; } = [];
}

public static class Share
{
    private const string Mark = "VNPC1:";
    public static readonly string[] IconNames =
        ["Crew", "Profiles", "Regulars", "Share", "Radar", "Style", "Setup", "Venue", "Menu"];
    public const int MaxNpcs = 8, MaxLines = 20, MaxText = 180, MaxStaff = 60, MaxRegulars = 40, MaxPeople = 40,
        MaxAbout = 2000, MaxFacts = 8, MaxFile = 32_000_000, MaxDishes = 80, MaxDetails = 14;

    private const string SignedMark = "VNPC2:";

    private static byte[] Squeeze(Venue v)
    {
        using var ms = new MemoryStream();
        using (var z = new BrotliStream(
            ms, v.Pictures == null ? CompressionLevel.SmallestSize : CompressionLevel.Fastest, true))
            JsonSerializer.Serialize(z, v);
        return ms.ToArray();
    }

    public static string Pack(Venue v) => Mark + Convert.ToBase64String(Squeeze(v));

    public static string PackSigned(Venue v, string secret)
    {
        v.Stamp = Math.Max(v.Stamp + 1, DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        var data = Squeeze(v);
        return SignedMark + Convert.ToBase64String(data) + ":" + Convert.ToBase64String(Lock.Sign(data, secret));
    }

    public static Venue Unpack(string code, bool own = false)
    {
        code = code.Trim().Trim('`').Trim();
        var signed = code.StartsWith(SignedMark, StringComparison.Ordinal);
        if (!signed && !code.StartsWith(Mark, StringComparison.Ordinal) || code.Length > MaxFile)
            throw new InvalidDataException("That is not a venue file or code.");
        var part = code[Mark.Length..].Split(':');
        if (part.Length != (signed ? 2 : 1))
            throw new InvalidDataException("That venue file is damaged.");
        var data = Convert.FromBase64String(part[0]);
        using var z = new BrotliStream(new MemoryStream(data), CompressionMode.Decompress);
        using var all = new MemoryStream();
        var buf = new byte[65536];
        for (int n; (n = z.Read(buf)) > 0;)
        {
            all.Write(buf, 0, n);
            if (all.Length > MaxFile * 2L)
                throw new InvalidDataException("That venue file is too large.");
        }

        var v = JsonSerializer.Deserialize<Venue>(all.GetBuffer().AsSpan(0, (int)all.Length))
            ?? throw new InvalidDataException("That venue code is empty.");
        if (signed && !Lock.Check(data, Convert.FromBase64String(part[1]), v.Owner ?? ""))
            throw new InvalidDataException("This file was changed after the owner saved it, so it was not opened.");
        if (!signed && !own)
            v.Owner = "";
        return Clean(v);
    }

    public static Venue Clean(Venue v)
    {
        v.Title = Text(v.Title, 60);
        v.Place = Text(v.Place, 80);
        v.Owner = Text(v.Owner, 300);
        v.Stamp = Math.Max(0, v.Stamp);
        v.Server = Address(v.Server);
        v.DoorX = Num(v.DoorX, -5000, 5000);
        v.DoorY = Num(v.DoorY, -5000, 5000);
        v.DoorZ = Num(v.DoorZ, -5000, 5000);
        v.DoorSize = Num(v.DoorSize, 0.5f, 15);
        v.StayMinutes = Num(v.StayMinutes, 0, 240);
        v.CooldownMinutes = Num(v.CooldownMinutes, 0, 1440);
        v.Staff = Lines(v.Staff, MaxStaff);
        v.Regulars = (v.Regulars ?? []).Where(r => r != null).Take(MaxRegulars).ToList();
        foreach (var r in v.Regulars)
        {
            r.Name = Text(r.Name, 40).Trim();
            r.Greet = Lines(r.Greet, MaxLines);
            r.Bye = Lines(r.Bye, MaxLines);
        }
        v.Regulars = v.Regulars.Where(r => r.Name.Length > 0)
            .DistinctBy(r => r.Name, StringComparer.OrdinalIgnoreCase).ToList();
        var k = v.Look ??= new();
        k.Main &= 0xFFFFFF;
        k.Second &= 0xFFFFFF;
        k.Third &= 0xFFFFFF;
        k.Frame &= 0xFFFFFF;
        k.Screen &= 0xFFFFFF;
        k.Scene = Math.Clamp(k.Scene, 0, 2);
        k.Font = Math.Clamp(k.Font, 0, Skin.Fonts.Length - 1);
        k.Focus = Num(k.Focus, 0, 1);
        k.Dim = Num(k.Dim, 0, .9f);
        k.Across = Num(k.Across, 0, 1);
        k.Zoom = Num(k.Zoom, 1, 4);
        k.Tint = Num(k.Tint, 0, .8f);
        k.Wear = Num(k.Wear, 0, 1);
        k.Icons = (k.Icons ?? []).Where(x => IconNames.Contains(x.Key))
            .ToDictionary(x => x.Key, x => x.Value & 0xFFFFFF);
        if (k.V < 2)
        {
            if ((k.Main, k.Second, k.Third, k.Frame, k.Screen) == (0x23E6F2u, 0xFF3D81u, 0xFFC23Du, 0x23222Eu,
                0x120C22u))
            {
                var n = new Theme();
                (k.Main, k.Second, k.Third, k.Frame, k.Screen) = (n.Main, n.Second, n.Third, n.Frame, n.Screen);
            }

            k.V = 2;
        }

        if (!IsPicture(k.Picture))
            k.Picture = "";
        v.About = Long(v.About);
        v.Discord = Invite(v.Discord);
        v.Details = (v.Details ?? []).Where(x => x != null).Take(MaxDetails).ToList();
        foreach (var x in v.Details)
        {
            x.Label = Text(x.Label, 30);
            x.Value = Text(x.Value, 200);
        }
        if (v.Discord.Length > 0)
        {
            if (v.Details.All(x => x.Value != v.Discord) && v.Details.Count < MaxDetails)
                v.Details.Add(new Detail { Label = "Discord", Value = v.Discord });
            v.Discord = "";
        }

        v.Menu = (v.Menu ?? []).Where(x => x != null).Take(MaxDishes).ToList();
        var dishes = new HashSet<string>();
        foreach (var x in v.Menu)
        {
            x.Id = Text(x.Id, 16);
            if (x.Id.Length == 0 || !dishes.Add(x.Id))
            {
                x.Id = Guid.NewGuid().ToString("N")[..8];
                dishes.Add(x.Id);
            }
            x.Name = Text(x.Name, 40);
            x.Group = Text(x.Group, 24);
            x.Price = Text(x.Price, 24);
            x.About = Text(x.About, 160);
            x.Focus = Num(x.Focus, 0, 1);
            if (!IsPicture(x.Picture))
                x.Picture = "";
        }
        v.People = (v.People ?? []).Where(x => x != null).Take(MaxPeople).ToList();
        foreach (var x in v.People)
        {
            x.Name = Text(x.Name, 31).Trim();
            x.Card = CleanCard(x.Card);
        }
        v.People = v.People.Where(x => IsName(x.Name)).DistinctBy(x => (x.Name, x.World)).ToList();
        v.Npcs = (v.Npcs ?? []).Where(n => n != null).Take(MaxNpcs).ToList();
        var ids = new HashSet<string>();
        foreach (var n in v.Npcs)
        {
            n.Id = Text(n.Id, 16);
            if (n.Id.Length == 0 || !ids.Add(n.Id))
            {
                n.Id = Guid.NewGuid().ToString("N")[..8];
                ids.Add(n.Id);
            }

            n.Name = Text(n.Name, 30);
            n.ModsFrom = Text(n.ModsFrom, 31).Trim();
            n.Pack = Packs.Clean(n.Pack);
            if (!Enum.IsDefined(n.Role))
                n.Role = Role.Idle;
            n.Card = CleanCard(n.Card);
            n.X = Num(n.X, -5000, 5000);
            n.Y = Num(n.Y, -5000, 5000);
            n.Z = Num(n.Z, -5000, 5000);
            n.Turn = Num(n.Turn, -7, 7);
            n.AreaX = Num(n.AreaX, -5000, 5000);
            n.AreaY = Num(n.AreaY, -5000, 5000);
            n.AreaZ = Num(n.AreaZ, -5000, 5000);
            n.AreaSize = Num(n.AreaSize, 0.5f, 15);
            n.Greet = Lines(n.Greet, MaxLines);
            n.GreetMany = Lines(n.GreetMany, MaxLines);
            n.Bye = Lines(n.Bye, MaxLines);
            n.ByeMany = Lines(n.ByeMany, MaxLines);
            n.Chats = Lines(n.Chats, MaxLines);
            if (n.Way is not (1 or 2))
                Convert16(v, n);
            n.Stay = Num(n.Stay, 0, 240);
            n.Again = Num(n.Again, 0, 1440);
            n.Quiet = Num(n.Quiet, 0, 3600);
            n.Linger = Num(n.Linger, 0, 60);
            if (n.Look is { } l && !Valid(l))
                n.Look = null;
        }

        return v;
    }

    private static void Convert16(Venue v, Npc n)
    {
        n.Stay = v.StayMinutes;
        n.Again = v.CooldownMinutes;
        if (n.HasArea)
        {
            n.Way = 2;
            if (n.Chats.Count == 0)
                n.Chats = [.. n.Greet];
        }
        else if (n.Talks)
        {
            n.Way = 1;
            if (v.HasDoor)
                (n.HasArea, n.AreaX, n.AreaY, n.AreaZ, n.AreaSize) = (true, v.DoorX, v.DoorY, v.DoorZ, v.DoorSize);
        }
        else
            n.Way = Jobs.Way(n.Card.Job);
    }

    public static bool Valid(Look l) => l.Customize is { Length: 26 } c && l.Gear is { Length: 10 }
        && c[0] is >= 1 and <= 8 && c[1] <= 1 && c[2] == 1 && c[4] is >= 1 and <= 16 && (c[4] + 1) / 2 == c[0];

    private static Card CleanCard(Card? c)
    {
        c ??= new();
        c.Job = Text(c.Job, 40);
        c.Line = Text(c.Line, 120);
        c.About = Long(c.About);
        c.Facts = Lines(c.Facts, MaxFacts);
        c.Focus = Num(c.Focus, 0, 1);
        if (!IsPicture(c.Picture))
            c.Picture = "";
        return c;
    }

    public static bool IsPicture(string? s) => s is { Length: 32 } && s.All(char.IsAsciiHexDigitLower);
    public static bool IsName(string s) => s.Length is >= 5 and <= 31 && s.Split(' ') is { Length: 2 } w
        && w.All(x => x.Length is >= 2 and <= 15 && char.IsAsciiLetterUpper(x[0])
        && x.All(c => char.IsAsciiLetter(c) || c is '-' or '\''));

    public static string Invite(string? s)
    {
        s = (s ?? "").Trim();
        foreach (var h in new[]
        {
            "https://",
            "http://",
            "www."
        }

        )
            if (s.StartsWith(h, StringComparison.OrdinalIgnoreCase))
                s = s[h.Length..];
        foreach (var h in new[]
        {
            "discord.gg/",
            "discord.com/invite/"
        }
        )
            if (s.StartsWith(h, StringComparison.OrdinalIgnoreCase)
                && s[h.Length..].TrimEnd('/') is { Length: > 1 and < 40 } c
                && c.All(x => char.IsAsciiLetterOrDigit(x) || x == '-'))
                return "https://discord.gg/" + c;
        return "";
    }

    public static string? Link(string? s)
    {
        s = (s ?? "").Trim();
        if (s.Length is 0 or > 200 || s.Any(char.IsWhiteSpace))
            return null;
        if (!s.Contains("://"))
        {
            var h = s.Split('/')[0].Split('.');
            if (h.Length < 2 || h.Any(x => x.Length == 0) || h[^1].Length < 2 || !h[^1].All(char.IsAsciiLetter))
                return null;
            s = "https://" + s;
        }
        return Uri.TryCreate(s, UriKind.Absolute, out var u) && u.Scheme == "https" && u.IsDefaultPort
            && u.UserInfo.Length == 0 && u.HostNameType == UriHostNameType.Dns && u.Host.Contains('.') && u.Host.All(
            c => char.IsAsciiLetterOrDigit(c) || c is '-' or '.') ? u.AbsoluteUri : null;
    }

    private static readonly JsonSerializerOptions raw =
        new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    public static string Plain(Venue v) => JsonSerializer.Serialize(v, raw);

    public static string Address(string? s) =>
        Link(s) is { } l && new Uri(l) is { Query.Length: 0, Fragment.Length: 0 } u ? u.GetLeftPart(UriPartial.Path)
        .TrimEnd('/') : "";

    public static string Long(string? s)
    {
        var b = new StringBuilder();
        foreach (var c in (s ?? "").Replace("\r", ""))
            if ((c == '\n' || !char.IsControl(c)) && b.Length < MaxAbout)
                b.Append(c);
        return b.ToString();
    }

    public static (int W, int H)? Jpeg(byte[]? b)
    {
        if (b is not { Length: > 100 and <= 400_000 } || b[0] != 0xFF || b[1] != 0xD8)
            return null;
        for (var i = 2; i + 9 < b.Length;)
        {
            if (b[i] != 0xFF)
                return null;
            var m = b[i + 1];
            if (m == 0xFF)
            {
                i++;
                continue;
            }

            if (m is >= 0xC0 and <= 0xCF and not (0xC4 or 0xC8 or 0xCC))
            {
                int h = b[i + 5] << 8 | b[i + 6], w = b[i + 7] << 8 | b[i + 8];
                return w is > 0 and <= 1024 && h is > 0 and <= 1024 ? (w, h) : null;
            }

            i += 2 + (b[i + 2] << 8 | b[i + 3]);
        }
        return null;
    }

    public static bool SameOutfit(Look a, Look b) => Valid(a) && Valid(b) && a.Customize[0] == b.Customize[0]
        && a.Customize[1] == b.Customize[1] && a.Customize[4] == b.Customize[4]
        && Enumerable.Range(0, 5).All(i => (a.Gear[i] & 0xFFFFFF) == (b.Gear[i] & 0xFFFFFF));

    public static string Identity(string name, ICollection<string> taken)
    {
        var w = name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(Word).Where(x => x.Length >= 2)
            .ToList();
        var first = w.Count > 0 ? w[0] : "Venue";
        var last = w.Count > 1 ? w[1] : "Npc";
        var r = $"{first} {last}";
        for (var c = 'a'; taken.Contains(r) && c <= 'z'; c++)
            r = $"{first} {last}{c}";
        return r;
    }

    private static string Word(string s)
    {
        s = new string (s.Where(char.IsAsciiLetter).Take(14).ToArray()).ToLowerInvariant();
        return s.Length == 0 ? "" : char.ToUpperInvariant(s[0]) + s[1..];
    }

    private static float Num(float f, float a, float b) => float.IsFinite(f) ? Math.Clamp(f, a, b)
        : Math.Clamp(0, a, b);
    private static List<string> Lines(List<string>? l, int max) => (l ?? []).Take(max).Select(s => Text(s, MaxText))
        .ToList();

    public static string Text(string? s, int max)
    {
        var b = new StringBuilder();
        foreach (var c in s ?? "")
            if (!char.IsControl(c) && b.Length < max)
                b.Append(c);
        return b.ToString();
    }
}

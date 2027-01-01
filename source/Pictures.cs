using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Security.Cryptography;
using System.Threading.Tasks;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Textures.TextureWraps;

namespace VenueNpcs;

public static class Pictures
{
    private static readonly Guid JpegFile = new("19e4a5aa-5662-4fc5-a0c0-1758028e1057");
    public const int Card = 720, Wall = 1024, Dish = 360;
    private static string Dir => Path.Combine(Plugin.Pi.ConfigDirectory.FullName, "pictures");

    private static string At(string name) => Path.Combine(Dir, name + ".jpg");

    public static string Keep(byte[] jpeg)
    {
        var name = Convert.ToHexStringLower(SHA256.HashData(jpeg))[..32];
        Directory.CreateDirectory(Dir);
        if (!File.Exists(At(name)))
            File.WriteAllBytes(At(name), jpeg);
        return name;
    }

    public static IDalamudTextureWrap? Get(string name) => Share.IsPicture(name) && File.Exists(At(name))
        ? Plugin.Textures.GetFromFile(At(name)).GetWrapOrDefault() : null;

    public static async Task<string> Add(string file, int side = Card)
    {
        if (new FileInfo(file).Length > 60_000_000)
            throw new InvalidDataException("That picture is too large.");
        var wrap = await Plugin.Textures.CreateFromImageAsync(await File.ReadAllBytesAsync(file));
        try
        {
            var goal = Math.Min(1f, side / (float)Math.Max(wrap.Width, wrap.Height));
            Vector2 end = new(MathF.Max(1, MathF.Round(wrap.Width * goal)),
                MathF.Max(1, MathF.Round(wrap.Height * goal)));
            for (var last = false; !last;)
            {
                last = wrap.Width <= end.X * 2;
                var to = last ? end : new Vector2(wrap.Width / 2, wrap.Height / 2);
                var next = await Plugin.Textures.CreateFromExistingTextureAsync(
                    wrap, new TextureModificationArgs { NewWidth = (int)to.X, NewHeight = (int)to.Y,
                    MakeOpaque = true, DxgiFormat = 87 }, true);
                wrap.Dispose();
                wrap = next;
            }

            foreach (var q in new[]
            {
                .88f,
                .7f,
                .5f
            }

            )
            {
                using var ms = new MemoryStream();
                await Plugin.Readback.SaveToStreamAsync(
                    wrap, JpegFile, ms, new Dictionary<string, object> { ["ImageQuality"] = q }, true, true);
                var b = ms.ToArray();
                if (b.Length <= (side == Wall ? 390_000 : side == Dish ? 70_000 : 200_000) && Share.Jpeg(b) != null)
                    return Keep(b);
            }
            throw new InvalidDataException("That picture could not be made small enough.");
        }
        finally
        {
            wrap.Dispose();
        }
    }

    public static string Pack(Venue v, string secret)
    {
        try
        {
            v.Pictures = v.Cards.Select(c => c.Picture).Append(v.Look.Picture).Concat(v.Menu.Select(m => m.Picture))
                .Where(n => Share.IsPicture(n) && File.Exists(At(n))).Distinct()
                .ToDictionary(n => n, n => File.ReadAllBytes(At(n)));
            return Share.PackSigned(v, secret);
        }
        finally
        {
            v.Pictures = null;
        }
    }

    public static void Unload(Venue v)
    {
        var names = new Dictionary<string, string>();
        foreach (var (n, b) in (v.Pictures ?? []).Take(Share.MaxNpcs + Share.MaxPeople + Share.MaxDishes + 1))
            if (Share.Jpeg(b) != null)
                names[n] = Keep(b);
        v.Pictures = null;
        string Mine(string n) => names.GetValueOrDefault(n) ?? (Share.IsPicture(n) && File.Exists(At(n)) ? n : "");
        foreach (var c in v.Cards)
            c.Picture = Mine(c.Picture);
        foreach (var m in v.Menu)
            m.Picture = Mine(m.Picture);
        v.Look.Picture = Mine(v.Look.Picture);
    }
}

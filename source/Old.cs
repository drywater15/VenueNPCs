using System;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;

namespace VenueNpcs;

public static class Old
{
    public static Settings? Settings()
    {
        try
        {
            var root = Plugin.Pi.ConfigFile.DirectoryName!;
            var name = Plugin.Admin ? "VenueNpcs" : "VenueTablet";
            var file = Path.Combine(root, name + ".json");
            if (!File.Exists(file))
                return null;
            var s = Read(File.ReadAllText(file));
            var from = Path.Combine(root, name, "pictures");
            var to = Path.Combine(Plugin.Pi.ConfigDirectory.FullName, "pictures");
            if (Directory.Exists(from))
            {
                Directory.CreateDirectory(to);
                foreach (var f in Directory.GetFiles(from, "*.jpg"))
                {
                    var t = Path.Combine(to, Path.GetFileName(f));
                    if (!File.Exists(t))
                        File.Copy(f, t);
                }
            }
            Plugin.Pi.SavePluginConfig(s);
            return s;
        }
        catch (Exception e)
        {
            Plugin.Log.Warning(e, "The settings from the old version could not be taken over");
            return null;
        }
    }

    public static Settings Read(string json)
    {
        var o = JsonNode.Parse(json)!.AsObject();
        var s = new Settings();
        var list = o["Venues"] is JsonObject w ? w["$values"] as JsonArray : o["Venues"] as JsonArray;
        if (list != null)
            s.Venues = list.Select(x => x?.GetValue<string>() ?? "").Where(x => x.Length > 0).ToList();
        if (o["On"] is { } on)
            s.On = on.GetValue<bool>();
        if (o["Size"] is { } z)
            s.Size = z.GetValue<float>();
        if (o["Mine"] is JsonObject m)
            foreach (var (k, v) in m)
                if (Guid.TryParse(v?.ToString(), out var g))
                    s.Mine[k] = g;
        return s;
    }
}

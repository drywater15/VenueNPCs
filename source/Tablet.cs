using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text;

namespace VenueNpcs;

public static class Site
{
    public const string Repo = "https://github.com/drywater15/VenueNPCs";
    public const string List = "https://raw.githubusercontent.com/drywater15/VenueNPCs/main/repo.json";
    public const string Script = Repo + "/blob/main/server/src/index.js";
    public const string Deploy = "https://deploy.workers.cloudflare.com/?url=" + Repo + "/tree/main/server";
}

public static class Tablet
{
    public const string VenueFile = "my.venue";
    private static readonly string[] Parts = ["VenueGuest.dll", "VenueGuest.json", "VenueGuest.deps.json"];

    public static void Export(Venue v, string path, string secret)
    {
        var tmp = path + ".part";
        using (var zip = new ZipArchive(File.Create(tmp), ZipArchiveMode.Create))
        {
            foreach (var n in Parts)
            {
                Put(zip, "VenueGuest/" + n, Part(n));
            }

            Put(zip, "VenueGuest/" + VenueFile, Encoding.UTF8.GetBytes(Pictures.Pack(v, secret)));
            Put(zip, "READ ME.txt", Encoding.UTF8.GetBytes(Help(v.Title)));
        }
        File.Move(tmp, path, true);
    }

    public static byte[] Part(string name)
    {
        using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("tablet." + name)
            ?? throw new InvalidOperationException("The guest tablet is missing from this build.");
        using var m = new MemoryStream();
        s.CopyTo(m);
        return m.ToArray();
    }

    private static void Put(ZipArchive z, string name, byte[] b)
    {
        using var s = z.CreateEntry(name, CompressionLevel.Optimal).Open();
        s.Write(b);
    }

    public static string Help(string title) => $"""
        {title} - Venue Guest Tablet

        You need XIVLauncher with Dalamud plugins turned on.

        INSTALL
        1. Unpack this zip to a folder you will keep.
        2. In game, type /xlsettings and open the Experimental tab.
        3. Under Dev Plugin Locations, add the full path to VenueGuest.dll,
           for example C:\Plugins\VenueGuest\VenueGuest.dll, press + and save.
        4. Type /xlplugins, open Dev Tools and turn on Venue Guest Tablet.
        5. Type /vgta to open the tablet. The NPCs appear when you enter the venue.

        LIVE UPDATES
        If the venue has a server, the tablet asks it for news while you are inside
        the venue. The server sees your internet address, like any website, and if you
        write in the chat, others there see your character name. To stop
        that, type /vgta, open Chips and eject the chip.

        UPDATE THE TABLET ITSELF
        The easy way is to install it from the plugin list instead, then it updates
        by itself. Add this under Custom Plugin Repositories in /xlsettings:
        {Site.List}
        Then open Chips on the tablet and insert {VenueFile} from this folder.

        By hand: turn the tablet off in /xlplugins, replace the VenueGuest folder with the
        new one, and turn it on again.

        ALREADY HAVE A TABLET FROM ANOTHER VENUE?
        Do not install a second one. Type /vgta, open Chips and insert the file
        {VenueFile} from this folder. One tablet can hold many venues.
        """.Replace("\r", "").Replace("\n", "\r\n");
}

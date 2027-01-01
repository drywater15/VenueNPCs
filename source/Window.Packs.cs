using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using static VenueNpcs.Skin;

namespace VenueNpcs;

public sealed partial class Window
{
    private void Sending(Npc n)
    {
        Head("Send the mods to guests", Green);
        if (p.Here is not { } v || !p.Mine(v))
            return;
        if (v.Server.Length == 0 || p.Live.Checked && p.Live.Version < Packs.NeedsServer)
        {
            Note(v.Server.Length == 0 ? "With your own server, guests can see this NPC's mods without being synced with anybody." : "Your server needs an update before it can store mods.", Grey);
            if (Button("Go to Server", Violet, "\uf233"))
            {
                app = App.Share;
                page = 1;
            }
            return;
        }
        Note("The tablet stores the mod files this NPC wears on your server. Guests see them after one download, and nobody has to wear the outfit or be online.", Grey);
        var (busy, wait) = (p.Packs.Busy || p.Mods.Collecting, p.Packs.Waiting);
        if (n.Pack is { } k && wait?.Npc != n.Id)
        {
            Note($"Stored: {k.Files.Count} files, {Packs.Mb(k.Size)}.", Green);
            if (k.Look != Packs.LookOf(n))
                Note("The look or the animations changed since then, or it was saved with an older version. Save the mods again.", Gold);
        }
        if (wait != null && wait.Npc == n.Id && !busy)
        {
            var (after, limit) = (Packs.Used(v, n, wait.Pack), (long)p.Cfg.ModLimit << 20);
            Note($"Ready: {wait.Pack.Files.Count} files, {Packs.Mb(wait.Pack.Size)}. To upload: {(wait.Upload == 0 ? "nothing, your server has them all" : Packs.Mb(wait.Upload))}.{(wait.Skipped > 0 ? $" {wait.Skipped} could not be used." : "")}", White);
            var moves = Mods.Files(n);
            var has = wait.Pack.Files.SelectMany(f => f.G).Concat(wait.Pack.Swaps.Keys).Any(moves.Contains);
            Note(has ? "Its modded animations are included."
                : "No modded animation found for its pose or gestures. If it should have one, do not upload yet.", has ? Green : Gold);
            var fits = after <= limit;
            if (!fits)
                Note($"That would take {Packs.Mb(after)} on your server, more than your limit of {Packs.Mb(limit)}. Raise it below, or use smaller mods.", Red);
            Note("Guests will download these files. Only send mods whose creators are fine with that.", Gold);
            if (Button("Upload", Green, "\uf0ee", 0, false, fits))
                p.Packs.Upload(v, p.Cfg.Keys[v.Owner]);
            ImGui.SameLine();
            if (Button("Cancel", Grey))
                p.Packs.Cancel();
        }
        else
        {
            if (Button(busy ? "Working" : n.Pack == null ? "Save mods for this NPC" : "Save the mods again", Green, "\uf553", 0, false, !busy && wait == null))
                p.Do(() => p.Mods.Collect(n));
            Tip("Dress the NPC first, so it looks right on your own screen.");
            if (n.Pack != null && !busy)
            {
                ImGui.SameLine();
                if (Button("Remove", Red, "\uf2ed"))
                {
                    n.Pack = null;
                    p.Packs.AsGuest.Remove(n.Id);
                    p.Reload(n);
                    p.Changed();
                }
            }
        }

        if (busy && p.Packs.Busy)
            Meter(p.Packs.Progress);
        if (p.Packs.Message.Length > 0)
            Note(p.Packs.Message, p.Packs.Good ? White : Red);
        if (n.Pack != null)
        {
            if (p.Unpublished && !busy && Button(p.Live.Busy ? "Working" : "Publish now", Green, "\uf0ee", 0, false, !p.Live.Busy))
                p.Do(() => p.Live.Publish(v, p.Cfg.Keys[v.Owner]));
            var test = p.Packs.AsGuest.Contains(n.Id);
            if (Switch("Show me what guests see", ref test, Cyan))
            {
                if (!test)
                    p.Packs.AsGuest.Remove(n.Id);
                else
                    p.Packs.AsGuest.Add(n.Id);
                p.Reload(n);
            }

            Tip("Downloads the files from your server and puts them on, just like on a guest's PC.");
        }
        var used = Packs.Used(v);
        var mb = p.Cfg.ModLimit;
        ImGui.SetNextItemWidth(300 * S);
        if (ImGui.SliderInt("Limit for all NPCs", ref mb, 100, 10240, mb >= 1024 ? $"{mb / 1024.0:0.0} GB" : "%d MB", ImGuiSliderFlags.Logarithmic | ImGuiSliderFlags.AlwaysClamp))
        {
            p.Cfg.ModLimit = Math.Clamp(mb, 100, 10240);
            p.Changed();
        }

        Note($"This venue uses {Packs.Mb(used)}. Cloudflare's free plan has room for about 1 GB per server, more needs a paid plan.", p.Cfg.ModLimit > 1000 ? Gold : Grey);
    }

    private static void Meter(double part)
    {
        var a = ImGui.GetCursorScreenPos();
        var b = a + new Vector2(300, 12) * S;
        var d = ImGui.GetWindowDrawList();
        d.AddRectFilled(a, b, Tone(0x0A0812));
        Hazard(d, a, new(a.X + (b.X - a.X) * (float)Math.Clamp(part, 0, 1), b.Y), A(Green, .9f));
        d.AddRect(a, b, A(Green, .6f), 0, ImDrawFlags.None, S);
        ImGui.Dummy(b - a);
    }

    private bool ModCard(ImDrawListPtr d, Vector2 c, Venue v)
    {
        if (Plugin.Admin)
            return false;
        if (p.Packs.Asks(v) is > 0 and var size)
        {
            Plain(d, c + new Vector2(16, 40) * S, White, $"Its NPCs come with {Packs.Mb(size)} of mods.", .95f);
            ImGui.SetCursorScreenPos(c + new Vector2(16, 67) * S);
            if (Button("Download", Green, "\uf019"))
                p.Do(() => p.Packs.Decide(v, true));
            Tip("From the venue's own server. They are only used for these NPCs and need Penumbra.");
            ImGui.SameLine();
            if (Button("No thanks", Grey))
                p.Do(() => p.Packs.Decide(v, false));
            Tip("You can change your mind under Chips.");
            return true;
        }
        if (p.Packs.Busy)
            Stat(d, c + new Vector2(204, 46) * S, $"{p.Packs.Progress * 100:0}%", "MODS", Gold);
        return false;
    }

    private long kept;
    private double keptAt;
    private void ModSettings()
    {
        if (Plugin.Admin)
            return;
        if (p.Now > keptAt)
            (kept, keptAt) = (p.Packs.Kept(), p.Now + 5);
        var v = p.Here is { } h && h.Npcs.Any(n => n.Pack != null || n.ModsFrom.Length > 0) ? h : null;
        if (v == null && kept == 0)
            return;
        Head("Mods for NPCs", Cyan);
        if (v != null)
        {
            var files = v.Npcs.Any(n => n.Pack != null);
            var on = files ? p.Cfg.Packs.GetValueOrDefault(v.Owner) : !p.Packs.Off(v);
            if (Switch("Show the mods of this venue's NPCs", ref on, Green))
                p.Do(() => p.Packs.Decide(v, on));
            Note("Off means no mods on them at all: no outfits, dances or other animations, and nothing from your sync either.", Grey);
            if (files)
                Note($"{Packs.Mb(Packs.Used(v))} from the venue's own server, only used for its NPCs. You need Penumbra.", Grey);
        }

        if (p.Packs.Busy)
            Meter(p.Packs.Progress);
        if (p.Packs.Message.Length > 0)
            Note(p.Packs.Message, p.Packs.Good ? White : Red);
        if (kept > 0)
        {
            if (Button($"Delete downloaded mods ({Packs.Mb(kept)})", Red, "\uf2ed", 0, false, !p.Packs.Busy && ImGui.GetIO().KeyCtrl))
                p.Do(() =>
                {
                    p.Cfg.Packs.Clear();
                    foreach (var n in p.Here?.Npcs ?? [])
                        p.Reload(n);
                    p.Do(() => p.Packs.Sweep(true));
                    keptAt = 0;
                    p.Changed();
                });
            Tip("Hold Ctrl. Every venue asks you again after that.");
        }
    }
}

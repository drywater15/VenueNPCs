using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.Json;
using Dalamud.Bindings.ImGui;
using static VenueNpcs.Skin;

namespace VenueNpcs;

public sealed partial class Window
{
    private Live.Rules? draft, draftOf;
    private string hide = "", stop = "", attempt = "";
    private bool edited;
    private string draftAt = "";

    private void Filter(Venue? own)
    {
        if (own == null)
        {
            Note("Stand inside a venue you set up.", Grey);
            return;
        }

        if (!p.Live.Boss || p.Live.Mod is not { } now)
        {
            Note(own.Server.Length == 0 ? "The chat needs a server first."
                : p.Live.Boss || p.Live.State == Live.Link.On
                ? "Your server is from an older version and cannot filter yet. Update it on the Server page."
                : "Waiting for your server to answer.", Gold);
            if (Button("Go to Server", Violet, "\uf02d"))
                page = 1;
            return;
        }
        if (draft == null || draftAt != own.Place || !edited && draftOf != now)
        {
            Reset(now);
            draftAt = own.Place;
        }

        var r = draft!;
        void Did()
        {
            edited = true;
            Letters.Need(hide + stop);
        }

        Head("Words", Pink);
        Note("One word or phrase per row. bad finds just that word, bad* also finds words that start with it, and *bad* finds it anywhere. Tricks like b4d, b.a.d or baaad are caught too.", Grey);
        var w = (ImGui.GetContentRegionAvail().X - 14 * S) / 2;
        var box = new Vector2(w, ImGui.GetTextLineHeight() * 6 + 14 * S);
        ImGui.BeginGroup();
        ImGui.TextColored(V(White), "Hide with ***");
        if (ImGui.InputTextMultiline("##hide", ref hide, 12000, box))
            Did();
        ImGui.EndGroup();
        ImGui.SameLine(0, 14 * S);
        ImGui.BeginGroup();
        ImGui.TextColored(V(White), "Do not send the message at all");
        if (ImGui.InputTextMultiline("##stop", ref stop, 12000, box))
            Did();
        ImGui.EndGroup();

        Head("Filters", Cyan);
        var (links, caps, repeat, shut) = (r.Links, r.Caps, r.Repeat, r.Shut);
        var x0 = ImGui.GetCursorPosX();
        if (Switch("Block links", ref links, Cyan))
        {
            r.Links = links;
            Did();
        }

        ImGui.SameLine(x0 + w + 14 * S);
        if (Switch("Calm down ALL CAPS", ref caps, Cyan))
        {
            r.Caps = caps;
            Did();
        }
        if (Switch("Block the same message twice", ref repeat, Cyan))
        {
            r.Repeat = repeat;
            Did();
        }

        ImGui.SameLine(x0 + w + 14 * S);
        if (Switch("Only staff can write", ref shut, Gold))
        {
            r.Shut = shut;
            Did();
        }
        var slow = r.Slow;
        ImGui.SetNextItemWidth(w * .55f);
        if (ImGui.SliderInt("Slow mode", ref slow, 0, 120, slow == 0 ? "off" : "%d seconds"))
        {
            r.Slow = Math.Clamp(slow, 0, 600);
            Did();
        }

        ImGui.SameLine(x0 + w + 14 * S);
        var strikes = r.Strikes;
        ImGui.SetNextItemWidth(w * .55f);
        if (ImGui.SliderInt("Mute after", ref strikes, 0, 10, strikes == 0 ? "never" : "%d blocked"))
        {
            r.Strikes = Math.Clamp(strikes, 0, 20);
            Did();
        }

        ImGui.Dummy(new(0, 2 * S));
        if (Button(edited ? "Save" : "Saved", Green, "\uf0c7", 0, false, edited))
        {
            p.Live.Save(Lists(r));
            edited = false;
        }
        if (edited)
        {
            ImGui.SameLine();
            if (Button("Undo", Grey, "\uf2ea"))
                Reset(now);
            ImGui.SameLine();
            ImGui.AlignTextToFramePadding();
            ImGui.TextColored(V(Gold), "Not saved yet");
        }
        Head("Try it", Violet);
        ImGui.SetNextItemWidth(ImGui.GetContentRegionAvail().X - 90 * S);
        var enter = ImGui.InputTextWithHint("##attempt", "Write a message to see what your filter does with it", ref attempt, 300,
            ImGuiInputTextFlags.EnterReturnsTrue);
        ImGui.SameLine();
        if ((Button("Try", Violet) || enter) && attempt.Trim().Length > 0)
            p.Live.Try(attempt, Lists(r));
        if (p.Live.Tried.Length > 0)
            Note(p.Live.Tried, White);

        Head("Staff badges", Cyan);
        if (now.Staff.Count == 0)
            Note("None yet. Right click a message in the chat to give that person a badge.", Grey);
        foreach (var m in now.Staff)
        {
            ImGui.PushID(m.Id);
            if (Button("Take away", Red))
                p.Live.Fire(m.Id);
            ImGui.SameLine();
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted(Letters.Show($"{m.Name}@{m.World}"));
            ImGui.SameLine();
            ImGui.TextColored(V(Pink), Letters.Show(m.Label));
            ImGui.PopID();
        }

        Head("Muted until the reset", Gold);
        if (now.Muted.Count == 0)
            Note("Nobody. Right click a message in the chat to mute somebody.", Grey);
        foreach (var m in now.Muted)
        {
            ImGui.PushID(m.Who);
            if (Button("Unmute", Gold))
                p.Live.Unmute(m.Who);
            ImGui.SameLine();
            ImGui.AlignTextToFramePadding();
            ImGui.TextUnformatted(Letters.Show(m.Name));
            ImGui.PopID();
        }

        Note("Your own messages are never filtered. Guests cannot see these lists, and they stay when the chat resets. No filter catches everything, so keep an eye on the chat as well.", Grey);
    }

    private void Reset(Live.Rules from)
    {
        draft = JsonSerializer.Deserialize<Live.Rules>(JsonSerializer.Serialize(from))!;
        draftOf = from;
        hide = string.Join("\n", from.Hide);
        stop = string.Join("\n", from.Stop);
        edited = false;
        Letters.Need(hide + stop);
    }

    private Live.Rules Lists(Live.Rules r)
    {
        static List<string> Rows(string s) =>
            s.Split('\n').Select(x => Share.Text(x, 40).Trim()).Where(x => x.Length > 0).Distinct().Take(300).ToList();
        r.Hide = Rows(hide);
        r.Stop = Rows(stop);
        return r;
    }
}

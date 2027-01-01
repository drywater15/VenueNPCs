using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using static VenueNpcs.Skin;

namespace VenueNpcs;

public sealed partial class Window
{
    private static void Ring(Vector3 at, float size, uint col)
    {
        var d = ImGui.GetBackgroundDrawList();
        Vector2? last = null;
        for (var i = 0; i <= 48; i++)
        {
            var a = i / 48f * MathF.Tau;
            var ok = Plugin.Gui.WorldToScreen(
                at + new Vector3(MathF.Cos(a) * size, 0.03f, MathF.Sin(a) * size), out var s);
            if (ok && last is { } l)
            {
                d.AddLine(l, s, A(col, .3f), 8);
                d.AddLine(l, s, col, 2.5f);
            }
            last = ok ? s : null;
        }
    }
}

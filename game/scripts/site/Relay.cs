using System.Collections.Generic;
using Godot;

namespace Hexcom.Game.SiteParts;

/// <summary>
/// The relay itself, the reason there is a station here at all: a lattice mast over the generator house with drums and whips on it, a caged ladder up one face and
/// its feeders tied down another.
/// </summary>
/// <remarks>It is all above head height and thin enough to look through, so it hides nobody, and it stands on the footprint the rules give the dish.</remarks>
internal sealed partial class Relay : Node3D
{
    private const float Tip = 14.6f;

    public Relay(Paints paints, float foot)
    {
        Name = "relay";
        var k = new Kit();
        var steel = Paints.Galvanised;
        // Three legs drawn together, in sections of a metre, each braced one way and the next the other.
        Vector3 Leg(int i, float y)
        {
            float r = Mathf.Lerp(0.46f, 0.20f, Mathf.Clamp((y - foot) / (Tip - 1.5f - foot), 0, 1)), a = Mathf.Tau * i / 3 + 0.3f;
            return new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
        }
        const float bay = 0.80f;
        var bays = (int)((Tip - 1.5f - foot) / bay);
        for (var b = 0; b < bays; b++)
        {
            float y0 = foot + b * bay, y1 = y0 + bay;
            for (var i = 0; i < 3; i++)
            {
                k.Bar(Leg(i, y0), Leg(i, y1), 0.032f, steel, 7, false);
                k.Bar(Leg(i, y1), Leg((i + 1) % 3, y1), 0.013f, steel, 5, false);
                var (lo, hi) = b % 2 == 0 ? (i, (i + 1) % 3) : ((i + 1) % 3, i);
                k.Bar(Leg(lo, y0), Leg(hi, y1), 0.011f, steel, 5, false);
                if (b % 4 == 3) k.Drum(Leg(i, y1) - Vector3.Up * 0.02f, 0.06f, 0.04f, steel.Darker(0.9f), 8, 0.004f);
            }
        }
        var top = foot + bays * bay;
        k.Drum(new Vector3(0, top, 0), 0.24f, 0.03f, steel, 10, 0.004f);
        k.Bar(new Vector3(0, top, 0), new Vector3(0, Tip, 0), 0.026f, steel, 8);
        k.Drum(new Vector3(0, Tip, 0), 0.07f, 0.16f, Paints.RedBlink with { Glow = 4f }, 10, 0.02f);
        foreach (var (y, a, len) in new[] { (top - 0.4f, 0.8f, 2.2f), (top - 0.4f, 3.9f, 1.7f), (9.4f, 2.4f, 2.0f) })
        {
            var arm = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            k.Bar(new Vector3(0, y, 0), arm * 0.75f + Vector3.Up * y, 0.014f, steel, 5);
            k.Bar(arm * 0.75f + Vector3.Up * (y - 0.15f), arm * 0.75f + Vector3.Up * (y + len), 0.013f, Paints.Bone, 6);
        }
        // Drums, their covers streaked, each looking at another station below some horizon.
        foreach (var (y, turn, r) in new[] { (11.6f, 25f, 0.60f), (10.0f, 205f, 0.45f), (8.4f, 118f, 0.60f), (7.2f, -40f, 0.30f) })
        {
            k.Push(new Vector3(0, y, 0), turn);
            k.Bar(new Vector3(0, 0, 0.15f), new Vector3(0, 0, 0.55f), 0.035f, steel, 7);
            k.Push(new Transform3D(new Basis(Vector3.Right, Vector3.Back, Vector3.Down), new Vector3(0, 0, 0.45f)));
            k.Lathe(new Vector2[] { new(0.08f, 0), new(r * 0.7f, 0.05f), new(r, 0.16f), new(r, 0.42f), new(r * 0.97f, 0.44f), new(r * 0.5f, 0.47f), new(0, 0.48f) }, Paints.Bone.Darker(0.98f), 24);
            k.Pop();
            k.Decal(Marks.Runs, new Vector3(0, -r * 0.1f, 0.90f), Vector3.Back, Vector3.Up, r * 1.3f, r * 1.3f, new Color(1, 1, 1, 0.6f), 0, 0.035f);
            k.Pop();
        }
        // The ladder up one side and the feeders down another.
        for (var s = -1; s <= 1; s += 2) k.Bar(new Vector3(s * 0.17f, foot, 0.50f), new Vector3(s * 0.15f, top, 0.26f), 0.012f, steel, 5);
        for (var y = foot + 0.3f; y < top; y += 0.3f) { var z = Mathf.Lerp(0.50f, 0.26f, (y - foot) / (top - foot)); k.Bar(new Vector3(-0.16f, y, z), new Vector3(0.16f, y, z), 0.007f, steel, 4, false); }
        for (var i = 0; i < 4; i++) k.Pipe(new List<Vector3> { new(-0.05f + 0.035f * i, foot - 0.05f, -0.24f), new(-0.05f + 0.035f * i, foot + 1.0f, -0.20f), new(-0.05f + 0.035f * i, 11.4f - i * 1.4f, -0.10f) }, 0.014f, Paints.Rubber, 0.1f, 5);
        AddChild(k.Node("relay_mast", paints.Outside, paints.Decals, SiteView.OutdoorLayer)!);
    }
}

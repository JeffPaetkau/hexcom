using System.Collections.Generic;
using Godot;

namespace Hexcom.Game.SiteParts;

/// <summary>
/// The relay itself, the reason there is a station here at all. The foot of it is the old lattice, as it has stood for sixty years; on that somebody has set a
/// slim pole with three flat faces round its head, which look every way at once and turn towards nothing.
/// </summary>
/// <remarks>It is all above head height and stands on the footprint the rules give the dish, so nobody hides behind it; it is the camera it can stand before.</remarks>
internal sealed partial class Relay : Node3D
{
    public const float Tip = 14.2f, Across = 1.7f;
    private const float Lattice = 7.8f;

    public MeshInstance3D Mast { get; }

    /// <summary>What hangs on it, and is not drawn while the mast is seen through: it would hang in the air.</summary>
    public Node3D? Sock { get; set; }

    public Relay(Paints paints, float foot)
    {
        Name = "relay";
        var k = new Kit();
        var steel = Paints.Galvanised;
        // Three legs drawn together, in bays, each braced one way and the next the other.
        Vector3 Leg(int i, float y)
        {
            float r = Mathf.Lerp(0.48f, 0.27f, Mathf.Clamp((y - foot) / (Lattice - foot), 0, 1)), a = Mathf.Tau * i / 3 + 0.3f;
            return new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
        }
        const float bay = 0.80f;
        var bays = (int)((Lattice - foot) / bay);
        for (var b = 0; b < bays; b++)
        {
            float y0 = foot + b * bay, y1 = y0 + bay;
            for (var i = 0; i < 3; i++)
            {
                k.Bar(Leg(i, y0), Leg(i, y1), 0.034f, steel, 7, false);
                k.Bar(Leg(i, y1), Leg((i + 1) % 3, y1), 0.013f, steel, 5, false);
                var (lo, hi) = b % 2 == 0 ? (i, (i + 1) % 3) : ((i + 1) % 3, i);
                k.Bar(Leg(lo, y0), Leg(hi, y1), 0.011f, steel, 5, false);
            }
        }
        var top = foot + bays * bay;
        var shell = Paints.Bone.Darker(0.94f);
        var joint = new Finish(Stuff.Dark, new Color(0.215f, 0.217f, 0.217f), 0.7f);

        // The new part: a collar bolted over the old legs, and the pole.
        k.Lathe(new Vector2[] { new(0.36f, -0.06f), new(0.37f, 0.02f), new(0.34f, 0.10f), new(0.22f, 0.42f), new(0.19f, 0.60f) }, Paints.Slate, 22, new Vector3(0, top, 0));
        k.Lathe(new Vector2[] { new(0.175f, 0.55f), new(0.150f, 2.2f), new(0.125f, Tip - top - 0.5f), new(0.09f, Tip - top - 0.36f), new(0, Tip - top - 0.33f) }, shell, 20, new Vector3(0, top, 0));
        foreach (var y in new[] { 1.45f, 2.55f }) k.Lathe(new Vector2[] { new(0.165f - 0.012f * y, y), new(0.178f - 0.012f * y, y + 0.01f), new(0.178f - 0.012f * y, y + 0.05f), new(0.163f - 0.012f * y, y + 0.06f) }, joint, 20, new Vector3(0, top, 0));

        // A face: a flat slab the height of a man and more, dark round its rim, its own cooling behind it.
        void Face(float y, float turn, float wide, float tall, float off, float nod)
        {
            k.Push(new Vector3(0, y, 0), turn);
            foreach (var h in new[] { -tall * 0.30f, tall * 0.30f }) k.Box(new Vector3(0, h, off * 0.5f), new Vector3(0.07f, 0.06f, off), steel, 0.008f);
            k.Push(new Transform3D(new Basis(Vector3.Right, nod), new Vector3(0, 0, off)));
            k.Box(Vector3.Zero, new Vector3(wide, tall, 0.10f), joint, 0.02f);
            k.Box(new Vector3(0, 0, 0.055f), new Vector3(wide - 0.05f, tall - 0.05f, 0.05f), shell, 0.02f);
            k.Box(new Vector3(0, -tall * 0.17f, 0.081f), new Vector3(wide - 0.05f, 0.010f, 0.003f), joint, 0);
            k.Box(new Vector3(0, tall * 0.17f, 0.081f), new Vector3(wide - 0.05f, 0.010f, 0.003f), joint, 0);
            for (var i = 0; i < 5; i++) k.Box(new Vector3((i - 2) * wide * 0.17f, 0, -0.075f), new Vector3(0.02f, tall * 0.86f, 0.06f), Paints.Slate.Darker(0.8f), 0);
            k.Decal(Marks.Runs, new Vector3(0, tall * 0.1f, 0.081f), Vector3.Back, Vector3.Up, wide * 0.9f, tall * 0.8f, new Color(1, 1, 1, 0.55f), 0, 0.006f);
            k.Pop();
            k.Pop();
        }
        for (var i = 0; i < 3; i++) Face(12.0f, 25 + i * 120, 0.66f, 2.30f, 0.34f, 0.05f);
        foreach (var turn in new[] { 80f, 215f }) Face(9.75f, turn, 0.42f, 0.80f, 0.36f, 0.09f);
        k.Lathe(new Vector2[] { new(0.10f, 0), new(0.10f, 0.05f), new(0.07f, 0.14f), new(0, 0.17f) }, Paints.RedBlink with { Glow = 4f }, 12, new Vector3(0, Tip - 0.36f, 0));
        k.Bar(new Vector3(0.09f, Tip - 0.55f, 0), new Vector3(0.09f, Tip + 0.65f, 0), 0.008f, steel, 5);

        // One drum of the old set was left, looking at another station that may still be there.
        k.Push(new Vector3(0, 6.5f, 0), 205f);
        k.Bar(new Vector3(0, 0, 0.15f), new Vector3(0, 0, 0.55f), 0.035f, steel, 7);
        k.Push(new Transform3D(new Basis(Vector3.Right, Vector3.Back, Vector3.Down), new Vector3(0, 0, 0.45f)));
        k.Lathe(new Vector2[] { new(0.08f, 0), new(0.34f, 0.05f), new(0.48f, 0.16f), new(0.48f, 0.42f), new(0.465f, 0.44f), new(0.24f, 0.47f), new(0, 0.48f) }, shell, 24);
        k.Pop();
        k.Pop();

        // The ladder up one side and the feeders down another.
        for (var s = -1; s <= 1; s += 2) k.Bar(new Vector3(s * 0.17f, foot, 0.50f), new Vector3(s * 0.15f, top, 0.32f), 0.012f, steel, 5);
        for (var y = foot + 0.3f; y < top; y += 0.3f) { var z = Mathf.Lerp(0.50f, 0.32f, (y - foot) / (top - foot)); k.Bar(new Vector3(-0.16f, y, z), new Vector3(0.16f, y, z), 0.007f, steel, 4, false); }
        for (var i = 0; i < 4; i++) k.Pipe(new List<Vector3> { new(-0.05f + 0.035f * i, foot - 0.05f, -0.26f), new(-0.05f + 0.035f * i, foot + 1.0f, -0.22f), new(-0.05f + 0.035f * i, top + 0.1f, -0.16f) }, 0.014f, Paints.Rubber, 0.1f, 5);
        AddChild(Mast = k.Node("relay_mast", paints.Outside, paints.Decals, SiteView.OutdoorLayer)!);
    }
}

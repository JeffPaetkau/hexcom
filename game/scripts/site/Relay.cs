using System.Collections.Generic;
using Godot;

namespace Hexcom.Game.SiteParts;

/// <summary>
/// The relay itself, the reason there is a station here at all: a spire over the generator house with three rings hanging round it on nothing,
/// turning slowly, and a thread of light going up from the tip. The one thing on the site that no desert of today could have.
/// </summary>
/// <remarks>
/// It is all above head height and thin, so it hides nobody, and it stands on the footprint the rules give the dish. Without power the rings
/// sag onto the spire and stop: the whole yard can see that the lights are not the only thing that went out.
/// </remarks>
internal sealed partial class Relay : Node3D
{
    private const float Tip = 14.6f;

    private readonly List<(Node3D Ring, float Height, float Tilt, float Speed)> _rings = new();
    private readonly MeshInstance3D _thread;
    private float _turned, _power = 1;

    public Relay(Paints paints, float foot)
    {
        Name = "relay";
        var k = new Kit();
        // Eight-sided, drawn in at two joints, dark at the waist and pale above.
        k.Lathe(new Vector2[] { new(0.46f, foot - 0.05f), new(0.34f, foot + 0.5f), new(0.30f, 5.2f) }, Paints.Bone, 8);
        k.Lathe(new Vector2[] { new(0.36f, 5.15f), new(0.40f, 5.25f), new(0.40f, 5.55f), new(0.30f, 5.70f) }, Paints.Slate, 8);
        k.Lathe(new Vector2[] { new(0.24f, 5.6f), new(0.19f, 9.3f) }, Paints.Bone, 8);
        k.Lathe(new Vector2[] { new(0.25f, 9.25f), new(0.28f, 9.35f), new(0.28f, 9.60f), new(0.20f, 9.72f) }, Paints.Slate, 8);
        k.Lathe(new Vector2[] { new(0.14f, 9.6f), new(0.05f, Tip) }, Paints.Bone, 8);
        // Three seams of light up its length, and a warning lamp for whatever flies.
        for (var i = 0; i < 3; i++)
        {
            k.Push(Vector3.Zero, 120 * i);
            k.Box(new Vector3(0, 3.7f, 0.315f), new Vector3(0.05f, 2.4f, 0.05f), Paints.CyanStrip, 0);
            k.Box(new Vector3(0, 7.45f, 0.205f), new Vector3(0.04f, 3.0f, 0.04f), Paints.CyanStrip, 0);
            k.Pop();
        }
        k.Drum(new Vector3(0, Tip - 0.02f, 0), 0.09f, 0.18f, Paints.RedBlink, 8);
        AddChild(k.Node("relay_spire", paints.Outside, paints.Decals, SiteView.OutdoorLayer)!);

        foreach (var (r, y, tilt, speed) in new[] { (3.1f, 7.0f, 0.10f, 0.16f), (2.25f, 9.6f, -0.16f, -0.24f), (1.45f, 11.9f, 0.22f, 0.38f) })
        {
            var ring = new Kit();
            // A blade on edge, lit along the inside; broken in three so that its turning can be seen.
            for (var part = 0; part < 3; part++) Arc(ring, r, part * 120 + 8, 104);
            var node = new Node3D { Name = $"relay_ring_{_rings.Count + 1}" };
            node.AddChild(ring.Node("blade", paints.Outside, paints.Decals, SiteView.OutdoorLayer)!);
            AddChild(node);
            _rings.Add((node, y, tilt, speed));
        }

        _thread = new MeshInstance3D
        {
            Name = "relay_thread", Position = new Vector3(0, Tip + 11f, 0), MaterialOverride = paints.Beam, Layers = SiteView.OutdoorLayer, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            // Upside down, for the beam shader is brightest at its top.
            Mesh = new CylinderMesh { TopRadius = 0.16f, BottomRadius = 0.05f, Height = 22f, CapTop = false, CapBottom = false, RadialSegments = 10, Rings = 1 }, RotationDegrees = new Vector3(180, 0, 0),
        };
        _thread.SetInstanceShaderParameter("hue", new Color(0.42f, 0.88f, 1f));
        _thread.SetInstanceShaderParameter("strength", 0.9f);
        AddChild(_thread);
        Place();
    }

    private static void Arc(Kit k, float r, float from, float sweep)
    {
        const int cuts = 9;
        for (var i = 0; i < cuts; i++)
        {
            k.Push(Vector3.Zero, from + sweep * (i + 0.5f) / cuts);
            var chord = 2 * r * Mathf.Tan(Mathf.DegToRad(sweep / cuts / 2)) + 0.012f;
            k.Box(new Vector3(0, 0, r), new Vector3(chord, 0.30f, 0.11f), i is 0 or cuts - 1 ? Paints.Slate : Paints.Bone, 0.035f);
            k.Box(new Vector3(0, 0, r - 0.062f), new Vector3(chord, 0.07f, 0.02f), Paints.CyanStrip, 0);
            k.Box(new Vector3(0, 0.152f, r), new Vector3(chord, 0.012f, 0.03f), Paints.CyanStrip with { Glow = 2.2f }, 0);
            k.Pop();
        }
    }

    public override void _Process(double delta)
    {
        _turned += (float)delta * _power;
        Place();
    }

    /// <summary>One with the generators running, nought without.</summary>
    public void Power(float amount)
    {
        _power = amount;
        _thread.Visible = amount > 0.3f;
        Place();
    }

    private void Place()
    {
        foreach (var (ring, height, tilt, speed) in _rings)
        {
            // Sagging, each comes down a little and leans until it hangs on the spire.
            var lean = Mathf.Lerp(tilt * 2.1f, tilt, _power);
            ring.Position = new Vector3(0, height - 0.9f * (1 - _power) + 0.10f * Mathf.Sin(_turned * 0.6f + height) * _power, 0);
            ring.Basis = new Basis(Vector3.Right, lean) * new Basis(Vector3.Up, _turned * speed);
        }
    }
}

using Godot;

namespace Hexcom.Game.SiteParts;

/// <summary>A windsock on an arm from the relay's old lattice, for whoever comes in to land. It is the one piece of cloth out of doors, and from above it shows that there is a wind.</summary>
internal sealed partial class Windsock : Node3D
{
    public Windsock(Paints paints)
    {
        Name = "windsock";
        // Its own x is down the wind.
        Basis = Basis.LookingAt(Drift.Wind, Vector3.Up) * new Basis(Vector3.Up, Mathf.Pi / 2);
        var k = new Kit();
        k.Bar(new Vector3(0.25f, 0, 0), new Vector3(1.30f, 0.12f, 0), 0.022f, Paints.Galvanised, 7);
        k.Bar(new Vector3(0.25f, -0.45f, 0), new Vector3(0.85f, 0.06f, 0), 0.014f, Paints.Galvanised, 5);
        k.Pipe(new[] { new Vector3(1.32f, 0.37f, 0), new Vector3(1.32f, 0.12f, 0.24f), new Vector3(1.32f, -0.13f, 0), new Vector3(1.32f, 0.12f, -0.24f), new Vector3(1.32f, 0.37f, 0) }, 0.012f, Paints.Steel, 0.12f, 5);
        AddChild(k.Node("windsock_arm", paints.Outside, paints.Decals, SiteView.OutdoorLayer)!);
        AddChild(new MeshInstance3D
        {
            Name = "windsock_cloth", Position = new Vector3(1.32f, 0.12f, 0), Layers = SiteView.OutdoorLayer, ExtraCullMargin = 2,
            Mesh = new CylinderMesh
            {
                TopRadius = 0.25f, BottomRadius = 0.13f, Height = 1, CapTop = false, CapBottom = false, RadialSegments = 20, Rings = 14,
                Material = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/site_sock.gdshader") },
            },
        });
    }
}

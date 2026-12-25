using Godot;
using Hexcom.Rules.Sites;

namespace Hexcom.Game.Play;

/// <summary>Boxes for walls and props, a mesh for the ground and a plain sky: enough to play on until the real picture of the site is there.</summary>
public sealed partial class BareSite : Node3D
{
    public BareSite(SiteView site)
    {
        AddChild(World.BuildSky());
        AddChild(World.BuildSun(World.DefaultSun));
        var grey = new StandardMaterial3D { AlbedoColor = new Color(0.5f, 0.52f, 0.55f) };
        var glass = new StandardMaterial3D { AlbedoColor = new Color(0.5f, 0.8f, 1f, 0.3f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha };
        var brown = new StandardMaterial3D { AlbedoColor = new Color(0.45f, 0.38f, 0.28f) };

        var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        const int half = 80;
        for (var x = -half; x <= half; x++)
            for (var z = -half; z <= half; z++) tool.AddVertex(new Vector3(x, site.GroundAt(x, z), z));
        const int row = half * 2 + 1;
        for (var x = 0; x < row - 1; x++)
            for (var z = 0; z < row - 1; z++)
                foreach (var i in new[] { x * row + z, (x + 1) * row + z, x * row + z + 1, (x + 1) * row + z, (x + 1) * row + z + 1, x * row + z + 1 }) tool.AddIndex(i);
        tool.GenerateNormals();
        AddChild(new MeshInstance3D { Mesh = tool.Commit(), MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.36f, 0.36f, 0.27f) } });

        foreach (var wall in site.Site.Walls)
        {
            var a = wall.A.ToVector();
            var b = wall.B.ToVector();
            var mid = (a + b) / 2f;
            Box(new Vector3(a.DistanceTo(b), (float)(wall.Height - wall.Foot), (float)wall.Thickness), new Vector3(mid.X, site.GroundAt(mid.X, mid.Y) + (float)(wall.Height + wall.Foot) / 2f, mid.Y),
                -Mathf.RadToDeg((b - a).Angle()), wall.Matter is Matter.Glass or Matter.Mesh or Matter.Field ? glass : grey);
        }
        foreach (var prop in site.Site.Props)
            Box(new Vector3((float)prop.Width, (float)prop.Height, (float)prop.Depth), new Vector3((float)prop.Centre.X, site.GroundAt((float)prop.Centre.X, (float)prop.Centre.Z) + (float)prop.Height / 2f, (float)prop.Centre.Z),
                -(float)prop.TurnDegrees, brown);
        foreach (var deck in site.Site.Decks)
            Box(new Vector3((float)deck.Width, 0.2f, (float)deck.Depth), new Vector3((float)deck.Centre.X, site.GroundAt((float)deck.Centre.X, (float)deck.Centre.Z) + (float)deck.Height - 0.1f, (float)deck.Centre.Z), -(float)deck.TurnDegrees, grey);
    }

    private void Box(Vector3 size, Vector3 at, float turn, Material material)
        => AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = size, Material = material }, Position = at, RotationDegrees = new Vector3(0f, turn, 0f) });
}

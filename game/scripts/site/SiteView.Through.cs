using System.Collections.Generic;
using System.Linq;
using Godot;
using Hexcom.Rules.Sites;
using Hexcom.Game.SiteParts;

namespace Hexcom.Game;

// What stands about tall enough to hide somebody has a mesh of its own, and can be seen through: its foot stays, the rest is hardly there.
public partial class SiteView
{
    /// <summary>A man on his knees is seen over what is lower.</summary>
    private const double Hides = 1.25;

    private sealed class Thing
    {
        public required Prop Prop;
        public required float Ground;
        public required MeshInstance3D Whole;
        public MeshInstance3D? Shadow, Ghost;
        public float Thin, ThinTo;

        /// <summary>It has no foot and throws next to no shadow: it is only made faint.</summary>
        public GeometryInstance3D[]? Faint;

        /// <summary>What it hangs on: seen through with that, or it would hang in the air.</summary>
        public string? HangsOn;
    }

    private readonly Dictionary<string, Thing> _things = new();

    /// <summary>The things that can be seen through, and the ground each stands on.</summary>
    public IEnumerable<(Prop Prop, float Ground)> Hiding => _things.Values.Select(t => (t.Prop, t.Ground));

    private void AddThing(Prop prop, float ground, bool inside)
    {
        var kit = new Kit();
        Parts.Draw(kit, prop, ground);
        if (kit.Node($"thing_{prop.Id}", inside ? _paints.Inside : _paints.Outside, inside ? _paints.DecalsInside : _paints.Decals, inside ? IndoorLayer : OutdoorLayer) is not { } whole) return;
        AddChild(whole);
        _things[prop.Id] = new Thing { Prop = prop, Ground = ground, Whole = whole };
    }

    /// <summary>The relay's mast stands on a thing of its own and goes up past the camera.</summary>
    private void AddMast(Prop foot, Relay mast)
    {
        var prop = foot with { Id = foot.Id + "-mast", Width = Relay.Across, Depth = Relay.Across, Height = Relay.Tip };
        _things[prop.Id] = new Thing { Prop = prop, Ground = mast.Position.Y, Whole = mast.Mast };
    }

    /// <summary>The windsock hangs off the mast down the wind, high enough to be before the camera and nobody else.</summary>
    private void AddSock(Prop foot, Relay mast, Windsock sock)
    {
        // None of it is in the tree yet, and the mast is not turned.
        var middle = mast.Position + sock.Position + sock.Basis * new Vector3(2f, -0.3f, 0);
        var along = sock.Basis.X;
        var prop = foot with { Id = foot.Id + "-sock", Look = "windsock", Centre = new(middle.X, middle.Z), Width = 3.6, Depth = 1.2, Height = 2.6, TurnDegrees = Mathf.RadToDeg(Mathf.Atan2(along.Z, along.X)) };
        var parts = sock.GetChildren().OfType<MeshInstance3D>().ToArray();
        _things[prop.Id] = new Thing { Prop = prop, Ground = middle.Y - 1.6f, Whole = parts[0], Faint = parts, HangsOn = foot.Id + "-mast" };
    }

    /// <summary>Every frame: which things are to be seen through.</summary>
    public void SeeThrough(IReadOnlySet<string> things)
    {
        foreach (var (id, thing) in _things) thing.ThinTo = things.Contains(id) || thing.HangsOn is { } on && things.Contains(on) ? 1 : 0;
    }

    /// <summary>Whether it is seen through, or on its way there.</summary>
    public bool Through(string thing) => _things.TryGetValue(thing, out var t) && t.ThinTo > 0;

    /// <summary>One of them seen through, somewhere else: so that it has been drawn before it is wanted.</summary>
    public Node3D? RehearseThrough(Vector3 at)
    {
        if (_things.Values.Where(t => t.Faint is null).MinBy(t => t.Prop.Width * t.Prop.Depth) is not { } thing) return null;
        var node = new Node3D();
        foreach (var part in new[] { Like(thing, "copy"), Like(thing, "copy") })
        {
            part.Visible = true;
            node.AddChild(part);
            Wear(part, node.GetChildCount() == 1 ? _paints.Foot(part.Layers == IndoorLayer) : _paints.Ghost(part.Layers == IndoorLayer));
            part.SetInstanceShaderParameter("above", node.GetChildCount() == 1 ? 10000f : -10000f);
            part.SetInstanceShaderParameter("thin", 1f);
        }
        node.Position = at - new Vector3((float)thing.Prop.Centre.X, thing.Ground, (float)thing.Prop.Centre.Z);
        AddChild(node);
        return node;
    }

    private void Thin(float delta)
    {
        foreach (var thing in _things.Values)
        {
            if (thing.Thin == thing.ThinTo) continue;
            var was = thing.Thin;
            thing.Thin = AtOnce ? thing.ThinTo : Mathf.MoveToward(thing.Thin, thing.ThinTo, delta * 5f);
            if (thing.Faint is { } faint)
            {
                foreach (var part in faint) part.Transparency = thing.Thin * 0.88f;
                continue;
            }
            if (thing.Ghost is null)
            {
                // It throws its whole shadow still, or the light of the place would change with the camera.
                var beside = thing.Whole.GetParent();
                beside.AddChild(thing.Shadow = Like(thing, "shadow"));
                thing.Shadow.CastShadow = GeometryInstance3D.ShadowCastingSetting.ShadowsOnly;
                beside.AddChild(thing.Ghost = Like(thing, "ghost"));
                Wear(thing.Ghost, _paints.Ghost(thing.Whole.Layers == IndoorLayer));
                thing.Ghost.SetInstanceShaderParameter("fade", 1f);
                // At most a third of it, or a low thing would be all foot.
                var above = thing.Ground + Mathf.Min(0.4f, (float)thing.Prop.Height * 0.3f);
                // Of the mast the foot is another thing, and what is left of it begins on that.
                if (thing.Whole.GetParent() is Relay) above = thing.Ground;
                thing.Ghost.SetInstanceShaderParameter("above", above);
                thing.Whole.SetInstanceShaderParameter("above", above);
            }
            if (was == 0)
            {
                Wear(thing.Whole, _paints.Foot(thing.Whole.Layers == IndoorLayer));
                thing.Whole.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            }
            if (thing.Thin == 0)
            {
                Wear(thing.Whole, null);
                thing.Whole.CastShadow = GeometryInstance3D.ShadowCastingSetting.On;
            }
            thing.Shadow!.Visible = thing.Ghost.Visible = thing.Thin > 0;
            thing.Ghost.SetInstanceShaderParameter("thin", thing.Thin);
            thing.Whole.SetInstanceShaderParameter("fade", thing.Thin);
        }
    }

    private static MeshInstance3D Like(Thing thing, string what) => new()
    {
        Name = $"{thing.Whole.Name}_{what}", Mesh = thing.Whole.Mesh, Layers = thing.Whole.Layers, Visible = false,
        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
    };

    /// <summary>In place of what it is made of; what is painted on it keeps its own.</summary>
    private void Wear(MeshInstance3D node, Material? material)
    {
        for (var i = 0; i < node.Mesh.GetSurfaceCount(); i++)
            if (node.Mesh.SurfaceGetMaterial(i) != _paints.Decals && node.Mesh.SurfaceGetMaterial(i) != _paints.DecalsInside) node.SetSurfaceOverrideMaterial(i, material);
    }
}

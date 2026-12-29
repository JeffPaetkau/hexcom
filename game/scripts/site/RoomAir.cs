using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Hexcom.Rules.Sites;

namespace Hexcom.Game.SiteParts;

/// <summary>
/// The air of the rooms: a little dust everywhere in it, in which the engine's own fog shows the sun falling in by a window or an open door and the glow about a
/// lamp, and single grains of it where the sun is. Where it falls in it is to be seen at first glance, as in a shed in the late afternoon; a room without sun stays
/// clear. There is none in the open: how far one sees there is
/// the business of the rules, and there it would only cost contrast.
/// </summary>
internal sealed partial class RoomAir : Node3D
{
    /// <summary>A layer no lamp shines on: the grains are lit by the sun alone.</summary>
    private const uint Layer = 1u << 15;

    /// <summary>How much of what is behind it a metre of this air takes away: a hundredth and less, so that nobody in a room is hidden by it.</summary>
    private const float Dust = 0.006f;

    /// <summary>How brightly each kind of light shows in it. The sun is a hundred times a lamp out there; that much brighter is its beam, for the dust stays thin.</summary>
    public const float InSun = 32f, InDay = 1.5f, InLamp = 0.8f;

    private const float High = 2.75f, SunDeep = 5f;
    private const int Grains = 700;

    private readonly List<(GeometryInstance3D Node, int Room, string? Door)> _grains = new();
    private readonly HashSet<int> _wanted = new();

    /// <param name="sun">The way to the sun.</param>
    public RoomAir(Site site, RoomPlan plan, Vector3 sun, Func<float, float, float> ground)
    {
        Name = "room_air";
        var dust = new FogMaterial { Density = Dust, Albedo = new Color(0.97f, 0.95f, 0.92f), EdgeFade = 0.02f };
        foreach (var sheet in plan.Sheets)
            foreach (var (u0, v0, u1, v1) in sheet.Areas)
            {
                Vector3 At(double u, double v) { var p = Plan.ToWorld(sheet.Origin, sheet.Turn, u, v); return new((float)p.X, 0, (float)p.Z); }
                Vector3 middle = At((u0 + u1) / 2, (v0 + v1) / 2), right = At(1, 0) - At(0, 0), back = At(0, 1) - At(0, 0);
                AddChild(new FogVolume
                {
                    Shape = RenderingServer.FogVolumeShape.Box, Size = new Vector3(u1 - u0, High, v1 - v0), Material = dust,
                    Transform = new Transform3D(new Basis(right, Vector3.Up, back), middle + Vector3.Up * (ground(middle.X, middle.Z) + High / 2)),
                });
            }
        foreach (var glass in site.Walls.Where(w => w.Matter == Matter.Glass && w.Building is not null)) Hole(glass.A, glass.B, (float)glass.Foot, (float)glass.Top, glass.Building!, null);
        foreach (var door in site.Doors.Where(d => d.Building is not null)) Hole(door.A, door.B, 0, (float)door.Height, door.Building!, door.Id);

        void Hole(Point a, Point b, float foot, float top, string building, string? door)
        {
            var home = site.Buildings.First(h => h.Id == building);
            Vector3 low = new((float)a.X, 0, (float)a.Z), side = new((float)(b.X - a.X), 0, (float)(b.Z - a.Z)), n = new Vector3(side.Z, 0, -side.X).Normalized(), middle = low + side / 2;
            if (!Plan.Inside(home.Outline, new Point(middle.X + n.X * 0.5, middle.Z + n.Z * 0.5))) n = -n;
            // From one room to the next no sun falls, nor along a wall.
            if (Plan.Inside(home.Outline, new Point(middle.X - n.X * 0.5, middle.Z - n.Z * 0.5)) || sun.Dot(-n) < 0.12f) return;
            low.Y = ground(middle.X, middle.Z) + foot;
            Vector3 high = Vector3.Up * (top - foot), deep = -sun * SunDeep;
            var look = new ShaderMaterial { Shader = GD.Load<Shader>("res://shaders/site_mote.gdshader") };
            foreach (var (name, value) in new[] { ("corner", low), ("wide", side), ("high", high), ("deep", deep) }) look.SetShaderParameter(name, value);
            var many = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = new QuadMesh { Size = Vector2.One, Material = look }, InstanceCount = Grains };
            for (var i = 0; i < Grains; i++) many.SetInstanceTransform(i, Transform3D.Identity);
            var grains = new MultiMeshInstance3D
            {
                Multimesh = many, Layers = Layer, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false,
                CustomAabb = new Aabb(low, Vector3.Zero).Expand(low + side).Expand(low + high).Expand(low + deep).Expand(low + side + high + deep),
            };
            AddChild(grains);
            _grains.Add((grains, plan.At(new Point(middle.X + n.X * 0.5, middle.Z + n.Z * 0.5)), door));
        }
    }

    /// <summary>Nobody is known to see into any room yet, this frame.</summary>
    public void Forget() => _wanted.Clear();

    /// <summary>Somebody sees into the rooms this is said of.</summary>
    public void Want(Func<int, bool> sees) { foreach (var g in _grains) if (sees(g.Room)) _wanted.Add(g.Room); }

    /// <param name="open">Whether a door stands open at all.</param>
    public void Show(Func<string, bool> open)
    {
        foreach (var (node, room, door) in _grains)
        {
            var on = _wanted.Contains(room) && (door is null || open(door));
            if (node.Visible != on) node.Visible = on;
        }
    }
}

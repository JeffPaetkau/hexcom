using System;
using Godot;

namespace Hexcom.Game.Fx;

/// <summary>
/// What a fight leaves lying about: footprints in soft ground and the chips that came off the walls. So many of each and no more, in one draw each;
/// the oldest gives way to the newest.
/// </summary>
internal sealed partial class Litter : Node3D
{
    private const int Prints = 600, Chips = 320;

    private readonly MultiMesh _prints = Many(new BoxMesh { Size = new Vector3(0.16f, 0.6f, 0.38f) }, Prints);
    private readonly MultiMesh _chips = Many(Burst.Broken(), Chips);
    private int _print, _chip;

    private static MultiMesh Many(Mesh mesh, int count)
        => new() { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = mesh, InstanceCount = count, VisibleInstanceCount = 0 };

    public Litter()
    {
        foreach (var (many, shader, priority) in new[] { (_prints, "fx_tread", -3), (_chips, "fx_litter", 0) })
            AddChild(new MultiMeshInstance3D
            {
                Multimesh = many, MaterialOverride = new ShaderMaterial { Shader = Projector.Load(shader), RenderPriority = priority },
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new Aabb(-150f, -40f, -150f, 300f, 80f, 300f),
            });
    }

    /// <summary>A boot has stood here.</summary>
    /// <param name="bearing">Which way it points, compass degrees.</param>
    public void Tread(Vector3 at, float bearing, RandomNumberGenerator dice)
        => Put(_prints, ref _print, new Transform3D(new Basis(Vector3.Up, -Mathf.DegToRad(bearing)), at), new Color(dice.RandfRange(0.7f, 1f), dice.Randf(), _print % 2, 0f));

    public void Chip(Vector3 at, float size, Color tint, RandomNumberGenerator dice)
    {
        var turn = new Basis(Vector3.Up, dice.Randf() * Mathf.Tau) * new Basis(Vector3.Right, dice.RandfRange(-0.3f, 0.3f));
        var shape = new Vector3(dice.RandfRange(0.6f, 1.3f), dice.RandfRange(0.5f, 1.1f), dice.RandfRange(0.6f, 1.3f)) * size;
        Put(_chips, ref _chip, new Transform3D(turn.ScaledLocal(shape), at + Vector3.Up * size * 0.08f), tint * dice.RandfRange(0.75f, 1.15f));
    }

    private static void Put(MultiMesh many, ref int next, Transform3D at, Color what)
    {
        many.SetInstanceTransform(next, at);
        many.SetInstanceCustomData(next, what);
        many.VisibleInstanceCount = Math.Max(many.VisibleInstanceCount, next + 1);
        next = (next + 1) % many.InstanceCount;
    }

    public void Clear() => (_prints.VisibleInstanceCount, _chips.VisibleInstanceCount, _print, _chip) = (0, 0, 0, 0);
}

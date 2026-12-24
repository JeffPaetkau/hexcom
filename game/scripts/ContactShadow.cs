using System;
using System.Linq;
using System.Text.Json;
using Godot;

namespace Hexcom.Game;

/// <summary>
/// The darkness where a boot meets the floor: a soft footprint under each sole that takes away the lamps' light and shine alike,
/// follows the foot and fades as the sole lifts.
/// </summary>
/// <remarks>
/// <para>
/// Shadow maps cannot give it. Most of the floor's light is shine from lamps that cast no shadow of him, and those that do are too coarse for the
/// centimetre between lugs and concrete. So it is a decal that writes occlusion; the floor's materials let occlusion act on direct light (<see cref="TakeOn"/>).
/// </para>
/// <para>The outlines are the boots' own, in the foot bones' frames: "soles" in <c>morgan_motion.json</c>, from art/characters/sgt_morgan/scripts/godot/figure.py.</para>
/// </remarks>
public partial class ContactShadow : Node
{
    private const string Outlines = "res://characters/morgan/morgan_motion.json";
    private const float Margin = 0.16f;                         // metres of floor round the outline
    private const float Core = 0.012f, Spread = 0.065f;         // how fast the dark falls off: the crack under the welt, and the boot's own bulk above it
    private const float CoreShare = 0.45f;
    private const float Gone = 0.07f;                           // lifted this far, a sole leaves no mark
    private const int Pixels = 192;

    private sealed record Foot(BoneAttachment3D Bone, Vector3[] Sole, Decal Mark);

    private Foot[] _feet = [];

    /// <summary>Lays them under a figure's boots, on whatever is drawn on <paramref name="floorLayers"/>. Does nothing for a model without outlines.</summary>
    public static void Add(Node3D figure, uint floorLayers)
    {
        if (!FileAccess.FileExists(Outlines) || figure.FindChildren("*", "Skeleton3D", true, false).FirstOrDefault() is not Skeleton3D skeleton) return;
        using var doc = JsonDocument.Parse(FileAccess.GetFileAsString(Outlines));
        if (!doc.RootElement.TryGetProperty("soles", out var soles)) return;

        var shadow = new ContactShadow { Name = "ContactShadow", ProcessPriority = 1000 };
        shadow._feet = soles.EnumerateObject().Where(s => skeleton.FindBone(s.Name) >= 0).Select(s =>
        {
            var hook = new BoneAttachment3D { Name = "Sole_" + s.Name.Replace('.', '_') };
            skeleton.AddChild(hook);
            hook.BoneName = s.Name;
            var points = s.Value.EnumerateArray().Select(p => new Vector3(p[0].GetSingle(), p[1].GetSingle(), p[2].GetSingle())).ToArray();
            var mark = new Decal { Name = hook.Name + "_Mark", TopLevel = true, CullMask = floorLayers, AlbedoMix = 0f, UpperFade = 0.001f, LowerFade = 0.001f, NormalFade = 0f };
            shadow.AddChild(mark);
            return new Foot(hook, points, mark);
        }).ToArray();
        figure.AddChild(shadow);
    }

    /// <summary>Lets these marks (and the screen-space occlusion) darken a floor material's direct light and shine, not only its ambient light.</summary>
    public static void TakeOn(BaseMaterial3D floor)
    {
        floor.AOEnabled = true;
        floor.AOTexture = null;                                 // its own baked occlusion would now dim every lamp; it was made for the little ambient light there is
        floor.AOLightAffect = 1f;
    }

    public override void _Process(double delta)
    {
        foreach (var foot in _feet)
        {
            var at = foot.Bone.GlobalTransform;
            if (foot.Mark.TextureAlbedo is null) Draw(foot, at);
            // Laid flat: the outline's middle, turned as its long axis (first point to the one half way round) lies on the floor.
            var (middle, turn, lowest) = Lie(foot.Sole, at);
            var sole = foot.Sole.Average(p => (at * p).Y) - lowest;
            var lift = Mathf.Max(0f, lowest) + sole * 0.5f;     // on its toes: half a mark
            foot.Mark.GlobalTransform = new Transform3D(new Basis(Vector3.Up, turn), new Vector3(middle.X, 0f, middle.Z));
            var strength = 1f - Mathf.SmoothStep(0.004f, Gone, lift);
            foot.Mark.Visible = strength > 0.01f;
            foot.Mark.Modulate = new Color(1f, 1f, 1f, strength);
        }
    }

    private static (Vector3 Middle, float Turn, float Lowest) Lie(Vector3[] sole, Transform3D at)
    {
        var middle = Vector3.Zero;
        var lowest = float.MaxValue;
        foreach (var p in sole)
        {
            var w = at * p;
            middle += w / sole.Length;
            lowest = Mathf.Min(lowest, w.Y);
        }
        var along = at * sole[sole.Length / 2] - at * sole[0];
        return (middle, Mathf.Atan2(along.X, along.Z), lowest);
    }

    /// <summary>The footprint as a picture, from the outline as the foot first stands.</summary>
    private static void Draw(Foot foot, Transform3D at)
    {
        var (middle, turn, _) = Lie(foot.Sole, at);
        var flat = new Transform3D(new Basis(Vector3.Up, turn), middle).AffineInverse();
        var ring = foot.Sole.Select(p => flat * (at * p)).Select(p => new Vector2(p.X, p.Z)).ToArray();
        var half = new Vector2(ring.Max(p => Mathf.Abs(p.X)), ring.Max(p => Mathf.Abs(p.Y))) + Vector2.One * Margin;

        var mark = Image.CreateEmpty(Pixels, Pixels, false, Image.Format.Rgba8);
        for (var y = 0; y < Pixels; y++)
        {
            for (var x = 0; x < Pixels; x++)
            {
                var p = new Vector2((x + 0.5f) / Pixels * 2f - 1f, (y + 0.5f) / Pixels * 2f - 1f) * half;
                var d = Distance(p, ring);
                var dark = d <= 0f ? 1f : CoreShare * Mathf.Exp(-d / Core) + (1f - CoreShare) * Mathf.Exp(-d / Spread);
                dark *= 1f - Mathf.SmoothStep(Margin * 0.6f, Margin * 0.98f, d);
                mark.SetPixel(x, y, new Color(0f, 0f, 0f, dark));
            }
        }
        mark.GenerateMipmaps();
        var orm = Image.CreateEmpty(8, 8, false, Image.Format.Rgba8);
        orm.Fill(new Color(0f, 0.7f, 0f));                      // no light, and the floor's own middling roughness
        foot.Mark.Size = new Vector3(half.X * 2f, 0.12f, half.Y * 2f);
        foot.Mark.TextureAlbedo = ImageTexture.CreateFromImage(mark);
        foot.Mark.TextureOrm = ImageTexture.CreateFromImage(orm);
    }

    /// <summary>Metres from a point to a closed outline; negative inside.</summary>
    private static float Distance(Vector2 p, Vector2[] ring)
    {
        var nearest = float.MaxValue;
        var inside = false;
        for (int i = 0, j = ring.Length - 1; i < ring.Length; j = i++)
        {
            nearest = Mathf.Min(nearest, p.DistanceTo(Geometry2D.GetClosestPointToSegment(p, ring[i], ring[j])));
            if (ring[i].Y > p.Y != ring[j].Y > p.Y && p.X < (ring[j].X - ring[i].X) * (p.Y - ring[i].Y) / (ring[j].Y - ring[i].Y) + ring[i].X) inside = !inside;
        }
        return inside ? -nearest : nearest;
    }
}

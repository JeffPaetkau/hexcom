using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Hexcom.Game.Soldiers;

/// <summary>
/// The skin of a man as it is drawn, worked out by hand: what the weapon has to lie against. Clothes differ from outfit to outfit and are made anew now and
/// then, so where the butt meets the shoulder is measured on them and not written down.
/// </summary>
internal sealed class Fit
{
    private static readonly Dictionary<string, Vector3[]> Pockets = new();
    private static readonly string[] Loose = { "head", "neck", "hand", "finger", "wrist", "lowerarm", "upperarm" };

    private readonly Vector3[] _at;
    private readonly int[] _tri;
    private readonly string[] _bone;

    private Fit(Vector3[] at, int[] tri, string[] bone) { _at = at; _tri = tri; _bone = bone; }

    /// <summary>Where the butt goes for what he has on, from the shoulders in the chest's frame.</summary>
    public static Vector3[] Pocket(string outfit, SoldierBody body, WeaponSpec weapon)
    {
        if (Pockets.TryGetValue(outfit, out Vector3[]? known)) return known;
        // Cloth and straps move with the arm, so once looking down, once level and once up, and leaning out to the right and to the left.
        return Pockets[outfit] = Pitches.Select(up => Pocket(up, 0, body, weapon)).Append(Pocket(0, Tilt, body, weapon)).Append(Pocket(0, -Tilt, body, weapon)).ToArray();
    }

    /// <summary>Degrees the barrel is up where it has been measured.</summary>
    public static readonly float[] Pitches = { -30, 0, 35 };

    public const float Tilt = 15;

    private static Vector3 Pocket(float up, float tilt, SoldierBody body, WeaponSpec weapon)
    {
        var trial = new PoseSolver();
        Pose p = Postures.Aiming(false, up, weapon);
        p.Chest.Z += tilt; p.Hip.Z += tilt * 0.45f;
        if (tilt > 0) p.LeftElbow = new(0.25f, -1, 0.10f);
        else if (tilt < 0) p.RightElbow = new(0.15f, -1, 0.15f);
        Vector3 aim = Rig.Turn(-up, 0, 0) * Vector3.Forward;
        for (int look = 0; look < 2; look++)
        {
            Stand(trial, p, weapon, aim);
            body.Write(trial, trial.Gun, 0);
            if (Of(body.Figure)?.About(trial.Gun * weapon.Butt, 0.30f) is not { } skin) break;
            // Straight out from his chest, so that it stays in the shoulder however thick he is. The nearest it comes counts: his neck may push it about.
            Vector3 best = trial.ButtAt; float least = 9;
            for (int i = 0; i < 14; i++)
            {
                float off = (skin.Gap(trial.Gun, weapon) ?? 0.05f) - 0.002f;
                if (Mathf.Abs(off) < least) (least, best) = (Mathf.Abs(off), trial.ButtAt);
                trial.Shift(new Vector3(0, 0, Mathf.Clamp(off * 0.7f, -0.05f, 0.05f)));
                Stand(trial, p, weapon, aim);
            }

            trial.Shift(best - trial.ButtAt);
        }

        return trial.ButtAt;
    }

    internal static void Stand(PoseSolver solver, in Pose p, WeaponSpec weapon, Vector3 aim)
        => solver.Solve(p, new FootState { Ball = new(p.FootL.X, 0, p.FootL.Z), Yaw = p.FootL.Y, Pitch = p.HeelL }, new FootState { Ball = new(p.FootR.X, 0, p.FootR.Z), Yaw = p.FootR.Y, Pitch = p.HeelR }, weapon, aim, Vector3.Zero);

    /// <summary>A skinned mesh as it stands now, in its skeleton's space.</summary>
    public static Fit? Of(MeshInstance3D what)
    {
        if (what.Mesh is not { } mesh || what.Skin is not { } skin || what.GetParentOrNull<Skeleton3D>() is not { } skeleton) return null;
        // The skeleton itself only knows where its bones have got to once it is in the scene, and he is measured before that.
        var stands = new Transform3D[skeleton.GetBoneCount()];
        for (int i = 0; i < stands.Length; i++) stands[i] = skeleton.GetBoneParent(i) is >= 0 and var up ? stands[up] * skeleton.GetBonePose(i) : skeleton.GetBonePose(i);
        int binds = skin.GetBindCount();
        var turned = new Transform3D[binds]; var names = new string[binds];
        for (int i = 0; i < binds; i++)
        {
            int bone = skin.GetBindBone(i);
            if (bone < 0) bone = skeleton.FindBone(skin.GetBindName(i));
            turned[i] = stands[bone] * skin.GetBindPose(i); names[i] = skeleton.GetBoneName(bone).ToString().ToLowerInvariant();
        }

        var at = new List<Vector3>(); var tri = new List<int>(); var by = new List<string>();
        for (int s = 0; s < mesh.GetSurfaceCount(); s++)
        {
            var arrays = mesh.SurfaceGetArrays(s);
            if (arrays.Count == 0 || arrays[(int)Mesh.ArrayType.Bones].VariantType == Variant.Type.Nil) continue;
            Vector3[] v = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            int[] bones = arrays[(int)Mesh.ArrayType.Bones].AsInt32Array(), index = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
            float[] weights = arrays[(int)Mesh.ArrayType.Weights].AsFloat32Array();
            if (v.Length == 0) continue;
            int first = at.Count, n = bones.Length / v.Length;
            for (int i = 0; i < v.Length; i++)
            {
                Vector3 sum = Vector3.Zero; float all = 0, most = -1; int main = 0;
                for (int k = 0; k < n; k++)
                {
                    float w = weights[i * n + k];
                    if (w <= 0) continue;
                    int b = bones[i * n + k];
                    sum += turned[b] * v[i] * w; all += w;
                    if (w > most) (most, main) = (w, b);
                }

                at.Add(sum / Mathf.Max(all, 1e-5f)); by.Add(names[main]);
            }

            foreach (int i in index) tri.Add(first + i);
        }

        return at.Count == 0 ? null : new Fit(at.ToArray(), tri.ToArray(), by.ToArray());
    }

    /// <summary>Only what is near a place, and of that only what a butt can rest against.</summary>
    public Fit About(Vector3 place, float within)
    {
        var tri = new List<int>();
        for (int i = 0; i < _tri.Length; i += 3)
            if (_at[_tri[i]].DistanceSquaredTo(place) < within * within && !Loose.Any(_bone[_tri[i]].Contains)) { tri.Add(_tri[i]); tri.Add(_tri[i + 1]); tri.Add(_tri[i + 2]); }
        return new Fit(_at, tri.ToArray(), _bone);
    }

    /// <summary>How far the butt is from his shoulder, metres along the barrel: above zero it is off him, below it is in him. Null if nothing is behind it.
    /// Twelve places on the lower half of the plate are looked at and the third nearest counts: a strap or a fold gives way.</summary>
    public float? Gap(Transform3D gun, WeaponSpec weapon)
    {
        Transform3D to = gun.AffineInverse();
        var near = new List<float>();
        var at = new Vector3[_tri.Length];
        for (int i = 0; i < at.Length; i++) at[i] = to * _at[_tri[i]];
        foreach (float up in stackalloc[] { -0.028f, -0.009f, 0.009f, 0.028f })
        foreach (float across in stackalloc[] { -0.012f, 0, 0.012f })
        {
            Vector3 plate = weapon.Butt + new Vector3(across, up, 0);
            float first = 9;
            for (int i = 0; i < at.Length; i += 3)
            {
                Vector3 a = at[i], b = at[i + 1], c = at[i + 2];
                if (Mathf.Min(a.X, Mathf.Min(b.X, c.X)) > plate.X || Mathf.Max(a.X, Mathf.Max(b.X, c.X)) < plate.X || Mathf.Min(a.Y, Mathf.Min(b.Y, c.Y)) > plate.Y || Mathf.Max(a.Y, Mathf.Max(b.Y, c.Y)) < plate.Y) continue;
                float d = (b.X - a.X) * (c.Y - a.Y) - (c.X - a.X) * (b.Y - a.Y);
                if (Mathf.Abs(d) < 1e-10f) continue;
                float u = ((plate.X - a.X) * (c.Y - a.Y) - (c.X - a.X) * (plate.Y - a.Y)) / d, w = ((b.X - a.X) * (plate.Y - a.Y) - (plate.X - a.X) * (b.Y - a.Y)) / d;
                if (u < 0 || w < 0 || u + w > 1) continue;
                float z = a.Z + u * (b.Z - a.Z) + w * (c.Z - a.Z) - plate.Z;
                if (z is > -0.20f and < 0.25f) first = Mathf.Min(first, z);
            }

            if (first < 9) near.Add(first);
        }

        near.Sort();
        return near.Count < 3 ? null : near[2];
    }

    /// <summary>How near a part of him comes to a mesh that is not skinned, metres: below zero is not told from above it.</summary>
    public float Near(Mesh other, Transform3D placed, Func<Vector3, bool> of, Func<string, bool> part)
    {
        float least = 9;
        Transform3D to = placed.AffineInverse();
        var mine = new List<Vector3>();
        for (int i = 0; i < _at.Length; i++) if (part(_bone[i]) && to * _at[i] is var m && Mathf.Abs(m.X) < 0.08f && m.Z is > -0.05f and < 0.30f && m.Y is > -0.05f and < 0.20f) mine.Add(m);
        Vector3[] faces = other.GetFaces();
        for (int i = 0; i < faces.Length; i += 3)
        {
            if (!of((faces[i] + faces[i + 1] + faces[i + 2]) / 3)) continue;
            for (int a = 0; a <= 4; a++)
            for (int b = 0; a + b <= 4; b++)
            {
                Vector3 q = faces[i] * (a / 4f) + faces[i + 1] * (b / 4f) + faces[i + 2] * ((4 - a - b) / 4f);
                foreach (Vector3 m in mine) least = Mathf.Min(least, m.DistanceSquaredTo(q) is var d && d < 0.01f ? Mathf.Sqrt(d) : least);
            }
        }

        return least;
    }
}

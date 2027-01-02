using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Godot;

namespace Hexcom.Game.Soldiers;

// The hands as they are drawn, for fit_hands.py: every rifle and every glove as the game has them, and how near the fingers come to the metal.
public partial class SoldierDemo
{
    /// <summary><c>--surfaces folder</c>: the rifles' and the gloves' surfaces as raw numbers.</summary>
    private void Surfaces()
    {
        string folder = _args["surfaces"];
        Directory.CreateDirectory(folder);
        foreach (WeaponKind kind in Enum.GetValues<WeaponKind>())
        {
            WeaponSpec w = WeaponSpec.Of(kind);
            (Vector3[] v, int[] t) = Surface(GD.Load<Mesh>("res://assets/soldiers/gun_" + w.Asset + ".res"));
            Raw(Path.Combine(folder, w.Asset + ".v"), v.SelectMany(p => new[] { p.X, p.Y, p.Z }).ToArray()); Raw(Path.Combine(folder, w.Asset + ".t"), t.Select(i => (float)i).ToArray());
            GD.Print($"{w.Asset}: {t.Length / 3} triangles, {v.Aggregate((a, b) => a.Min(b))} to {v.Aggregate((a, b) => a.Max(b))}");
        }

        foreach (Soldier s in _men)
        {
            MeshInstance3D figure = s.Body!.Figure;
            var rows = new List<float>(); var corners = new List<float>();
            for (int i = 0; i < figure.Mesh.GetSurfaceCount(); i++)
            {
                Godot.Collections.Array a = ((ArrayMesh)figure.Mesh).SurfaceGetArrays(i);
                Vector3[] v = a[(int)Mesh.ArrayType.Vertex].AsVector3Array(); int[] b = a[(int)Mesh.ArrayType.Bones].AsInt32Array(), t = a[(int)Mesh.ArrayType.Index].AsInt32Array(); float[] w = a[(int)Mesh.ArrayType.Weights].AsFloat32Array();
                int each = b.Length / v.Length; var to = new int[v.Length]; Array.Fill(to, -1);
                for (int k = 0; k < v.Length; k++)
                {
                    var part = new float[33];
                    for (int j = 0; j < each; j++) { int bone = b[k * each + j]; float on = w[k * each + j]; if (bone is >= Rig.Count and < Rig.Count + 30) part[bone - Rig.Count] += on; else if (bone == Rig.HandL) part[30] += on; else if (bone == Rig.HandR) part[31] += on; else part[32] += on; }
                    if (part[32] > 0.6f) continue;
                    to[k] = rows.Count / 36; rows.AddRange(new[] { v[k].X, v[k].Y, v[k].Z }); rows.AddRange(part);
                }

                for (int k = 0; k < t.Length; k += 3) if (to[t[k]] >= 0 && to[t[k + 1]] >= 0 && to[t[k + 2]] >= 0) corners.AddRange(new float[] { to[t[k]], to[t[k + 1]], to[t[k + 2]] });
            }

            Raw(Path.Combine(folder, "glove_" + s.Look.Outfit + ".v"), rows.ToArray()); Raw(Path.Combine(folder, "glove_" + s.Look.Outfit + ".t"), corners.ToArray());
            GD.Print($"glove of {s.Look.Role} {s.Look.Outfit}: {rows.Count / 36} corners, {corners.Count / 3} triangles");
        }

        void Raw(string path, float[] numbers) { var bytes = new byte[numbers.Length * 4]; Buffer.BlockCopy(numbers, 0, bytes, 0, bytes.Length); File.WriteAllBytes(path, bytes); }

        static (Vector3[], int[]) Surface(Mesh m)
        {
            var v = new List<Vector3>(); var t = new List<int>();
            for (int i = 0; i < m.GetSurfaceCount(); i++) { Godot.Collections.Array a = m.SurfaceGetArrays(i); int n = v.Count; v.AddRange(a[(int)Mesh.ArrayType.Vertex].AsVector3Array()); t.AddRange(a[(int)Mesh.ArrayType.Index].AsInt32Array().Select(k => k + n)); }
            return (v.ToArray(), t.ToArray());
        }
    }

    /// <summary><c>--wrists</c>: how far each wrist is bent from its forearm, and how far the palms are from their places, for every weapon in every way he holds it.</summary>
    private static void Wrists()
    {
        foreach (WeaponKind kind in System.Enum.GetValues<WeaponKind>())
        {
            WeaponSpec w = WeaponSpec.Of(kind); string told = "";
            foreach ((string name, Pose p, Vector3 aim) in new (string, Pose, Vector3)[]
            {
                ("relaxed", Postures.Standing(SoldierMood.Relaxed, w), Vector3.Forward), ("alert", Postures.Standing(SoldierMood.Alert, w), Vector3.Forward), ("ready", Postures.Standing(SoldierMood.Combat, w), Vector3.Forward),
                ("aims", Postures.Aiming(false, 0, w), Vector3.Forward), ("kneels", Postures.Crouched(SoldierMood.Wary, w), Vector3.Forward), ("aims low", Postures.Aiming(true, 0, w), Vector3.Forward),
                ("runs", Postures.Walking(false, SoldierPace.Run, SoldierMood.Combat, w), Vector3.Forward), ("walks", Postures.Walking(false, SoldierPace.Walk, SoldierMood.Alert, w), Vector3.Forward),
            })
            {
                var solver = new PoseSolver();
                solver.Solve(p, new FootState { Ball = new(p.FootL.X, 0, p.FootL.Z), Yaw = p.FootL.Y, Pitch = p.HeelL }, new FootState { Ball = new(p.FootR.X, 0, p.FootR.Z), Yaw = p.FootR.Y, Pitch = p.HeelR }, w, aim, Vector3.Zero);
                float L = Bent(solver, false), R = Bent(solver, true);
                float off = Mathf.Max((solver.PalmOf(false).Origin - solver.Gun * w.GripLeft.Origin).Length(), (solver.PalmOf(true).Origin - solver.Gun * w.GripRight.Origin).Length());
                told += $"  {name} {L:0}/{R:0}{(off > 0.002f ? $" ({off * 1000:0} mm off)" : "")}";
            }
            GD.Print($"WRISTS {kind}:{told}");
        }

        static float Bent(PoseSolver s, bool right)
        {
            int hand = right ? Rig.HandR : Rig.HandL, lower = hand - 1;
            return Mathf.RadToDeg((s.Joints[hand] - s.Joints[lower]).AngleTo(s.PalmOf(right).Basis.X));
        }
    }
}

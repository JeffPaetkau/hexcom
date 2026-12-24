using System;
using System.Globalization;
using System.IO;
using System.Text;
using Godot;

namespace Hexcom.Game.Motion;

/// <summary>
/// Runs a <see cref="Standing"/> man through minutes in seconds and writes what every joint did to a .csv, read back from the engine's
/// own skeleton rather than from the solver. art/characters/sgt_morgan/scripts/anim/check_standing.py turns it into tests and plots.
/// </summary>
public static class MotionProbe
{
    public static void Record(Standing man, string path, float seconds, float rate = 60f)
    {
        var skeleton = man.GetSkeleton();
        var (hips, chest, head, ankles, palms, wrists) = man.Watched;
        // Heel, ball and outer edge of each sole, fixed in the foot, to see it slide, lift or roll.
        var soles = new Vector3[2][];
        for (var i = 0; i < 2; i++)
        {
            var rest = skeleton.GetBoneGlobalRest(ankles[i]);
            soles[i] = new Vector3[3];
            Vector3[] offsets = [new(0f, -0.107f, -0.07f), new(0f, -0.107f, 0.15f), new(i == 0 ? -0.05f : 0.05f, -0.107f, 0.08f)];
            for (var p = 0; p < 3; p++) soles[i][p] = rest.Basis.Orthonormalized().Inverse() * offsets[p];
        }

        // Which way round each wrist's axes are: the palm's normal (+Z of its frame) and the thumb's side (-Y right, +Y left) say.
        var signs = new Vector2[2];
        for (var i = 0; i < 2; i++)
        {
            var palm = skeleton.GetBoneRest(palms[i]).Basis.Orthonormalized();
            signs[i] = new Vector2(MathF.Sign((palm * Vector3.Back).Z), MathF.Sign((palm * (i == 0 ? Vector3.Down : Vector3.Up)).X));
        }

        using var file = new StreamWriter(path, false, new UTF8Encoding(false));
        file.WriteLine("t,hips_x,hips_y,hips_z,hips_pitch,hips_yaw,hips_roll,chest_x,chest_y,chest_z,chest_pitch,chest_yaw,chest_roll,"
            + "head_x,head_y,head_z,head_pitch,head_yaw,head_roll,"
            + "heelR_x,heelR_y,heelR_z,ballR_x,ballR_y,ballR_z,edgeR_x,edgeR_y,edgeR_z,heelL_x,heelL_y,heelL_z,ballL_x,ballL_y,ballL_z,edgeL_x,edgeL_y,edgeL_z,"
            + "palmR_x,palmR_y,palmR_z,palmL_x,palmL_y,palmL_z,gapR_mm,gapL_mm,gapR_deg,gapL_deg,kneeR,kneeL,elbowR,elbowL,"
            + "wristR_flex,wristR_side,wristR_twist,wristL_flex,wristL_side,wristL_twist,"
            + "load,stepR,stepL,gaze_x,gaze_y,look_x,look_y,blink,breath,doing");

        var line = new StringBuilder();
        void Put(float v) => line.Append(',').Append(v.ToString("0.#####", CultureInfo.InvariantCulture));
        void PutAll(Vector3 v) { Put(v.X); Put(v.Y); Put(v.Z); }
        void Turned(int bone)
        {
            var turn = skeleton.GetBoneGlobalPose(bone).Basis.GetRotationQuaternion() * man.Pose3D.BaseTurn[bone].Inverse();
            var e = turn.GetEuler();
            PutAll(new Vector3(Mathf.RadToDeg(e.X), Mathf.RadToDeg(e.Y), Mathf.RadToDeg(e.Z)));
        }

        var count = (int)(seconds * rate);
        var spent = 0.0;
        for (var n = 0; n < count; n++)
        {
            var began = System.Diagnostics.Stopwatch.GetTimestamp();
            man.Step(1.0 / rate);
            man.Pose3D.Write();
            spent += System.Diagnostics.Stopwatch.GetElapsedTime(began).TotalMilliseconds;
            line.Clear().Append(man.Clock.ToString("0.####", CultureInfo.InvariantCulture));
            foreach (var bone in new[] { hips, chest, head })
            {
                PutAll(skeleton.GetBoneGlobalPose(bone).Origin);
                Turned(bone);
            }
            for (var i = 0; i < 2; i++)
            {
                var foot = skeleton.GetBoneGlobalPose(ankles[i]);
                foreach (var point in soles[i]) PutAll(foot * point);
            }
            for (var i = 0; i < 2; i++) PutAll(skeleton.GetBoneGlobalPose(palms[i]).Origin);
            for (var i = 0; i < 2; i++) Put(skeleton.GetBoneGlobalPose(palms[i]).Origin.DistanceTo(man.Grips[i].Origin) * 1000f);
            for (var i = 0; i < 2; i++)
                Put(Mathf.RadToDeg(skeleton.GetBoneGlobalPose(palms[i]).Basis.GetRotationQuaternion().AngleTo(man.Grips[i].Basis.GetRotationQuaternion())));
            Put(man.Knees[0]); Put(man.Knees[1]); Put(man.Elbows[0]); Put(man.Elbows[1]);
            for (var i = 0; i < 2; i++)
            {
                // The wrist's own turn away from the base pose: + towards the palm, + towards the little finger, and along the forearm.
                var wrist = wrists[i];
                var parent = man.Pose3D.Parent(wrist);
                var before = man.Pose3D.BaseTurn[parent].Inverse() * man.Pose3D.BaseTurn[wrist];
                var now = skeleton.GetBoneGlobalPose(parent).Basis.GetRotationQuaternion().Inverse() * skeleton.GetBoneGlobalPose(wrist).Basis.GetRotationQuaternion();
                var turn = now * before.Inverse();
                if (turn.W < 0f) turn = -turn;
                var v = new Vector3(turn.X, turn.Y, turn.Z) * 2f;
                Put(Mathf.RadToDeg(v.X) * signs[i].X); Put(Mathf.RadToDeg(v.Z) * signs[i].Y); Put(Mathf.RadToDeg(v.Y));
            }
            Put(man.Weighting.Load);
            Put(man.Weighting.Moving(0, man.Clock) ? 1 : 0);
            Put(man.Weighting.Moving(1, man.Clock) ? 1 : 0);
            Put(man.Looking.Gaze.X); Put(man.Looking.Gaze.Y); Put(man.Looking.Head.X); Put(man.Looking.Head.Y);
            Put(man.Expression.Blink);
            Put(man.Breathing.Full);
            line.Append(',').Append((man.Weighting.Doing + "; " + man.Looking.At + "; " + man.Holding.Doing).Replace(',', ' '));
            file.WriteLine(line);
        }
        GD.Print($"recorded {seconds:F0} s to {path}; {spent / count:F3} ms a frame");
    }
}

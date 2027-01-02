using System;
using System.Collections.Generic;
using Godot;

namespace Hexcom.Game.Soldiers;

/// <summary>
/// The ways of standing and of being down there are, each a change to the one in <see cref="Postures"/>. Eyes and barrel stay within a few centimetres of where
/// the rules have them, whichever it is.
/// </summary>
internal static class Ways
{
    /// <param name="Pelvis">Added to where his hips are.</param>
    /// <param name="Hip">Added: forward, left, right.</param>
    /// <param name="FootL">In place of the usual one, as is all that follows.</param>
    /// <param name="Barrel">Degrees further left and up; how much higher he holds it, metres.</param>
    /// <param name="Across">He does not have it in the shoulder but before him, across his body.</param>
    private sealed record Way(Vector3 Pelvis, Vector3 Hip, Vector3 Chest, Vector3 FootL, Vector3 FootR, float HeelL, float HeelR, Vector3 KneeL, Vector3 KneeR, Vector3 Barrel, bool Across = false);

    private static readonly Vector3 UpL = new(-0.10f, 0.45f, -1), UpR = new(0.10f, 0.45f, -1), DownL = new(-0.30f, -0.75f, -0.9f), DownR = new(0.30f, -0.75f, -0.9f), OnL = new(-0.14f, 0, -1), OnR = new(0.16f, 0, -1);

    // One boot flat ahead, a knee on the ground and the other boot on its ball behind it. His hips are down and back, between knee and heel, and he bends over from
    // them with one shoulder lower. Pelvis: aside, and how much higher than to shoot.
    private static readonly Way[] Low =
    {
        // On his right knee.
        new(new(0, -0.030f, 0), new(11, 0, 3), new(15, 0, 5), new(-0.150f, 6, -0.43f), new(0.150f, -12, 0.31f), 0, 62, UpL, DownR, Vector3.Zero),
        // On his left, and squarer to it.
        new(new(-0.02f, -0.045f, 0), new(10, 22, -2), new(13, 10, -4), new(-0.150f, 14, 0.31f), new(0.165f, -10, -0.42f), 62, 0, DownL, UpR, new(4, 3, 0.01f)),
        // Up on his right knee and well forward over the other boot: he can be up and away at once.
        new(new(0.01f, 0.020f, 0), new(17, -3, 1), new(22, -2, 3), new(-0.165f, 8, -0.38f), new(0.165f, -10, 0.33f), 0, 52, UpL, DownR, new(-2, 0, 0)),
        // Sat back on his heel, the front knee high and his elbow near it.
        new(new(0.03f, -0.105f, 0), new(3, -14, 4), new(15, -9, 6), new(-0.165f, 10, -0.38f), new(0.130f, -24, 0.32f), 0, 66, new(-0.12f, 0.8f, -1), DownR, new(5, -4, -0.01f)),
        // On his right knee, low, with his arm on the other.
        new(new(-0.03f, -0.070f, 0), new(14, -9, -3), new(25, -7, -3), new(-0.130f, 0, -0.45f), new(0.170f, -20, 0.30f), 0, 62, UpL, DownR, new(-5, 5, -0.01f)),
        // On his left knee, tall, his weapon across him: somebody who has others to look after.
        new(new(-0.01f, 0.010f, 0), new(4, 12, -1), new(5, 12, -2), new(-0.160f, 12, 0.32f), new(0.170f, -16, -0.41f), 58, 0, DownL, UpR, new(26, -8, 0), true),
        // Sat back on his left heel.
        new(new(-0.02f, -0.095f, 0), new(8, 20, -3), new(18, 10, -5), new(-0.150f, 20, 0.32f), new(0.175f, -12, -0.37f), 64, 0, DownL, new(0.12f, 0.8f, -1), new(3, 2, 0)),
    };

    internal static int HowMany(bool down) => (down ? Low : Up).Length;

    private static readonly Way[] Up =
    {
        // One foot ahead, and his weight on it.
        new(Vector3.Zero, Vector3.Zero, Vector3.Zero, new(-0.165f, 3, -0.33f), new(0.195f, -32, 0.09f), 0, 0, OnL, OnR, Vector3.Zero),
        // His weight on the hind leg, upright, more of his side to the front.
        new(new(0.02f, 0.010f, 0.06f), new(-3, -8, 1), new(-6, -9, -1), new(-0.130f, 10, -0.29f), new(0.215f, -46, 0.15f), 0, 0, OnL, OnR, new(6, -10, -0.01f)),
        // Square to it on both feet.
        new(new(0, -0.005f, 0.02f), new(-1, 12, 0), new(-1, 7, 0), new(-0.225f, 12, -0.13f), new(0.215f, -20, -0.05f), 0, 0, OnL, OnR, new(-4, 7, 0.01f)),
        // The other foot ahead.
        new(new(-0.01f, -0.010f, 0), new(1, 25, 0), new(1, 12, 0), new(-0.190f, 28, 0.05f), new(0.170f, -8, -0.29f), 0, 0, OnL, OnR, new(5, -5, 0)),
        // Nearly at his ease, his weapon across him.
        new(new(0.02f, 0.015f, 0.01f), new(-4, 8, 1), new(-8, 10, -1), new(-0.155f, 12, -0.19f), new(0.180f, -26, 0.02f), 0, 0, OnL, OnR, new(24, -8, 0), true),
    };

    private static readonly int[] LeaderLow = { 5, 3 }, LeaderUp = { 4, 1 }, OthersLow = { 0, 1, 2, 3, 4, 6 }, OthersUp = { 0, 1, 2, 3 };

    /// <summary>Which of them are for him: whoever leads has his own.</summary>
    public static int[] For(bool leads, bool down) => leads ? down ? LeaderLow : LeaderUp : down ? OthersLow : OthersUp;

    /// <summary>Puts him that way. Taking aim it is only his legs, and he comes up to the height he shoots from.</summary>
    public static void Take(ref Pose p, int way, bool down, WeaponSpec weapon, bool aims, bool relaxed, bool ready)
    {
        Way w = (down ? Low : Up)[way];
        if (aims && !down) return;
        (p.FootL, p.FootR, p.HeelL, p.HeelR, p.KneeL, p.KneeR) = (w.FootL, w.FootR, w.HeelL, w.HeelR, w.KneeL, w.KneeR);
        if (down)
        {
            (p.DownL, p.DownR) = (w.HeelL > 0 ? 1 : 0, w.HeelR > 0 ? 1 : 0);
            p.Pelvis.X += w.Pelvis.X;
            if (!aims) p.Hip += w.Hip * (ready ? 0.4f : 1);
            // To shoot he comes up and forward over that knee, and nothing else of his legs stirs.
            p.Kneel(Postures.Kneeling + (aims ? 0 : ready ? 0.5f : 1) * w.Pelvis.Y);
        }
        else p.Pelvis += w.Pelvis;
        if (aims) return;

        Basis was = Rig.Turn(p.Chest);
        Vector3 at = was * p.Gun, butt = p.Gun + p.GunTurn * weapon.Butt;
        Basis barrel = was * new Basis(p.GunTurn);
        // Shouldered and ready to shoot he does not let it sink so far, and never has it across him.
        float much = ready ? 0.4f : 1;
        if (!down) p.Hip += w.Hip * much;
        p.Chest += w.Chest * much;
        if (relaxed) return;
        Basis chest = Rig.Turn(p.Chest);
        if (w.Across && !ready)
        {
            p.Hold(new(0.145f, down ? -0.285f : -0.31f, -0.215f), 36, -14, 5);
            p.RightElbow = new(0.45f, -1, 0.20f); p.LeftElbow = new(-0.30f, -1, 0.05f);
            return;
        }

        p.GunTurn = (chest.Inverse() * Rig.Turn(-w.Barrel.Y * much, (w.Across ? 0 : w.Barrel.X) * much, 0) * barrel).GetRotationQuaternion();
        Vector3 held = chest.Inverse() * (at + Vector3.Up * w.Barrel.Z);
        p.Gun = held.Lerp(butt - p.GunTurn * weapon.Butt, p.Butted);
    }

    internal static readonly List<Soldier> There = new();

    public static void Comes(Soldier s) => There.Add(s);

    public static void Goes(Soldier s) => There.Remove(s);

    /// <summary>One of his that nobody near by has, or that the fewest have.</summary>
    public static int Choose(Soldier who, int[] of, uint chance)
    {
        int best = of[0]; float least = float.MaxValue;
        for (int i = 0; i < of.Length; i++)
        {
            int way = of[(int)((i + chance) % (uint)of.Length)];
            float bad = i * 0.01f;
            foreach (Soldier other in There)
                if (other != who && !other.Dead && other.Stance == who.Stance && other.Way == way) bad += Mathf.Clamp(1.3f - who.GlobalPosition.DistanceTo(other.GlobalPosition) / 12, 0, 1);
            if (bad < least) (best, least) = (way, bad);
        }

        return best;
    }
}

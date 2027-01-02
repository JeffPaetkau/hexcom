using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Godot;

namespace Hexcom.Game.Soldiers;

public sealed partial class SoldierDemo
{
    /// <summary>
    /// <c>--turns 200000</c>: so many frames worked out for postures put together by chance, among them the awkward ones (half a turn between two ways of
    /// holding it, a target right behind him, a hand on his own shoulder, somebody half way into aiming while he is tense), and what the solver has to say about it.
    /// </summary>
    private static void Turning(int frames)
    {
        var rng = new Random(7);
        float Any(float from, float to) => from + (to - from) * (float)rng.NextDouble();
        float Part() => rng.Next(4) switch { 0 => 0, 1 => 1, _ => Any(0, 1) };
        Vector3 Way() { Vector3 v = new(Any(-1, 1), Any(-1, 1), Any(-1, 1)); return v.LengthSquared() < 1e-3f ? Vector3.Up : v.Normalized(); }
        Quaternion Turned() => new(Way(), rng.Next(4) == 0 ? Mathf.Pi : Any(-3.1f, 3.1f));
        var weapons = Enum.GetValues<WeaponKind>().Select(WeaponSpec.Of).ToArray();
        var said = new Dictionary<string, int>();
        var (solver, weapon, was, body, wrong) = (new PoseSolver(), weapons[0], Postures.Standing(SoldierMood.Combat, weapons[0]), new WholeBody(), 0);
        for (int n = 0; n < frames; n++)
        {
            if (n % 60 == 0) { weapon = weapons[rng.Next(weapons.Length)]; was = Postures.Standing((SoldierMood)rng.Next(3), weapon); solver = new PoseSolver(); }
            Pose p = rng.Next(4) switch
            {
                0 => Postures.Standing((SoldierMood)rng.Next(3), weapon), 1 => Postures.Aiming(rng.Next(2) == 0, Any(-30, 30), weapon),
                2 => Postures.Crouched((SoldierMood)rng.Next(3), weapon), _ => Postures.Walking(rng.Next(2) == 0, SoldierPace.Run, SoldierMood.Combat, weapon),
            };
            p = Pose.Lerp(was, p, Part());
            p.Hip += Way() * Any(0, 40); p.Chest += Way() * Any(0, 60); p.Head += Way() * Any(0, 90);
            p.Aiming = Part(); p.Tense = Part(); p.Supple = Part(); p.RightOn = Part(); p.LeftOn = Part(); p.Slung = rng.Next(5) == 0 ? Part() : 0;
            p.RightHand = Way() * Any(0, 0.7f); p.LeftHand = rng.Next(20) == 0 ? Vector3.Zero : Way() * Any(0, 0.7f);
            p.RightTurn = Turned(); p.LeftTurn = Turned();
            if (rng.Next(6) == 0) p.GunTurn = Turned();
            if (rng.Next(5) == 0)
            {
                // Recorded and turned a little in every frame, as one who falls is.
                p.Body = body; p.Real = Part();
                body.Exact = rng.Next(2); body.Turn(Any(-0.2f, 0.2f)); body.Pelvis = Way() * 0.2f + Vector3.Up;
                for (int i = 0; i < 2; i++) { body.Ankle[i] = Way(); body.Toe[i] = Way(); body.Knee[i] = Way(); body.Hand[i] = Way(); body.Elbow[i] = Way(); }
            }

            Vector3 aim = rng.Next(12) switch { 0 => Vector3.Back, 1 => (Vector3.Up + Vector3.Forward * 1e-3f).Normalized(), _ => (Vector3.Forward + Way() * Any(0, 0.9f)).Normalized() };
            FootState Boot(Vector3 at, float heel) => new() { Ball = new(at.X, Any(-0.2f, 0.2f), at.Z), Yaw = at.Y, Pitch = heel + Any(-20, 40), Flat = Part(), Leans = rng.Next(3) == 0 ? new Quaternion(Way(), Any(-0.5f, 0.5f)) * new Quaternion(Way(), Any(-0.1f, 0.1f)) : null };
            try
            {
                solver.Pace(1 / 60f, rng.Next(3) == 0 ? 1 / 60f : 0);
                solver.Solve(p, Boot(p.FootL, p.HeelL), Boot(p.FootR, p.HeelR), weapon, aim, rng.Next(5) == 0 ? Way() * 2 : Vector3.Zero);
                solver.Settle();
                if (Enumerable.Range(0, Rig.Count).Any(i => !solver.Turns[i].IsFinite() || !solver.Joints[i].IsFinite())) throw new InvalidOperationException("a joint that is nowhere");
            }
            catch (Exception e)
            {
                wrong++;
                string where = $"{e.Message.ReplaceLineEndings(" ")} {string.Join(" < ", Regex.Matches(e.StackTrace ?? "", @"(\w+)\([^\n]*?line (\d+)").Take(2).Select(m => $"{m.Groups[1]} {m.Groups[2]}"))}";
                said[where] = said.GetValueOrDefault(where) + 1;
                solver = new PoseSolver();
            }

            was = p; was.Body = null; was.Real = 0;
        }

        foreach ((string what, int times) in said.OrderByDescending(s => s.Value)) GD.Print($"OUT   {times} times {what}");
        GD.Print($"OUT turns: {frames} frames, {wrong} failed");
        if (wrong > 0) GD.PushError($"{wrong} of {frames} frames could not be worked out");
    }
}

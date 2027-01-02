using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Hexcom.Game.Soldiers;

public partial class SoldierDemo
{
    private static readonly string[] Parts = { "run", "arrive", "hold", "out", "back", "over", "return", "under", "hit" };

    /// <summary>
    /// <c>--falls 1 --cover x --only sweep [--case n] [--part name] [--tell n]</c>: without a picture, men running up to walls of every height at every angle and distance, shooting out from behind
    /// them, changing over, under fire and hit: how fast their boots go, how much anything of them jumps from one frame to the next, and how deep what is in the wall.
    /// </summary>
    private void Sweep()
    {
        int one = (int)Number("case", -1); string part = _args.GetValueOrDefault("part", ""); float tell = Number("tell", 99);
        float[] angles = { -32, -20, -9, 0, 9, 20, 32 }, far = { 0.50f, 0.38f, 0.60f };
        var found = new List<(int Case, string Who, string Part, float Foot, float Leap, string Leaps, float Gun, float Arm, float Leg, float Body, float FootAt, float GunAt, float ArmAt)>();
        var late = new List<float>();
        for (int n = 0; n < 7 * 6 * 3; n++)
        {
            if (one >= 0 && n != one) continue;
            int kind = n / 7 % 6, seed = n / 42; float turn = Mathf.DegToRad(angles[n % 7]), off = far[(seed + n) % 3], high = kind switch { 0 => 0.85f, 1 => 1.0f, 2 => 1.25f, _ => 2.8f };
            Vector3 home = new(0.13f * n, 0, 0.29f * n); Vector2 norm = new(Mathf.Sin(turn), -Mathf.Cos(turn)), way = new(-norm.Y, norm.X);
            // The end of it a little to one side of him, or none.
            float end = kind == 3 ? -1.55f : kind == 4 ? 1.55f : 0;
            Vector2 middle = new Vector2(home.X, home.Z) + norm * (off + 0.15f) + way * end;
            var yard = new Yard();
            yard.Add(middle.X, middle.Y, kind is 3 or 4 ? 4 : 5, 0.30f, high, 0, way.Angle());
            Cover cover = Cover.Side(kind < 3 ? CoverKind.Half : CoverKind.Full, 4, kind == 3 ? Corner.Right : kind == 4 ? Corner.Left : Corner.None);
            Soldier s = Man(yard, n % 2 == 0 ? Faction.Squad : Faction.Enemy, n % 2 == 0 ? (SoldierRole)(n / 2 % 4) : SoldierRole.Trooper, n + 3, home, 0);
            var hexes = new List<Vector3> { home };
            for (int k = 1; k < 7; k++) hexes.Insert(0, hexes[0] + (k % 2 == 0 ? new Vector3(n % 4 < 2 ? HexHigh : -HexHigh, 0, 0.5f) : new Vector3(0, 0, 1)));
            var line = new RunLine(hexes, yard.Depth, (p, room) => Off(yard, p, room));
            float pace = n % 5 == 4 ? 1.9f : 4.2f, there = 0.3f + line.Hexes / pace;
            s.PlaceAt(line.At(0).At, line.At(0).Bearing);
            string who = $"{(kind < 3 ? $"half {high:0.00}" : kind == 3 ? "full right" : kind == 4 ? "full left" : "full")} {angles[n % 7]:0} deg {off:0.00} m pace {pace}";
            float[] from = { 0.5f, there - 0.6f, there + 1.2f, there + 2, there + 4, there + 5.4f, there + 6.9f, there + 8.4f, there + 9.8f, there + 11 };
            Vector3 target = home + new Vector3((n % 3 - 1) * 2.5f, 1.2f, -14); bool fired = false; float outAt = 9;
            var was = new Vector3[Rig.Count]; var v = new Vector3[Rig.Count];
            int now = -1; float foot = 0, leap = 0, gun = -1, arm = -1, leg = -1, body = -1, footAt = 0, gunAt = 0, armAt = 0; string leaps = "";
            for (int f = 0; f < (there + 11) * 60; f++)
            {
                float t = f / 60f; int at = Array.FindLastIndex(from, x => t >= x);
                if (at != now)
                {
                    if (now >= 0) found.Add((n, who, Parts[now], foot, leap, leaps, gun, arm, leg, body, footAt, gunAt, armAt));
                    now = at; foot = leap = 0; gun = arm = leg = body = -1; leaps = "";
                    if (at == 3 && kind != 5) { s.AimAt(target); outAt = t; }
                    if (at == 4) s.LowerWeapon();
                    if (at == 5) s.TakeCover(cover with { Bearing = cover.Bearing + (n % 3) switch { 0 => 90, 1 => 180, _ => -90 }, Kind = CoverKind.None });
                    if (at == 6) s.TakeCover(cover);
                    if (at == 7) { s.Suppressed = true; s.Shy(home + new Vector3(0, 1, -10), 0.9f); }
                    if (at == 8) { s.Suppressed = false; s.Flinch(new Vector3(1, 0, -10), 0.9f, s.ChestPosition + new Vector3(0.12f, 0.1f, 0)); }
                }

                float gone = Mathf.Clamp((t - 0.3f) * pace, 0, line.Hexes); bool goes = t > 0.3f && gone < line.Hexes;
                s.Runs = pace > 3; s.WillStop = line.Hexes - gone < 1.6f ? home : null;
                if (line.Hexes - gone < 1.6f && at < 2) s.TakeCover(cover);
                float speed = gone <= 0 ? 0 : Soldier.Flat(line.At(gone).At - line.At(Mathf.Max(0, gone - pace / 60)).At) * 60;
                s.Move(line.At(gone).At, line.At(gone).Bearing, goes ? speed : 0, false);
                if (s.OnTarget && at == 3 && !fired) { fired = true; late.Add(t - outAt); _ = s.Fire(); }
                s.Advance(1 / 60f);
                for (int i = 0; i < Rig.Count; i++)
                {
                    Vector3 p = s.At(i, Vector3.Zero), goes1 = (p - was[i]) * 60; float jump = (goes1 - v[i]).Length();
                    if (i is Rig.FootL or Rig.FootR && goes1.Length() > foot) (foot, footAt) = (goes1.Length(), t);
                    if (jump > leap) (leap, leaps) = (jump, $"{Rig.Names[i]} {t:0.00}");
                    if (at >= 0 && jump > tell && (part == "" || Parts[at] == part)) GD.Print($"OUT {n} {t:0.00} {Rig.Names[i]} {jump:0.0}: {v[i]} -> {goes1}; {s.Mid()} {s.Gathers} arr {s.Comes:0.00} {s.Pitches}");
                    (was[i], v[i]) = (p, goes1);
                }

                if (at < 0) continue;
                foreach ((string name, Vector3 p) in s.Outline()) See(name, p);
                See("LowerArm.L", s.At(Rig.LowerArmL, Vector3.Zero).Lerp(s.At(Rig.HandL, Vector3.Zero), 0.5f)); See("LowerArm.R", s.At(Rig.LowerArmR, Vector3.Zero).Lerp(s.At(Rig.HandR, Vector3.Zero), 0.5f));
                if (one >= 0 && Parts[at] == part && f % (int)Number("nth", 3) == 0) GD.Print($"OUT {t:0.00} gun {gun * 100:0} arm {arm * 100:0}; {s.Held()} {s.Pitches} {s.Looking} {s.Gives} yaw {s.Rotation.Y:0.00}; {s.HowHeHolds}");

                void See(string name, Vector3 p)
                {
                    float deep = yard.Depth(p);
                    if (name == "Weapon") { if (deep > gun) (gun, gunAt) = (deep, t); }
                    else if (name.Contains("Arm") || name.Contains("Hand") || name.Contains("Fing")) { if (deep > arm) (arm, armAt) = (deep, t); }
                    else if (name.Contains("Thigh") || name.Contains("Shin") || name.Contains("Foot") || name.Contains("Toe")) leg = Mathf.Max(leg, deep);
                    else body = Mathf.Max(body, deep + (name is "Eye" ? 0 : 0.08f));
                }
            }

            found.Add((n, who, Parts[now], foot, leap, leaps, gun, arm, leg, body, footAt, gunAt, armAt));
            s.QueueFree();
        }

        foreach (string p in Parts)
        {
            var all = found.Where(f => f.Part == p).ToList();
            if (all.Count == 0) continue;
            GD.Print($"OUT == {p}: foot {Most(f => f.Foot)}; leap {Most(f => f.Leap)}; cm in the wall: weapon {Most(f => f.Gun * 100)}, arms {Most(f => f.Arm * 100)}, legs {Most(f => f.Leg * 100)}, body {Most(f => f.Body * 100)}; over 3 cm {all.Count(f => Math.Max(f.Gun, Math.Max(f.Arm, Math.Max(f.Leg, f.Body))) > 0.03f)} of {all.Count}");
            foreach (var f in all.OrderByDescending(f => f.Foot).Take(2)) GD.Print($"OUT     foot {f.Foot:0.0} case {f.Case} at {f.FootAt:0.00}: {f.Who}");
            foreach (var f in all.OrderByDescending(f => f.Leap).Take(2)) GD.Print($"OUT     leap {f.Leap:0.0} case {f.Case} {f.Leaps}: {f.Who}");
            foreach (var f in all.OrderByDescending(f => Math.Max(f.Gun, f.Arm)).Take(3)) GD.Print($"OUT     gun {f.Gun * 100:0} at {f.GunAt:0.00} arm {f.Arm * 100:0} at {f.ArmAt:0.00} case {f.Case}: {f.Who}");

            string Most(Func<(int Case, string Who, string Part, float Foot, float Leap, string Leaps, float Gun, float Arm, float Leg, float Body, float FootAt, float GunAt, float ArmAt), float> of)
            {
                var sorted = all.Select(of).OrderBy(x => x).ToList();
                return $"{sorted[sorted.Count / 2]:0.0}/{sorted[(int)(sorted.Count * 0.9f)]:0.0}/{sorted[^1]:0.0}";
            }
        }

        if (late.Count > 0) GD.Print($"OUT on target after {late.Min():0.00}-{late.Max():0.00} s, {late.Count} men");
    }
}

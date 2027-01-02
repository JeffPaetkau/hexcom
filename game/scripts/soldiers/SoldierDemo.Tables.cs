using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Hexcom.Game.Soldiers;

public partial class SoldierDemo
{
    private static readonly (string What, float Until)[] AtTables = { ("sits down", 4), ("sits", 7), ("gets up", 8.2f), ("stands", 9.5f), ("turns", 11), ("aims over it", 13), ("lowers it", 14.5f), ("gets down", 16), ("is up again", 18), ("sits again", 23), ("is hit", 25) };

    /// <summary>
    /// <c>--falls 1 --cover x --only tables [--case n] [--part name] [--shots folder --at 8.0,9.1]</c>: without a picture (or one case with pictures at these moments), men with time on their hands by tables with benches, desks with a chair, couches, bunks and crates, who sit down
    /// or lean there, start up, turn, aim over it and go back to it: how deep a hand, a forearm, the weapon, a leg or the body is in any of it.
    /// </summary>
    private async System.Threading.Tasks.Task Tables()
    {
        int one = (int)Number("case", -1); string part = _args.GetValueOrDefault("part", "");
        string[] kinds = { "table", "desk", "couch", "bunk", "crate" };
        var found = new List<(int Case, string Who, string Part, float Gun, float Arm, float Leg, float Body, string At)>();
        for (int n = 0; n < kinds.Length * 24; n++)
        {
            if (one >= 0 && n != one) continue;
            string kind = kinds[n % kinds.Length]; int k = n / kinds.Length;
            float away = 0.42f + 0.12f * (k % 3), facing = k / 3 % 4 * 90 + (k % 2 == 0 ? 14 : -11), aside = (k % 5 - 2) * 0.22f;
            Vector3 home = new(0.4f * n, 0, 0);
            var yard = new Yard();
            // It stands before him, the long side to him, and he faces whichever way.
            void Put(float x, float z, float w, float d, float low, float high) => yard.Blocks.Add(new Block(new Vector2(home.X + aside + x, home.Z - away - z), Vector2.Right, w / 2, d / 2, low, high));
            switch (kind)
            {
                case "table": Put(0, 0.5f, 2.0f, 1.0f, 0.76f, 0.83f); Put(0, -0.02f, 1.72f, 0.34f, 0.43f, 0.48f); Put(0, 1.02f, 1.72f, 0.34f, 0.43f, 0.48f); Put(-0.64f, 0.5f, 0.2f, 0.5f, 0, 0.8f); Put(0.64f, 0.5f, 0.2f, 0.5f, 0, 0.8f); break;
                case "desk": Put(0, 0.4f, 1.8f, 0.8f, 0.77f, 0.83f); Put(-0.7f, 0.4f, 0.36f, 0.7f, 0, 0.78f); Put(0.7f, 0.4f, 0.36f, 0.7f, 0, 0.78f); Put(0.1f, 0.62f, 0.52f, 0.03f, 0.83f, 1.26f); break;
                case "couch": Put(0, 0.35f, 1.5f, 0.58f, 0.05f, 0.47f); Put(0, 0.72f, 1.9f, 0.22f, 0, 0.83f); Put(-0.86f, 0.42f, 0.17f, 0.8f, 0, 0.6f); Put(0.86f, 0.42f, 0.17f, 0.8f, 0, 0.6f); break;
                case "bunk": Put(0, 0.48f, 1.9f, 0.85f, 0.41f, 0.53f); Put(0, 0.48f, 1.9f, 0.85f, 1.64f, 1.76f); break;
                default: Put(0, 0.5f, 1.3f, 1.0f, 0, 0.9f); break;
            }

            float[] shots = one >= 0 && _view != null && _args.ContainsKey("shots") ? _args["at"].Split(',').Select(a => float.Parse(a, System.Globalization.CultureInfo.InvariantCulture)).ToArray() : Array.Empty<float>();
            if (shots.Length > 0)
                foreach (Block b in yard.Blocks)
                    _stage.AddChild(new MeshInstance3D { Mesh = new BoxMesh { Size = new(b.Along * 2, b.High - b.Low, b.Across * 2) }, Position = new(b.Middle.X, (b.High + b.Low) / 2, b.Middle.Y), MaterialOverride = new StandardMaterial3D { AlbedoColor = new("8a8378"), Roughness = 0.8f } });

            Soldier s = Man(yard, Faction.Enemy, n % 2 == 0 ? SoldierRole.Trooper : SoldierRole.Sentry, n + 3, home, 0);
            bool before = Has("before");
            s.SeatNear = (at, yaw) => Seat.Near(at, yaw, yard.Blocks.Select(b => (b, kind == "bunk"))) is { } seat ? before ? seat with { Edge = seat.Edge - Vector3.Up * 0.03f } : seat : null;
            if (!before) s.Lift = (at, steep) => yard.Blocks.Max(b => b.Lift(at, steep));
            s.PlaceAt(home, facing); s.SetMood(SoldierMood.Relaxed);
            string who = $"{kind} {away:0.00} m, facing {facing:0}, {aside:0.00} aside";
            int now = -1; float gun = -1, arm = -1, leg = -1, body = -1; string where = "";
            for (int f = 0; f < AtTables[^1].Until * 60; f++)
            {
                float t = f / 60f; int at = Array.FindIndex(AtTables, a => t < a.Until);
                if (at != now)
                {
                    if (now >= 0) found.Add((n, who, AtTables[now].What, gun, arm, leg, body, where));
                    now = at; gun = arm = leg = body = -1; where = "";
                    switch (at)
                    {
                        case 2: s.SetMood(k % 2 == 0 ? SoldierMood.Combat : SoldierMood.Alert); break;
                        case 4: facing += k % 2 == 0 ? 130 : -95; break;
                        case 5: s.AimAt(home + new Vector3((k % 3 - 1) * 2, 1.2f, -9)); break;
                        case 6: s.LowerWeapon(); break;
                        case 9: s.SetMood(SoldierMood.Relaxed); break;
                        case 10: s.Flinch(new Vector3(1, 0, -10), 0.9f, s.ChestPosition + new Vector3(0.12f, 0.1f, 0)); break;
                    }
                }

                s.Move(home, facing, 0, at == 7);
                s.Advance(1 / 60f);
                if (shots.Any(x => Mathf.RoundToInt(x * 60) == f))
                {
                    _camera.Fov = 34; _camera.LookAtFromPosition(home + new Vector3(Number("east", 2.2f), 1.55f, -Number("north", 1.2f)), home + new Vector3(0, 0.95f, -0.3f));
                    for (int i = 0; i < 2; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    _view!.GetTexture().GetImage().SaveJpg(System.IO.Path.Combine(_args["shots"], $"{n}{(before ? "before" : "after")}{t:00.00}.jpg"), 0.92f);
                }

                if (f < 20) continue;
                foreach ((string name, Vector3 p) in s.Outline()) See(name, p);
                See("LowerArm.L", s.At(Rig.LowerArmL, Vector3.Zero).Lerp(s.At(Rig.HandL, Vector3.Zero), 0.5f)); See("LowerArm.R", s.At(Rig.LowerArmR, Vector3.Zero).Lerp(s.At(Rig.HandR, Vector3.Zero), 0.5f));
                if (one >= 0 && f % (int)Number("nth", 6) == 0 && (part == "" || part == AtTables[at].What)) GD.Print($"OUT {t:0.00} gun {gun * 100:0} arm {arm * 100:0} leg {leg * 100:0} body {body * 100:0}; {where}; {s.Doing} {s.Held()} {s.Room}");

                void See(string name, Vector3 p)
                {
                    float deep = yard.Depth(p); string told = $"{name} {deep * 100:0} at {t:0.00}";
                    if (name == "Weapon") { if (deep > gun) { gun = deep; if (deep > 0.01f) where = told; } }
                    else if (name.Contains("Arm") || name.Contains("Hand") || name.Contains("Fing")) { if (deep > arm) { arm = deep; if (deep > 0) where = told; } }
                    else if (name.Contains("Thigh") || name.Contains("Shin") || name.Contains("Foot") || name.Contains("Toe")) leg = Mathf.Max(leg, deep);
                    else body = Mathf.Max(body, deep);
                }
            }

            found.Add((n, who, AtTables[now].What, gun, arm, leg, body, where));
            s.QueueFree();
        }

        // A hand's breadth for a moment nobody sees; more, or in more of them, is what it was before.
        int deep = found.Count(f => Math.Max(f.Gun, f.Arm) > 0.07f || f.Body > 0.05f), some = found.Count(f => Math.Max(f.Gun, f.Arm) > 0.01f);
        GD.Print($"OUT tables: {found.Count} times, {some} with a hand or the weapon in it, {deep} failed");
        if (deep > 0 || some > 25) GD.PushError($"hands or weapons in the furniture: {some} times, {deep} of them deep");
        foreach ((string what, _) in AtTables)
        {
            var all = found.Where(f => f.Part == what).ToList();
            if (all.Count == 0) continue;
            GD.Print($"OUT == {what}: cm in the furniture: weapon {Most(f => f.Gun)}, arms {Most(f => f.Arm)}, legs {Most(f => f.Leg)}, body {Most(f => f.Body)}; hand or weapon over 1 cm {all.Count(f => Math.Max(f.Gun, f.Arm) > 0.01f)}, legs or body over 3 cm {all.Count(f => Math.Max(f.Leg, f.Body) > 0.03f)} of {all.Count}");
            foreach (var f in all.Where(f => Math.Max(f.Gun, f.Arm) > 0.01f).OrderByDescending(f => Math.Max(f.Gun, f.Arm)).Take(4)) GD.Print($"OUT     {f.At} case {f.Case}: {f.Who}");
            foreach (var f in all.Where(f => Math.Max(f.Leg, f.Body) > 0.03f).OrderByDescending(f => Math.Max(f.Leg, f.Body)).Take(2)) GD.Print($"OUT     legs {f.Leg * 100:0} body {f.Body * 100:0} case {f.Case}: {f.Who}");

            string Most(Func<(int Case, string Who, string Part, float Gun, float Arm, float Leg, float Body, string At), float> of)
            {
                var sorted = all.Select(f => of(f) * 100).OrderBy(x => x).ToList();
                return $"{sorted[sorted.Count / 2]:0}/{sorted[(int)(sorted.Count * 0.9f)]:0}/{sorted[^1]:0}";
            }
        }
    }
}

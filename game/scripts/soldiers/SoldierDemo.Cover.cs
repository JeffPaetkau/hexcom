using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Hexcom.Game.Soldiers;

public partial class SoldierDemo
{
    private sealed record Part(string Name, Vector2 Hex, Cover Cover, Faction Side, SoldierRole Role, bool Low = false);

    private static readonly float HexHigh = Mathf.Sqrt(3) / 2;

    /// <summary>The middle of a hex by its column and row, as the rules have them: a metre apart, north along a side.</summary>
    private static Vector3 Middle(float q, float r) => new(HexHigh * q, 0, r + q / 2);

    /// <summary>A yard with things to hide behind: a house corner, a wall as high as a man with two ends, barriers a metre high, a crate, a low wall at an angle.</summary>
    private static Yard Place()
    {
        var y = new Yard();
        y.Add(-6.2f, -0.62f, 3.6f, 0.25f, 2.8f);            // a tall wall, ends at x -8.0 and -4.4
        y.Add(0.0f, -0.60f, 2.6f, 0.35f, 1.0f);             // a concrete barrier
        y.Add(4.2f, -0.68f, 1.2f, 0.9f, 1.25f);             // a crate
        y.Add(7.6f, -0.85f, 2.6f, 0.30f, 0.85f, 0, 0.30f);  // a low wall at an angle
        y.Add(-3.0f, 5.35f, 2.4f, 0.30f, 1.05f);            // something to vault
        y.Add(2.2f, 4.2f, 0.8f, 0.8f, 1.5f);                // in the way of whoever runs
        y.Add(0.4f, 6.3f, 0.8f, 0.8f, 1.5f);
        return y;
    }

    /// <summary>As <c>Solids.Away</c>, for the yard.</summary>
    private static Vector3 Off(Yard yard, Vector3 at, float room)
    {
        Vector2 start = new(at.X, at.Z), now = start;
        for (int turn = 0; turn < 10; turn++)
        {
            Vector2 push = Vector2.Zero;
            foreach (Block b in yard.Blocks)
            {
                if (b.High < at.Y + 0.3f) continue;
                Vector2 off = now - b.Middle, across = new(b.Way.Y, -b.Way.X), own = new(off.Dot(b.Way), off.Dot(across)), near = new(Mathf.Clamp(own.X, -b.Along, b.Along), Mathf.Clamp(own.Y, -b.Across, b.Across)), gap = own - near;
                float far = gap.Length();
                if (far >= room) continue;
                if (far < 1e-4f) { gap = new Vector2(0, own.Y < 0 ? -1 : 1); far = Math.Abs(own.Y) - b.Across; } else gap /= far;
                push += (b.Way * gap.X + across * gap.Y) * (room - far);
            }

            if (push.LengthSquared() < 1e-6f) break;
            now += push * 0.4f;
        }

        Vector2 by = (now - start).LimitLength(0.25f);
        return new Vector3(by.X, 0, by.Y);
    }

    private Soldier Man(Yard yard, Faction side, SoldierRole role, int seed, Vector3 at, float bearing)
    {
        Soldier s = Soldier.Create(side == Faction.Squad ? SoldierLook.Squad(role) : new SoldierLook(side, role) { Seed = seed, Variant = seed });
        s.ByHand = true; s.Barrier = s.Solid = yard.Depth; s.Away = (p, room) => Off(yard, p, room); s.Things = _ => yard.Blocks; s.Lie = _ => 0;
        _stage.AddChild(s); s.SetMood(SoldierMood.Combat); s.PlaceAt(at, bearing);
        return s;
    }

    /// <summary>What a man does wrong from one frame to the next, summed up.</summary>
    private sealed class Watched
    {
        private readonly Soldier _s; private readonly Yard _yard; private readonly Vector3[] _at = new Vector3[Rig.Count], _v = new Vector3[Rig.Count]; private readonly Vector3?[] _stood = new Vector3?[2];
        private int _frames;
        public float Tell = 99;
        public float Deep, Slid, Hand, Leap, DeepAt, LeapAt, HandAt, SlidAt; public string DeepPart = "", LeapPart = "";

        public Watched(Soldier s, Yard yard) { _s = s; _yard = yard; }

        public void Look(float t)
        {
            foreach ((string part, Vector3 at) in _s.Outline())
            {
                float deep = _yard.Depth(at) + (part is "Pelvis" or "Chest" or "Head" ? 0.08f : 0);
                if (deep > Deep && _frames > 80) (Deep, DeepAt, DeepPart) = (deep, t, part);
            }

            for (int i = 0; i < Rig.Count; i++)
            {
                Vector3 now = _s.At(i, Vector3.Zero), v = (now - _at[i]) * 60;
                if (_frames > 80 && (v - _v[i]).Length() > Leap) (Leap, LeapAt, LeapPart) = ((v - _v[i]).Length(), t, Rig.Names[i]);
                if (_frames > 80 && (v - _v[i]).Length() > Tell) GD.Print($"LEAP {t:0.00} {Rig.Names[i]} {(v - _v[i]).Length():0} m/s: was {_v[i]} now {v}; {_s.Mid()} {_s.Gathers} arrive {_s.Comes:0.00} at {_s.GlobalPosition}");
                (_at[i], _v[i]) = (now, v);
            }

            for (int side = 0; side < 2; side++)
            {
                Vector3? sole = _s.Sole(side);
                if (sole is { } at && _stood[side] is { } set && Soldier.Flat(at - set) is var slid && slid > Slid) (Slid, SlidAt) = (slid, t);
                if (sole == null) _stood[side] = null; else _stood[side] ??= sole;
            }

            float hand = _s.Errors().Hand;
            if (hand > Hand) (Hand, HandAt) = (hand, t);
            _frames++;
        }

        public override string ToString() => $"deepest {Deep * 100:0} cm ({DeepPart} at {DeepAt:0.0}), slid {Slid * 100:0.0} cm at {SlidAt:0.0}, hand off {Hand * 100:0.0} cm at {HandAt:0.0}, greatest leap {Leap:0.0} m/s ({LeapPart} at {LeapAt:0.0})";
    }

    /// <summary>
    /// <c>--falls 1 --cover FOLDER [--only still|shots|change|runs|walks|over|under|hits] [--every 4] [--from s] [--till s] [--who 0,3] [--cams top,a,b]</c>: men in cover, shooting out of it, changing over and running
    /// from one to the next; from the game's camera, twenty metres off and fifty degrees down, and from near by.
    /// </summary>
    private async System.Threading.Tasks.Task Covered()
    {
        string only = _args.GetValueOrDefault("only", "still"), folder = _args["cover"];
        if (only == "sweep") { Sweep(); return; }
        if (only == "tables") { await Tables(); return; }
        bool drawn = _view != null && DisplayServer.GetName() != "headless";
        Yard yard = Place();
        foreach (Block b in yard.Blocks)
            _stage.AddChild(new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(b.Along * 2, b.High - b.Low, b.Across * 2) }, Rotation = new Vector3(0, -b.Way.Angle(), 0), Position = new Vector3(b.Middle.X, (b.High + b.Low) / 2, b.Middle.Y),
                MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.46f, 0.45f, 0.43f), Roughness = 0.9f },
            });

        var sun = new DirectionalLight3D { LightColor = new Color(1.0f, 0.93f, 0.82f), LightEnergy = 2.3f, ShadowEnabled = true, DirectionalShadowMaxDistance = 60 };
        _stage.AddChild(sun); sun.LookAtFromPosition(new Vector3(-9, 13, 8), Vector3.Zero);

        // Who stands where: the hex, and the side of it that the thing is on.
        var parts = new List<(Vector3 At, Cover Cover, SoldierRole Role, bool Low)>
        {
            (Middle(-5, 2.5f), Cover.Side(CoverKind.Full, 4, Corner.Right), SoldierRole.Scout, false),
            (Middle(-9, 4.5f), Cover.Side(CoverKind.Full, 4, Corner.Left), SoldierRole.Leader, false),
            (Middle(-7, 3.5f), Cover.Side(CoverKind.Full, 4), SoldierRole.Gunner, false),
            (Middle(-1, 0.5f), Cover.Side(CoverKind.Half, 4), SoldierRole.Scout, false),
            (Middle(1, -0.5f), Cover.Side(CoverKind.Half, 4), SoldierRole.Scout, false),
            (Middle(5, -2.5f), Cover.Side(CoverKind.Half, 4), SoldierRole.Leader, false),
            (Middle(9, -5.0f) + new Vector3(-0.1f, 0, 0.3f), Cover.Side(CoverKind.Half, 4), SoldierRole.Gunner, false),
            (Middle(3, -0.5f), Cover.Side(CoverKind.None, 4), SoldierRole.Scout, false),
        };
        var men = parts.Select((p, i) => { Soldier s = Man(yard, i % 3 == 2 ? Faction.Enemy : Faction.Squad, i % 3 == 2 ? SoldierRole.Trooper : p.Role, i + 3, p.At, only is "runs" or "walks" ? 0 : p.Cover.Bearing); return s; }).ToList();
        var watched = men.Select(m => new Watched(m, yard) { Tell = Number("tell", 99) }).ToList();
        var lines = new RunLine?[men.Count]; var starts = new float[men.Count]; var paces = new float[men.Count];
        if (only is "runs" or "walks")
        {
            for (int i = 0; i < men.Count; i++)
            {
                // Hexes to and fro towards it, from eight metres off.
                var hexes = new List<Vector3> { parts[i].At };
                for (int k = 1; k < 9; k++) hexes.Insert(0, hexes[0] + (k % 2 == 0 ? new Vector3(i % 2 == 0 ? -HexHigh : HexHigh, 0, 0.5f) : new Vector3(0, 0, 1)));
                lines[i] = new RunLine(hexes, yard.Depth, (p, room) => Off(yard, p, room)); starts[i] = 0.5f + 0.35f * i; paces[i] = only == "walks" ? (i % 2 == 1 ? 1.1f : 1.5f) : i == 4 ? 1.9f : 4.2f;
                float off = 0, bent = 0, least = 9, slow = 9, fast = 0; Vector3 last = hexes[0], way = Vector3.Zero;
                for (float h = 0.1f; h <= lines[i]!.Hexes; h += 0.1f)
                {
                    Vector3 p = lines[i]!.At(h).At, goes = p - last; int near = (int)h; off = Mathf.Max(off, Soldier.Flat(p - hexes[near].Lerp(hexes[Math.Min(near + 1, hexes.Count - 1)], h - near)));
                    if (way != Vector3.Zero) bent = Mathf.Max(bent, Mathf.RadToDeg(goes.AngleTo(way))); way = goes; last = p; least = Mathf.Min(least, -yard.Depth(p + Vector3.Up)); slow = Mathf.Min(slow, goes.Length() * 10); fast = Mathf.Max(fast, goes.Length() * 10);
                }

                GD.Print($"RUNLINE {i}: off the hexes {off:0.00}, turns {bent:0} degrees in a tenth, {least:0.00} from anything, {slow:0.00}-{fast:0.00} m a hex");
                men[i].PlaceAt(hexes[0], lines[i]!.At(0).Bearing);
            }
        }
        else if (only != "over") for (int i = 0; i < men.Count; i++) men[i].TakeCover(parts[i].Cover);

        // Over the low wall on his way, and on into cover at the barrier.
        RunLine? before = null, after = null; Vector3 up = new(-3.2f, 0, 5.95f), over = new(-3.2f, 0, 4.75f);
        if (only == "over")
        {
            before = new RunLine(new[] { new Vector3(-5.8f, 0, 10.3f), new(-4.93f, 0, 9.8f), new(-4.93f, 0, 8.8f), new(-4.07f, 0, 8.3f), new(-4.07f, 0, 7.3f), new(-3.2f, 0, 6.8f), up }, yard.Depth, (p, room) => Off(yard, p, room));
            after = new RunLine(new[] { over, new(-3.2f, 0, 3.75f), new(-2.33f, 0, 3.25f), new(-2.33f, 0, 2.25f), new(-1.6f, 0, 1.5f), new(-1.6f, 0, 0.5f), parts[3].At }, yard.Depth, (p, room) => Off(yard, p, room));
            men[3].PlaceAt(before.At(0).At, before.At(0).Bearing);
        }

        float till = Number("till", only == "still" ? 12 : 9), from = Number("from", only == "still" ? 3 : 0); int every = (int)Number("every", 4);
        int[] whom = _args.TryGetValue("who", out string? some) ? some.Split(',').Select(int.Parse).ToArray() : Array.Empty<int>();
        for (int f = 0; f < till * 60; f++)
        {
            float t = f / 60f;
            for (int i = 0; i < men.Count; i++)
            {
                Soldier s = men[i];
                if (lines[i] is { } line)
                {
                    float gone = Mathf.Clamp((t - starts[i]) * paces[i], 0, line.Hexes); bool goes = t > starts[i] && gone < line.Hexes;
                    (Vector3 at, float bearing) = line.At(gone);
                    s.Runs = paces[i] > 3; s.WillStop = line.Hexes - gone < 1.6f ? line.At(line.Hexes).At : null;
                    if (line.Hexes - gone < 1.6f) s.TakeCover(parts[i].Cover);
                    float pace = gone <= 0 ? 0 : Soldier.Flat(line.At(gone).At - line.At(Mathf.Max(0, gone - paces[i] / 60)).At) * 60;
                    s.Move(at, bearing, goes ? pace : 0, only == "walks" && i % 2 == 1);
                }
                else if (only == "over" && i == 3)
                {
                    float a = (t - 1) * 3.9f, b = (t - 1 - before!.Hexes / 3.9f) / 1.5f, c = (t - 1 - before.Hexes / 3.9f - 1.5f) * 3.9f;
                    s.Runs = true;
                    if (b is > 0 and < 1.012f) { s.Move(up.Lerp(over, Mathf.Min(1, b)), 0, 0.8f, false); s.MoveOver(up, over, 1.05f, 0.5f, 0.3f, 9, Mathf.Min(1, b)); }
                    else if (b <= 0) s.Move(before.At(a).At, before.At(a).Bearing, a > 0 ? 3.6f : 0, false);
                    else
                    {
                        s.WillStop = after!.Hexes - c < 1.6f ? after.At(99).At : null; if (after.Hexes - c < 1.6f) s.TakeCover(parts[i].Cover);
                        s.Move(after.At(c).At, after.At(c).Bearing, c < after.Hexes ? 3.6f : 0, false);
                    }
                }
                else s.Move(parts[i].At, parts[i].Cover.Bearing, 0, parts[i].Low);

                // The one in the middle of the tall wall has no end of it to shoot past.
                if (only == "shots" && i != 2)
                {
                    float own = t - 2 - 0.5f * i;
                    Vector3 target = new(parts[i].At.X * 0.4f + (i == 0 ? 1.5f : 0), 1.2f, -14);
                    if (own is >= 0 and < 1 / 60f) { s.ShootsIn = null; s.AimAt(target); }
                    if (s.OnTarget && own is > 0 and < 3 && starts[i] == 0) { GD.Print($"OUT {i} {parts[i].Cover.Kind} on target after {own:0.00} s, muzzle {s.MuzzlePosition.Y:0.00} up, {s.HowHeHolds}"); starts[i] = t; _ = s.Fire(); parts[i] = parts[i] with { Role = parts[i].Role }; s.ShootsIn = null; }
                    if (own is >= 3 and < 3 + 1 / 60f) s.LowerWeapon();
                }

                if (only == "change" && f == 180) s.TakeCover(parts[i].Cover with { Bearing = parts[i].Cover.Bearing + (i % 2 == 0 ? 90 : 180), Kind = CoverKind.None });
                if (only == "change" && f == 360) s.TakeCover(parts[i].Cover);
                if (only == "hits")
                {
                    // Past him, into his shoulder, and the last one.
                    int at = f - 60 - 17 * i; Vector3 from1 = parts[i].At + new Vector3(3 - i, 1.4f, -18);
                    if (at == 0) s.Shy(from1, 1);
                    if (at == 110) { s.Flinch(from1 - s.GlobalPosition, 0.9f, s.ChestPosition + new Vector3(0.12f, 0.1f, 0)); s.Bleed(from1, s.ChestPosition, 0.075f, 3); }
                    if (at == 240) { Vector3 chest = s.ChestPosition; s.Bleed(from1, chest, 0.13f, 14); _ = s.Die(new Wound(from1, chest + new Vector3(0.05f, 0.05f, 0), 0), i); }
                }

                if (only == "under") { s.Suppressed = t is > 2 and < 6; if (f is 130 or 190 or 260) s.Shy(s.GlobalPosition + new Vector3(0, 1, -10), 0.8f); }
                s.Advance(1 / 60f);
                watched[i].Look(t);
                if (i == (int)Number("trace", -1) && t >= Number("since", 0) && t < Number("since", 0) + 0.4f) GD.Print($"LEAP {t:0.00} {s.Pitches} {s.Looking} elbow {s.At(Rig.LowerArmL, Vector3.Zero)} {yard.Depth(s.At(Rig.LowerArmL, Vector3.Zero)) * 100:0} hand {s.At(Rig.HandL, Vector3.Zero)} shoulder {s.At(Rig.UpperArmL, Vector3.Zero)}");
            }

            if (f == (int)(till * 60) - 1 || only == "still" && f == 120) for (int i = 0; i < men.Count; i++) GD.Print($"COVER {i}: {men[i].HowHeHolds}; {watched[i]}");
            if (!drawn || t < from || f % every != 0) continue;
            var cameras = new List<(string, Vector3, Vector3, float)>();
            Vector3 down = new(0, 20 * Mathf.Sin(Mathf.DegToRad(50)), 20 * Mathf.Cos(Mathf.DegToRad(50)));
            if (whom.Length == 0) cameras.Add(("top", new Vector3(0.3f, 0, Number("south", 0)) + down, new Vector3(0.3f, 0.6f, Number("south", 0)), Number("fov", 31)));
            foreach (int who in whom)
            {
                Vector3 at = lines[who] != null || only == "over" ? men[who].GlobalPosition : parts[who].At;
                cameras.Add((who + "top", at + down, at + Vector3.Up * 0.6f, 16f));
                cameras.Add((who + "a", at + new Vector3(1.9f, 1.75f, 2.6f), at + Vector3.Up * 0.75f, 42f));
                cameras.Add((who + "b", at + new Vector3(-2.2f, 1.5f, 2.2f), at + Vector3.Up * 0.75f, 42f));
                cameras.Add((who + "s", at + new Vector3(3.6f, 1.1f, 0.1f), at + Vector3.Up * 0.85f, 38f));
            }

            foreach ((string name, Vector3 cam, Vector3 to, float fov) in cameras)
            {
                if (_args.TryGetValue("cams", out string? cams) && !cams.Split(',').Any(name.EndsWith)) continue;
                _camera.Fov = fov; _camera.LookAtFromPosition(cam, to);
                for (int k = 0; k < 2; k++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                string place = System.IO.Path.Combine(folder, only + name);
                System.IO.Directory.CreateDirectory(place);
                _view!.GetTexture().GetImage().SaveJpg(System.IO.Path.Combine(place, $"{f:0000}.jpg"), 0.9f);
            }
        }
    }
}

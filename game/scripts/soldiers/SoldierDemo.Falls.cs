using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Godot;

namespace Hexcom.Game.Soldiers;

/// <summary><c>--falls</c>: two hundred men go down, on their feet and on a knee, walking, leaning, on a wall, in a doorway, on a tower; and what is wrong with any of them in numbers. <c>--write FILE</c> keeps them for stick figures.</summary>
public partial class SoldierDemo
{
    private static readonly string[] Falling = { "stands", "kneels", "aims", "aims low", "walks", "runs", "relaxed", "leans", "vaults", "wall behind", "wall before", "doorway", "crate", "tower", "slope", "blast", "blast low", "creeps", "lies found", "corner" };

    private sealed class Yard
    {
        public readonly List<Block> Blocks = new();
        public Func<Vector3, float> Ground = _ => 0;

        public void Add(float x, float z, float wide, float deep, float high, float low = 0, float turn = 0) => Blocks.Add(new Block(new Vector2(x, z), Vector2.Right.Rotated(turn), wide / 2, deep / 2, low, high));

        public float Depth(Vector3 at)
        {
            float deepest = -0.6f;
            foreach (Block b in Blocks)
            {
                Vector2 off = new Vector2(at.X, at.Z) - b.Middle;
                float depth = Math.Min(b.Along - Math.Abs(off.Dot(b.Way)), b.Across - Math.Abs(off.Cross(b.Way)));
                deepest = Math.Max(deepest, Math.Min(depth, Math.Min(b.High - at.Y, at.Y - b.Low + (b.Low > 1.3f ? 0 : 0.3f))));
            }

            return deepest;
        }
    }

    private Soldier Fallen(int n, out Yard yard, out string what, out Wound wound)
    {
        var luck = new RandomNumberGenerator { Seed = (ulong)(n * 7717 + 13) };
        what = Has("only") ? _args["only"] : Falling[n % Falling.Length];
        yard = new Yard();
        Yard y = yard;
        switch (what)
        {
            case "wall behind": y.Add(0, 0.55f, 5, 0.3f, 2.8f); break;
            case "wall before": y.Add(0, -0.62f, 5, 0.3f, 2.8f); break;
            case "doorway": y.Add(-2.05f, 0, 3, 0.25f, 2.8f); y.Add(2.05f, 0, 3, 0.25f, 2.8f); break;
            case "crate": y.Add(-0.95f, -0.2f, 1.0f, 1.0f, 0.9f, 0, 0.3f); break;
            case "corner": y.Add(0.7f, 0, 0.3f, 4, 2.8f); y.Add(-1, 0.6f, 3.2f, 0.3f, 2.8f); break;
            case "leans": y.Add(-1.6f, -0.55f, 3.2f, 0.3f, 2.8f); break;
            case "vaults": y.Add(0, -1f, 5, 0.25f, 1.2f); break;
            case "tower":
                y.Ground = at => Mathf.Abs(at.X) < 1.7f && Mathf.Abs(at.Z) < 1.7f ? 0 : -4;
                y.Add(0, 1.65f, 3.4f, 0.12f, 1.0f); y.Add(1.65f, 0, 0.12f, 3.4f, 1.0f); y.Add(-1.65f, 0, 0.12f, 3.4f, 1.0f); y.Add(-1.1f, -1.65f, 1.2f, 0.12f, 1.0f); y.Add(1.1f, -1.65f, 1.2f, 0.12f, 1.0f);
                break;
            case "slope": y.Ground = at => 0.28f * at.X - 0.1f * at.Z; break;
        }

        Soldier s = Soldier.Create(new SoldierLook(n % 3 == 0 ? Faction.Squad : Faction.Enemy, n % 3 == 0 ? (SoldierRole)(n / 3 % 4) : new[] { SoldierRole.Sentry, SoldierRole.Trooper, SoldierRole.Officer, SoldierRole.Patrolman }[n % 4]) { Seed = n, Variant = n });
        s.ByHand = true;
        s.Barrier = s.Solid = y.Depth; s.Lie = y.Ground; s.Ground = y.Ground; s.Things = _ => y.Blocks;
        _stage.AddChild(s);
        var at = new Vector3(what == "leans" ? 0.35f : what == "tower" ? luck.RandfRange(-0.6f, 0.6f) : 0, 0, what == "tower" ? luck.RandfRange(-0.8f, 0.5f) : 0);
        at.Y = y.Ground(at);
        s.PlaceAt(at, what is "crate" or "stands" ? luck.RandfRange(-180, 180) : 0);
        s.SetMood(what == "relaxed" ? SoldierMood.Relaxed : SoldierMood.Alert);
        bool low = what is "kneels" or "aims low" or "blast low" or "creeps" || what is "wall behind" or "doorway" or "crate" or "tower" && n % 2 == 1;
        if (low) { s.Instant = true; _ = s.SetStance(SoldierStance.Crouched); s.Instant = false; }
        for (int f = 0; f < 60 + n % 50; f++) s.Advance(1 / 60f);
        Vector3 ahead = s.GlobalPosition - s.GlobalBasis.Z * 15 + Vector3.Up * 1.3f;
        if (what is "aims" or "aims low" or "tower") { s.AimAt(ahead); for (int f = 0; f < 50; f++) s.Advance(1 / 60f); }
        if (what == "leans") { s.LeanAt(new Vector3(0.2f, 1.2f, -14), new Vector3(0.45f, 1.62f, -0.4f)); for (int f = 0; f < 80; f++) s.Advance(1 / 60f); }
        if (what is "walks" or "runs" or "creeps")
        {
            float pace = what == "runs" ? 4.2f : what == "walks" ? 1.6f : 1.1f;
            for (int f = 0; f < 60 + n % 23; f++) { at += Vector3.Forward * pace / 60; s.Move(at, 0, pace, low); s.Advance(1 / 60f); }
        }

        if (what == "vaults") { _ = s.Vault(new Vector3(0, 0, -2), 1.2f, 0.25f); for (int f = 0; f < 34 + n % 31; f++) s.Advance(1 / 60f); }
        Vector3 chest = s.ChestPosition;
        Vector3 from = chest + new Vector3(0, 0, -20).Rotated(Vector3.Up, what is "leans" ? luck.RandfRange(-0.2f, 0.2f) : luck.RandfRange(-Mathf.Pi, Mathf.Pi));
        // Where the rules hit: mostly the trunk, now and then the head or a leg.
        float part = luck.Randf();
        Vector3 hit = part < 0.16f ? s.EyePosition : part < 0.34f ? s.ChestPosition.Lerp(s.GlobalPosition, 0.72f) + s.GlobalBasis.X * (n % 2 == 0 ? 0.12f : -0.12f) : part < 0.58f ? s.ChestPosition + Vector3.Down * 0.33f : chest + s.GlobalBasis.X * luck.RandfRange(-0.2f, 0.2f);
        wound = new Wound(what.StartsWith("blast") ? chest + (from - chest).Normalized() * luck.RandfRange(1, 3) + Vector3.Down : from, what.StartsWith("blast") ? null : hit, what.StartsWith("blast") ? luck.RandfRange(0.4f, 1) : 0);
        return s;
    }

    /// <summary><c>--falls --film FOLDER --which 0,8,…</c>: twelve moments of each, from near by and from where one plays.</summary>
    private async System.Threading.Tasks.Task FilmFalls()
    {
        System.IO.Directory.CreateDirectory(_args["film"]);
        float[] moments = { 0, 0.1f, 0.2f, 0.3f, 0.4f, 0.5f, 0.62f, 0.75f, 0.9f, 1.1f, 1.5f, 2.6f };
        foreach (int n in _args["which"].Split(',').Select(int.Parse))
        {
            Soldier s = Fallen(n, out Yard yard, out string what, out Wound wound);
            var walls = yard.Blocks.Select(b => new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(b.Along * 2, Mathf.Min(b.High, 1.25f) - b.Low, b.Across * 2) }, Rotation = new Vector3(0, -b.Way.Angle(), 0), Position = new Vector3(b.Middle.X, (Mathf.Min(b.High, 1.25f) + b.Low) / 2, b.Middle.Y),
                MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(0.35f, 0.36f, 0.38f), Roughness = 0.9f },
            }).ToList();
            foreach (var w in walls) _stage.AddChild(w);
            Vector3 at = s.GlobalPosition;
            Vector2I size = _view!.Size, tile = new(size.X / 2, size.Y / 2);
            Image sheet = Image.CreateEmpty(tile.X * 12, tile.Y * 2, false, Image.Format.Rgb8);
            s.Bleed(wound.From, wound.At, 0.13f, 14);
            _ = s.Die(wound, n);
            float now = 0;
            for (int i = 0; i < 12; i++)
            {
                while (now < moments[i] - 1e-4f) { s.Advance(1 / 60f); now += 1 / 60f; }
                for (int row = 0; row < 2; row++)
                {
                    float bearing = Number("bearing", 50 + n * 37 % 80), up = row == 0 ? 26 : 55;
                    Vector3 way = new Basis(Vector3.Up, -Mathf.DegToRad(bearing)) * new Basis(Vector3.Right, Mathf.DegToRad(up)) * Vector3.Forward, focus = at + Vector3.Up * (row == 0 ? 0.55f : 0.4f);
                    _camera.Fov = row == 0 ? 26 : 22;
                    _camera.LookAtFromPosition(focus + way * (row == 0 ? 6 : 17), focus);
                    for (int k = 0; k < (i == 0 && row == 0 ? 6 : 2); k++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    Image picture = _view.GetTexture().GetImage();
                    picture.Convert(Image.Format.Rgb8);
                    picture.Resize(tile.X, tile.Y, Image.Interpolation.Lanczos);
                    sheet.BlitRect(picture, new Rect2I(Vector2I.Zero, tile), new Vector2I(i * tile.X, row * tile.Y));
                }
            }

            sheet.SavePng(System.IO.Path.Combine(_args["film"], $"f{n:000}.png"));
            GD.Print($"filmed {n} {what} {s.Fell?.Story}");
            s.QueueFree();
            foreach (var w in walls) w.QueueFree();
        }
    }

    /// <summary><c>--falls --holds FOLDER</c>: one of ours and one of theirs, how each holds his rifle, from the left front and from behind his right shoulder.</summary>
    private async System.Threading.Tasks.Task Holds()
    {
        System.IO.Directory.CreateDirectory(_args["holds"]);
        string only = _args.GetValueOrDefault("only", "");
        foreach (bool ours in new[] { true, false })
        foreach (string what in new[] { "aim", "aimup", "aimdown", "lowaim", "ready", "lowready", "wary", "low", "short", "mag1", "mag2", "mag3", "mag4", "mag5" })
        {
            if (only != "" && !only.Split(',').Contains(what)) continue;
            Soldier s = Soldier.Create(ours ? SoldierLook.Squad(SoldierRole.Scout) : new SoldierLook(Faction.Enemy, SoldierRole.Trooper) { Seed = 1, Variant = 1 });
            _stage.AddChild(s); s.ByHand = true; s.PlaceAt(Vector3.Zero, 0); s.SetMood(what == "wary" ? SoldierMood.Wary : SoldierMood.Alert); s.Barrier = _ => -0.6f;
            if (what.StartsWith("low") && what != "low") { s.Instant = true; _ = s.SetStance(SoldierStance.Crouched); s.Instant = false; }
            if (what.Contains("aim")) s.AimAt(new Vector3(0, what == "aimup" ? 9 : what == "aimdown" ? -6 : 1.4f, -15));
            if (what == "low") { s.Edge = 0.4f; s.Others = _ => -0.6f; }
            if (what == "short") { s.Crowded = 1; s.AimAt(new Vector3(0, 1.3f, -15)); s.Others = at => 0.17f - at.DistanceTo(new Vector3(0, at.Y, -0.75f)); s.WillShoot(9); }
            for (int f = 0; f < 120; f++) s.Advance(1 / 60f);
            if (what.StartsWith("mag"))
            {
                s.Reload();
                float till = new[] { 0.42f, 0.60f, 1.10f, 1.58f, 2.04f }[what[3] - '1'];
                for (int f = 0; f < till * 60; f++) s.Advance(1 / 60f);
            }

            GD.Print($"HOLD {(ours ? "ours" : "theirs")} {what}: {s.HowHeAims()} hands {s.Errors().Hand * 100:0.0} cm off");
            if (_view == null || DisplayServer.GetName() == "headless") { s.Free(); continue; }
            float at0 = what.StartsWith("low") && what != "low" ? 0.95f : 1.35f;
            foreach ((string name, Vector3 from, Vector3 to) in new[] { ("a", new Vector3(-1.5f, at0 + 0.15f, -1.25f), new Vector3(0, at0, -0.15f)), ("b", new Vector3(1.6f, at0 + 0.25f, 0.35f), new Vector3(0, at0, -0.2f)) })
            {
                _camera.Fov = 34; _camera.LookAtFromPosition(from, to);
                for (int k = 0; k < 4; k++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                _view.GetTexture().GetImage().SaveJpg(System.IO.Path.Combine(_args["holds"], $"{(ours ? "o" : "t")}-{what}-{name}.jpg"), 0.93f);
            }

            s.Free();
        }
    }

    /// <summary><c>--falls --quiet FOLDER [--only knife,cough,...]</c>: what is done quietly, each from behind the man who does it and from the side; a line for every tenth of a second.</summary>
    private async System.Threading.Tasks.Task Quietly()
    {
        string only = _args.GetValueOrDefault("only", "");
        foreach ((string what, float till) in new[] { ("knife", 5.5f), ("cough", 3.6f), ("stare", 2.4f), ("toss", 1.8f), ("faint", 3.2f) })
        {
            if (only != "" && !only.Split(',').Contains(what)) continue;
            Soldier Man(bool ours, float z)
            {
                Soldier s = Soldier.Create(ours ? SoldierLook.Squad(SoldierRole.Scout) : new SoldierLook(Faction.Enemy, SoldierRole.Trooper) { Seed = 1, Variant = 1 });
                _stage.AddChild(s); s.ByHand = true; s.PlaceAt(new Vector3(0, 0, z), 0); s.SetMood(ours ? SoldierMood.Alert : SoldierMood.Relaxed);
                for (int f = 0; f < 60; f++) s.Advance(1 / 60f);
                return s;
            }

            Soldier? him = what == "knife" ? Man(false, -Number("apart", 1.0f)) : null;
            Soldier me = Man(what is "knife" or "toss", 0);
            bool drawn = _view != null && DisplayServer.GetName() != "headless";
            for (int f = 0; f < till * 30; f++)
            {
                if (f == 6)
                    _ = what switch { "knife" => me.Knife(him!), "cough" => me.Cough(), "stare" => me.Stare(2), "toss" => me.Toss(), _ => me.Faint(3) };
                him?.Advance(1 / 30f); me.Advance(1 / 30f);
                if (f % 3 == 0) GD.Print($"QUIET {what} {(f - 6) / 30f:0.0}: hands {me.Errors().Hand * 100:0.0} cm off, boots {me.Errors().Foot * 100:0.0}{(him == null ? "" : $", his chest {him.At(Rig.Chest, Vector3.Zero).Y:0.00} up, neck {him.Trunk.Neck.Y:0.00}, hips {him.Trunk.Hips.Y:0.00}{(him.LiesStill ? " still" : "")}, his hands {him.At(Rig.HandL, Vector3.Zero).Y:0.00} {him.At(Rig.HandR, Vector3.Zero).Y:0.00}, elbows {him.At(Rig.LowerArmL, Vector3.Zero).Y:0.00} {him.At(Rig.LowerArmR, Vector3.Zero).Y:0.00}")}");
                if (!drawn || f % 3 != 0) continue;
                Vector3 eye = me.EyePosition;
                foreach ((string name, Vector3 from, Vector3 to, float wide) in new[] { ("a", new Vector3(0.14f, Mathf.Max(eye.Y, 0.9f) + 0.10f, eye.Z + 0.72f), new Vector3(0.10f, Mathf.Max(eye.Y, 0.9f) - 0.45f, -1.6f), 62f), ("b", new Vector3(-2.5f, 1.35f, -1.35f), new Vector3(0, 0.85f, -0.3f), 42f) })
                {
                    _camera.Fov = wide; _camera.LookAtFromPosition(from, to);
                    for (int k = 0; k < 2; k++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    System.IO.Directory.CreateDirectory(System.IO.Path.Combine(_args["quiet"], what + name));
                    _view!.GetTexture().GetImage().SaveJpg(System.IO.Path.Combine(_args["quiet"], what + name, $"{f:000}.jpg"), 0.92f);
                }
            }

            me.Free(); him?.Free();
        }
    }

    /// <summary><c>--falls --low 1</c>: tries ways to hold the weapon down close to him, standing and walking, and says how near it comes to his own legs and how far it stands out before him.</summary>
    private void TryLow(bool crouched)
    {
        var found = new List<(float Score, string Says)>();
        float[] y = crouched ? new[] { -0.02f, -0.10f, -0.18f } : new[] { -0.14f, -0.22f, -0.30f }, up = crouched ? new[] { -15f, -35, -55 } : new[] { -50f, -62, -74, -84 };
        foreach (float h in y) foreach (float z in new[] { -0.14f, -0.20f, -0.26f }) foreach (float x in new[] { 0.06f, 0.13f }) foreach (float left in new[] { 15f, 40, 65, 90 }) foreach (float u in up)
        {
            float[] to = { x, h, z, left, u, 0 };
            if (crouched) Soldier.Low = to; else Soldier.High = to;
            float gap = 1, reach = 0, hands = 0, chest = 1;
            foreach (float edge in new[] { 0f, 1, -1 }) foreach (bool walks in new[] { false, true })
            {
                Soldier s = Soldier.Create(SoldierLook.Squad(SoldierRole.Leader)); s.ByHand = true; _stage.AddChild(s); s.PlaceAt(Vector3.Zero, 0); s.SetMood(SoldierMood.Alert);
                s.Edge = edge; s.Barrier = _ => -0.6f; s.Others = at => at.Y > 0.7f ? 0.3f : -0.6f;
                if (crouched) { s.Instant = true; _ = s.SetStance(SoldierStance.Crouched); s.Instant = false; }
                float gone = 0;
                for (int i = 0; i < 100; i++)
                {
                    if (walks) { gone += 1.6f / 30; s.Move(new Vector3(0, 0, -gone), 0, 1.6f, crouched); }
                    s.Advance(1 / 30f);
                    if (i < 30) continue;
                    var at = s.Outline().GroupBy(o => o.Part).ToDictionary(g => g.Key, g => g.First().At);
                    (Vector3 a, Vector3 b) = (s.Barrel.Butt, s.Barrel.Muzzle);
                    foreach (string side in new[] { "L", "R" })
                    {
                        gap = Math.Min(gap, Gap(a, b, at["Thigh." + side], at["Shin." + side]) - 0.115f);
                        gap = Math.Min(gap, Gap(a, b, at["Shin." + side], at["Foot." + side]) - 0.09f);
                    }

                    chest = Math.Min(chest, Gap(a.Lerp(b, 0.3f), b, at["Pelvis"], at["Neck"]) - 0.16f);
                    reach = Math.Max(reach, -Math.Min(a.Z, b.Z) + at["Pelvis"].Z); hands = Math.Max(hands, s.Errors().Hand);
                }

                s.Free();
            }

            found.Add((Math.Min(0, gap - 0.01f) * 3 + Math.Min(0, chest) * 2 - reach - hands * 5, $"LOW {(crouched ? "crouched" : "standing")} x {x} y {h} z {z} left {left} up {u}: legs {gap * 100:0} cm off, trunk {chest * 100:0}, {reach * 100:0} cm before him, hands {hands * 100:0.0} off"));
        }

        foreach (var (score, says) in found.OrderByDescending(f => f.Score).Take(8)) GD.Print($"{says} ({score:0.00})");
    }

    private static float Gap(Vector3 a, Vector3 b, Vector3 c, Vector3 d) { var n = Geometry3D.GetClosestPointsBetweenSegments(a, b, c, d); return n[0].DistanceTo(n[1]); }

    /// <summary><c>--falls --room FILE</c>: how a man makes himself small for another: aiming, aiming with somebody before his face, ready, ready and crowded, a shoulder turned left and right, on his knee the same.</summary>
    private async System.Threading.Tasks.Task Room()
    {
        var men = new List<Soldier>();
        for (int i = 0; i < 9; i++)
        {
            Soldier s = Soldier.Create(new SoldierLook(Faction.Enemy, SoldierRole.Trooper) { Seed = i, Variant = i });
            _stage.AddChild(s); s.PlaceAt(new Vector3(i * 1.2f - 4.8f, 0, 0), 35); s.SetMood(SoldierMood.Alert);
            if (i == 7) { s.Instant = true; _ = s.SetStance(SoldierStance.Crouched); s.Instant = false; }
            if (i is < 2 or 8) s.AimAt(s.GlobalPosition - s.GlobalBasis.Z * 15 + Vector3.Up * 1.4f);
            (s.Crowded, s.Edge) = (i is 1 or 3 or 8 ? 1 : 0, i is 4 or 7 ? 1 : i == 5 ? -1 : 0);
            if (i == 6) s.Others = at => 0.3f - at.DistanceTo(s.GlobalPosition - s.GlobalBasis.Z * 0.75f + Vector3.Up * 1.2f);
            else if (i is 4 or 5 or 7) s.Others = _ => -0.6f;
            if (i == 8) { s.Others = at => 0.17f - at.DistanceTo(s.GlobalPosition - s.GlobalBasis.Z * 0.75f + Vector3.Up * at.Y); s.WillShoot(9); }
            if (i >= 4) s.Barrier = _ => -0.6f;
            for (int f = 0; f < 150; f++) s.Advance(1 / 60f);
            men.Add(s);
            float right = s.Outline().First(o => o.Part == "Hand.R").At.DistanceTo(s.Barrel.Butt), left = s.Outline().First(o => o.Part == "Hand.L").At.DistanceTo(s.Barrel.Muzzle);
            Vector3 along = (s.Barrel.Muzzle - s.Barrel.Butt).Normalized(), neck = s.Trunk.Neck - s.GlobalPosition;
            GD.Print($"ROOM {i}: neck {-(neck.Dot(s.GlobalBasis.Z)) * 100:0} cm before his feet, barrel {Mathf.RadToDeg(Mathf.Asin(along.Y)):0} deg up, right hand {right * 100:0} cm from the butt, left {left * 100:0} from the muzzle");
        }
        if (_args["room"] == "1") return;
        _camera.Fov = 30; _camera.LookAtFromPosition(new Vector3(0, 2.4f, -9.5f), new Vector3(0, 0.95f, 0));
        for (int k = 0; k < 8; k++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        _view!.GetTexture().GetImage().SavePng(_args["room"]);
        // And as whoever plays sees him: from close behind his head.
        foreach (int i in new[] { 0, 2, 4, 6, 7, 8 })
        {
            foreach (Soldier m in men) m.Visible = m == men[i];
            Vector3 eye = men[i].EyePosition, fore = -men[i].GlobalBasis.Z, right = men[i].GlobalBasis.X;
            _camera.Fov = 60; _camera.LookAtFromPosition(eye - fore * 0.62f + right * 0.12f + Vector3.Up * 0.09f, eye + fore * 4 + right * 0.12f);
            for (int k = 0; k < 5; k++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
            _view!.GetTexture().GetImage().SavePng(_args["room"].Replace(".png", $"_b{i}.png"));
        }
    }

    private System.Threading.Tasks.Task Falls()
    {
        if (Has("film")) return FilmFalls();
        if (Has("room")) return Room();
        if (Has("holds")) return Holds();
        if (Has("quiet")) return Quietly();
        if (Has("paces")) return Paces();
        if (Has("strolls")) return Strolls();
        if (Has("throws")) return Throws();
        if (Has("down")) return Down();
        if (Has("cover")) return Covered();
        if (Has("moments")) return Moments();
        if (Has("low")) { TryLow(false); TryLow(true); return System.Threading.Tasks.Task.CompletedTask; }
        int many = (int)Number("falls", 200), bad = 0;
        var all = new List<(string What, string Story, float Knee, float Down, float Asleep, float Deep, float Late, float Bent, float Apart, float Reach, float High)>();
        var ends = new List<Vector3[]>();
        var guns = new List<float>();
        var slowest = new List<string>();
        Soldier.Prepare();
        var file = new StringBuilder("[");
        double cost = 0; int frames = 0; float worstFrame = 0;
        for (int n = 0; n < many; n++)
        {
            Soldier s = Fallen(n, out Yard yard, out string what, out Wound wound);
            Vector3 start = s.GlobalPosition;
            if (what == "lies found") s.Instant = true;
            _ = s.Die(wound, n);
            float knee = -1, down = -1, slept = -1, deep = 0, late = 0, bent = 0, apart = 0;
            var film = new List<string>();
            float hips0 = s.Outline().First().At.Y - yard.Ground(start);
            for (int f = 0; f < 240; f++)
            {
                int swept = GC.CollectionCount(0); long made = GC.GetAllocatedBytesForCurrentThread(); TimeSpan busy = System.Diagnostics.Process.GetCurrentProcess().TotalProcessorTime;
                long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
                s.Advance(1 / 60f);
                double us = System.Diagnostics.Stopwatch.GetElapsedTime(t0).TotalMicroseconds;
                if (s.Fell is { Asleep: false }) { cost += us; frames++; if (us > 3000) slowest.Add($"{us / 1000:0.0} ms in fall {n} frame {f} (cpu {(System.Diagnostics.Process.GetCurrentProcess().TotalProcessorTime - busy).TotalMilliseconds:0}, {GC.CollectionCount(0) - swept} sweeps, {(GC.GetAllocatedBytesForCurrentThread() - made) / 1024} kB)"); worstFrame = Math.Max(worstFrame, (float)us); }
                Vector3[] j = s.Outline().Select(o => o.At).ToArray();
                float hips = j[0].Y - yard.Ground(j[0]);
                if (knee < 0 && hips < 0.5f * 1.02f) knee = f / 60f;
                if (s.Fell is { } body)
                {
                    if (down < 0 && body.Down > 0) down = f / 60f;
                    if (slept < 0 && body.Asleep) slept = f / 60f;
                    var faults = body.Faults();
                    if (f < 239) deep = Math.Max(deep, faults.Deep);
                    if (slept >= 0 && late == 0) { late = Math.Max(1e-4f, faults.Deep); bent = faults.Bent; apart = faults.Apart; all.Add((what, body.Story, knee, down, slept, deep, late, bent, apart, faults.Reach, j[Rig.Chest].Y - yard.Ground(j[Rig.Chest]))); foreach (int hand in new[] { Rig.HandL, Rig.HandR }) { float up = j[hand].Y - yard.Ground(j[hand]), chest = j[Rig.Chest].Y - yard.Ground(j[Rig.Chest]); if (up > Mathf.Max(0.26f, chest + 0.12f)) GD.Print($"HAND {n} {what} ({body.Story}): {(hand == Rig.HandL ? "left" : "right")} {up:0.00} up, elbow {j[hand - 1].Y - yard.Ground(j[hand - 1]):0.00}, shoulder {j[hand - 2].Y - yard.Ground(j[hand - 2]):0.00}, chest {chest:0.00}, asleep {slept:0.0} s"); } guns.Add(((s.Fell.Weapon.Origin - start) with { Y = 0 }).Length()); ends.Add(j.Take(Rig.Count).Select(at => at - j[0]).ToArray()); }
                    if (slept >= 0 && f > slept * 60 + 6 && !Has("write")) break;
                }

                if (Has("write") && f % 4 == 0 && f < 200) film.Add("[" + string.Join(",", j.Select(a => FormattableString.Invariant($"{a.X:0.000},{a.Y:0.000},{a.Z:0.000}"))) + "]");
            }

            if (slept < 0) { bad++; GD.Print($"FALL {n} {what}: never asleep"); }
            if (Has("write")) file.Append(n > 0 ? "," : "").Append($"{{\"n\":{n},\"what\":\"{what} {s.Fell?.Story}\",\"film\":[{string.Join(",", film)}],\"blocks\":[{string.Join(",", yard.Blocks.Select(b => FormattableString.Invariant($"[{b.Middle.X},{b.Middle.Y},{b.Way.X},{b.Way.Y},{b.Along},{b.Across},{b.Low},{b.High}]")))}]}}");
            s.QueueFree();
        }

        if (Has("write")) System.IO.File.WriteAllText(_args["write"], file.Append(']').ToString());
        foreach (var a in all.Select((a, i) => (a, i)).Where(x => x.a.Late > 0.03f || x.a.Bent > 6 || x.a.Apart > 0.02f || x.a.Asleep > 3 || x.a.Reach > 1 || x.a.High > (x.a.What is "wall behind" or "corner" or "crate" or "doorway" or "tower" or "wall before" or "leans" ? 0.62f : 0.42f) || x.a.Down < 0))
        {
            bad++;
            GD.Print($"FALL {a.i} {a.a.What} ({a.a.Story}): deep {a.a.Late * 100:0.0} cm, bent {a.a.Bent:0} deg over, apart {a.a.Apart * 100:0.0} cm, asleep {a.a.Asleep:0.0} s, {a.a.Reach:0.00} m off, chest {a.a.High:0.00} m up, down {a.a.Down:0.00}");
        }

        // Folded up on his own heels he looks alive: how high his hips and his chest stay, how long he lies from head to boots, how far his rifle went.
        var heaps = new List<(int N, float Hips, float Chest, float Long, float Gun)>();
        for (int i = 0; i < ends.Count; i++)
        {
            float feet = Mathf.Min(ends[i][Rig.FootL].Y, ends[i][Rig.FootR].Y) - 0.06f;
            Vector3 head = ends[i][Rig.Head] with { Y = 0 };
            heaps.Add((i, -feet, ends[i][Rig.Chest].Y - feet, Mathf.Max(head.DistanceTo(ends[i][Rig.FootL] with { Y = 0 }), head.DistanceTo(ends[i][Rig.FootR] with { Y = 0 })), guns[i]));
        }
        foreach (var h in heaps.Where(h => h.Hips > 0.30f || h.Long < 0.75f)) GD.Print($"FALL HEAP {h.N} {all[h.N].What} ({all[h.N].Story}): hips {h.Hips:0.00}, chest {h.Chest:0.00} up, {h.Long:0.00} m long");
        string Tenths(Func<(int N, float Hips, float Chest, float Long, float Gun), float> of) { var v = heaps.Select(of).OrderBy(x => x).ToArray(); return string.Join(" ", new[] { 0, 0.1, 0.25, 0.5, 0.75, 0.9, 1 }.Select(q => $"{v[(int)(q * (v.Length - 1))]:0.00}")); }
        GD.Print($"FALLS hips up {Tenths(h => h.Hips)}; chest up {Tenths(h => h.Chest)}; long {Tenths(h => h.Long)}; rifle off {Tenths(h => h.Gun)}; {heaps.Count(h => h.Hips > 0.30f || h.Long < 0.75f)} folded up");
        for (int i = 0; i < ends.Count; i++)
            foreach (int hand in new[] { Rig.HandL, Rig.HandR })
                if (ends[i][hand].Y - ends[i][hand - 2].Y > 0.12f && ends[i][hand].Y > 0.2f) { bad++; GD.Print($"FALL {i} {all[i].What}: a hand {(ends[i][hand].Y - ends[i][hand - 2].Y) * 100:0} cm above its shoulder"); }
        foreach (var g in all.GroupBy(a => Has("stories") ? a.Story : a.What))
            GD.Print($"FALLS {g.Key,-12} {g.Count(),3}: knee height {g.Average(a => a.Knee):0.00} s, down {g.Min(a => a.Down):0.00}..{g.Average(a => a.Down):0.00}..{g.Max(a => a.Down):0.00} s, asleep {g.Average(a => a.Asleep):0.0}..{g.Max(a => a.Asleep):0.0} s; deepest lying {g.Max(a => a.Late) * 100:0.0} cm, on the way {g.Max(a => a.Deep) * 100:0.0}; over a limit {g.Max(a => a.Bent):0} deg; apart {g.Max(a => a.Apart) * 100:0.0} cm; {g.Average(a => a.Reach):0.00}..{g.Max(a => a.Reach):0.00} m off");
        float least = 9; string who = "";
        for (int i = 0; i < ends.Count; i++)
            for (int k = 0; k < i; k++)
                if (ends[i].Zip(ends[k], (x, y) => x.DistanceTo(y)).Average() is var d && d < least) (least, who) = (d, $"{i} and {k}");
        GD.Print($"FALLS over 3 ms: {slowest.Count}: {string.Join(", ", slowest.Take(12))}");
        GD.Print($"FALLS {all.Count} of {many}, {bad} with a fault; {cost / Math.Max(1, frames):0} us a man a frame while he falls, {worstFrame:0} at most; the two most alike {least * 100:0.0} cm a joint ({who})");
        return System.Threading.Tasks.Task.CompletedTask;
    }
}

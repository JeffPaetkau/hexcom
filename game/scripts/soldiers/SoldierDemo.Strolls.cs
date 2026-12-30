using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Hexcom.Game.Soldiers;

public partial class SoldierDemo
{
    /// <summary>
    /// <c>--falls --strolls FOLDER [--only keys,low,...]</c>: walked by hand as the battle does it, a key held down and let go, another added, the mouse turning him,
    /// seen from behind his head and from the side. It says how his boots stand, how his head goes up and down and which part of him jumps.
    /// </summary>
    private async System.Threading.Tasks.Task Strolls()
    {
        string only = _args.GetValueOrDefault("only", "");
        bool drawn = _view != null && DisplayServer.GetName() != "headless", tell = Has("tell");
        // The way in degrees to the right of where he looks, or none with no key down; how long, seconds; how fast the mouse turns him; whether he is down.
        var walks = new (string What, float Fast, (float? Way, float For, float Spin, bool Low)[] Parts)[]
        {
            ("setoff", 2f, new (float?, float, float, bool)[] { (0, 1.6f, 0, false), (null, 0.8f, 0, false), (0, 0.15f, 0, false), (null, 0.7f, 0, false), (0, 0.6f, 0, false), (null, 0.9f, 0, false) }),
            ("curve", 2f, new (float?, float, float, bool)[] { (0, 1.0f, 0, false), (0, 1.6f, 45, false), (0, 1.2f, -110, false), (null, 0.9f, 0, false) }),
            ("aside", 2f, new (float?, float, float, bool)[] { (90, 1.4f, 0, false), (null, 0.7f, 0, false), (-90, 1.4f, 0, false), (null, 0.7f, 0, false), (90, 0.8f, 0, false), (-90, 0.9f, 0, false), (null, 0.8f, 0, false) }),
            ("diagonal", 2f, new (float?, float, float, bool)[] { (0, 0.9f, 0, false), (45, 1.1f, 0, false), (0, 0.7f, 0, false), (-45, 1.1f, 0, false), (-90, 0.8f, 0, false), (-135, 1.0f, 0, false), (180, 0.8f, 0, false), (135, 1.0f, 0, false), (null, 0.9f, 0, false) }),
            ("back", 2f, new (float?, float, float, bool)[] { (180, 1.5f, 0, false), (null, 0.8f, 0, false), (180, 0.7f, 0, false), (0, 1.0f, 0, false), (180, 1.0f, 60, false), (null, 0.9f, 0, false) }),
            ("low", 1.8f, new (float?, float, float, bool)[] { (0, 1.2f, 0, true), (null, 0.8f, 0, true), (180, 1.4f, 0, true), (null, 0.9f, 0, true), (180, 0.5f, 0, true), (null, 0.9f, 0, true), (90, 1.0f, 0, true), (null, 0.8f, 0, true), (-90, 1.0f, 0, true), (0, 0.6f, 0, true), (180, 0.9f, 0, true), (null, 0.9f, 0, true) }),
            ("rises", 2f, new (float?, float, float, bool)[] { (null, 0.2f, 0, true), (0, 1.2f, 0, false), (180, 1.2f, 0, true), (null, 0.9f, 0, true), (180, 1.2f, 0, false), (null, 0.9f, 0, false) }),
            ("spin", 2f, new (float?, float, float, bool)[] { (null, 0.8f, 90, false), (null, 0.5f, 0, false), (null, 0.8f, -160, false), (90, 1.2f, 60, false), (-90, 1.2f, 60, false), (null, 0.8f, 0, false) }),
            ("bobwalk", 2f, new (float?, float, float, bool)[] { (0, 5f, 0, false), (null, 0.5f, 0, false) }), ("bobturn", 2f, new (float?, float, float, bool)[] { (0, 5f, 40, false), (null, 0.5f, 0, false) }), ("bobspin", 2f, new (float?, float, float, bool)[] { (0, 5f, 90, false), (null, 0.5f, 0, false) }),
            ("boblow", 1.8f, new (float?, float, float, bool)[] { (0, 5f, 0, true), (null, 0.5f, 0, true) }), ("boblowturn", 1.8f, new (float?, float, float, bool)[] { (0, 5f, 60, true), (null, 0.5f, 0, true) }), ("bobaside", 2f, new (float?, float, float, bool)[] { (90, 5f, 0, false), (null, 0.5f, 0, false) }), ("bobback", 2f, new (float?, float, float, bool)[] { (180, 5f, 0, false), (null, 0.5f, 0, false) }), ("bobrun", 3.3f, new (float?, float, float, bool)[] { (0, 5f, 0, false), (null, 0.5f, 0, false) }),
            ("run", 3.3f, new (float?, float, float, bool)[] { (0, 1.6f, 0, false), (0, 1.0f, 60, false), (null, 0.9f, 0, false) }),
        };
        foreach ((string what, float most, var parts) in walks)
        {
            if (only != "" && !only.Split(',').Contains(what)) continue;
            Soldier s = Soldier.Create(_args.ContainsKey("guard") ? new SoldierLook(Faction.Enemy, SoldierRole.Trooper) { Seed = 1, Variant = 1 } : SoldierLook.Squad(SoldierRole.Scout));
            _stage.AddChild(s); s.ByHand = true; s.SetMood(SoldierMood.Alert); s.PlaceAt(Vector3.Zero, 0); s.Looks = 0;
            bool low = parts[0].Low;
            if (low) { s.Instant = true; _ = s.SetStance(SoldierStance.Crouched); s.Instant = false; }
            for (int f = 0; f < 90; f++) { s.Move(Vector3.Zero, 0, 0, low); s.Advance(1 / 60f); }

            const float dt = 1 / 60f, coast = 0.22f;
            Vector3 at = Vector3.Zero, dir = Vector3.Forward, follows = s.GlobalPosition, eyes = s.EyePosition - s.GlobalPosition;
            float bearing = 0, speed = 0, left = 0; int n = 0;
            // The rules are a quarter of a metre ahead of him, in pieces of a hand's breadth.
            var pieces = new List<Vector3>(); Vector3 end = Vector3.Zero, last = Vector3.Zero;
            var set = new (Vector3 At, float Far)?[2];
            int[] bones = { Rig.Pelvis, Rig.Chest, Rig.Head, Rig.HandR, Rig.HandL, Rig.ShinL, Rig.ShinR, Rig.FootL, Rig.FootR };
            string[] names = { "pelvis", "chest", "head", "hand R", "hand L", "knee L", "knee R", "ankle L", "ankle R" };
            var was = new Vector3[bones.Length]; var goes = new Vector3[bones.Length];
            foreach ((float? way, float lasts, float spin, bool down) in parts)
            {
                float slid = 0, off = 0, most0 = 0, stretched = 0, hands = 0, top = -9, bottom = 9, fall = 0, narrow = 9, crosses = 0; string jumps = "", falls = ""; int landed = 0; var wrong = new List<float>();
                var bobs = new List<(Vector3 Head, Vector3 Pelvis, Vector3 Gun, Vector3 Look, float Pulled)>();
                var worst = new float[bones.Length]; var when = new float[bones.Length]; string slides = "";
                for (int f = 0; f < lasts * 60; f++, n++)
                {
                    bearing += spin * dt;
                    if (way is { } w)
                    {
                        dir = new Vector3(Mathf.Sin(Mathf.DegToRad(bearing + w)), 0, -Mathf.Cos(Mathf.DegToRad(bearing + w)));
                        while (left < coast) { end += dir * 0.1f; pieces.Add(end); left += 0.1f; }
                    }

                    if (pieces.Count > 0)
                    {
                        float want = down ? Mathf.Min(1.8f, most) : most;
                        var ahead = new List<(Vector3, float)> { (pieces[0] - last, 0) };
                        for (int i = 1; i < pieces.Count; i++) ahead.Add((pieces[i] - pieces[i - 1], at.DistanceTo(pieces[0]) + (i - 1) * 0.1f));
                        want = Lead.Allows(ahead, want);
                        if (way == null) want = Mathf.Min(want, Mathf.Sqrt(12 * left) + 0.1f);
                        speed = Mathf.MoveToward(speed, want, (want > speed ? 14 : Mathf.Max(14.5f, way == null ? speed * speed / Mathf.Max(0.02f, 2 * left) * 1.1f : 0)) * dt);
                        float by = Mathf.Min(speed * dt, left);
                        left -= by;
                        while (pieces.Count > 0 && by >= at.DistanceTo(pieces[0]) - 1e-5f) { by -= at.DistanceTo(pieces[0]); last = at = pieces[0]; pieces.RemoveAt(0); }
                        if (pieces.Count > 0) at = at.MoveToward(pieces[0], by); else left = 0;
                    }
                    else speed = 0;

                    s.WillStop = way == null ? end : null;

                    s.Led = speed > 0; s.Runs = most > 3; s.WillFace = bearing;
                    s.Move(at, bearing, speed, down);
                    s.Advance(dt);

                    Vector3 fore = -s.GlobalBasis.Z;
                    for (int b = 0; b < bones.Length; b++)
                    {
                        Vector3 now = s.At(bones[b], Vector3.Zero), v = (now - was[b]) / dt;
                        if (n > 1)
                        {
                            float jerk = (v - goes[b]).Length();
                            if (jerk > worst[b]) (worst[b], when[b]) = (jerk, f * dt);
                        }
                        (was[b], goes[b]) = (now, v);
                    }

                    if (lasts > 4)
                    {
                        // As he sees it himself: aside, up, ahead of where he stands.
                        Vector3 on = new(Mathf.Sin(Mathf.DegToRad(bearing)), 0, -Mathf.Cos(Mathf.DegToRad(bearing))), side = new(-on.Z, 0, on.X), here = s.GlobalPosition;
                        Vector3 Own(Vector3 v) => new((v - here).Dot(side), v.Y - here.Y, (v - here).Dot(on));
                        Vector3 gaze = s.At(Rig.Head, new Vector3(0, 0, -1)) - s.At(Rig.Head, Vector3.Zero);
                        bobs.Add((Own(s.HeadTop), Own(s.At(Rig.Pelvis, Vector3.Zero)), Own(s.Barrel.Muzzle.Lerp(s.Barrel.Butt, 0.5f)), new(Mathf.RadToDeg(Mathf.Atan2(gaze.Dot(side), gaze.Dot(on))), Mathf.RadToDeg(Mathf.Asin(gaze.Y)), 0), s.Pulled));
                    }

                    float head = s.HeadTop.Y; top = Mathf.Max(top, head); bottom = Mathf.Min(bottom, head);
                    if (Mathf.Abs(goes[2].Y) > fall) (fall, falls) = (Mathf.Abs(goes[2].Y), $"{f * dt:0.00}");
                    (float foot, float hand, float _) = s.Errors();
                    stretched = Mathf.Max(stretched, foot); hands = Mathf.Max(hands, hand);
                    Vector3 l = s.At(Rig.FootL, Vector3.Zero), r = s.At(Rig.FootR, Vector3.Zero);
                    if (l.DistanceTo(r) < narrow) (narrow, crosses) = (l.DistanceTo(r), f * dt);
                    for (int side = 0; side < 2; side++)
                    {
                        if (s.Sole(side) is not { } sole) { set[side] = null; continue; }
                        if (set[side] is not { } first)
                        {
                            set[side] = (sole, 0); landed++;
                            if (way is not null) wrong.Add(Mathf.Abs(Mathf.RadToDeg(Mathf.AngleDifference(s.BootYaw(side), Route.Heading(dir)))));
                            continue;
                        }
                        float far = Soldier.Flat(sole - first.At);
                        if (far > slid) (slid, slides) = (far, $"{(side == 0 ? "left" : "right")} at {f * dt:0.00}");
                        set[side] = (first.At, far);
                    }

                    if (tell) GD.Print($"   {what} {(way is { } y ? $"{y:0}" : "-")} {f * dt:0.00}: at {speed:0.0}, head {head:0.00} hips {was[0].Y:0.00} chest {was[1].Y:0.00}, {(s.Sole(0) is null ? "up" : "L")} {(s.Sole(1) is null ? "up" : "R")} L {l.X:0.00},{l.Y:0.00},{l.Z:0.00} R {r.X:0.00},{r.Y:0.00},{r.Z:0.00}{(s.Walks ? "" : " stands")} {s.Mid()} pulled {s.Pulled * 100:0.0}, boots from him {Soldier.Flat(s.At(Rig.FootL, Vector3.Zero) - s.GlobalPosition):0.00} {Soldier.Flat(s.At(Rig.FootR, Vector3.Zero) - s.GlobalPosition):0.00}");
                    Vector3 body = s.GlobalPosition, looks = new(Mathf.Sin(Mathf.DegToRad(bearing)), 0, -Mathf.Cos(Mathf.DegToRad(bearing))), right = new(-looks.Z, 0, looks.X);
                    follows = follows.Lerp(body, 1 - Mathf.Exp(-dt / 0.08f)); eyes = eyes.Lerp(s.EyePosition - body, 1 - Mathf.Exp(-dt / (lasts > 4 ? 2f : 0.25f)));
                    if (!drawn || n % 2 != 0) continue;
                    Vector3 eye = follows + eyes, beside = Vector3.Right;
                    foreach ((string name, Vector3 cam, Vector3 to, float fov) in new[]
                    {
                        ("a", eye - looks * 0.95f + right * 0.42f + Vector3.Up * 0.12f, eye + looks * 3 + right * 0.42f + Vector3.Down * 0.5f, 62f),
                        ("b", follows + beside * 3.6f + Vector3.Up * 1.3f + Vector3.Back * 0.9f, follows + Vector3.Up * 0.85f, 42f),
                    })
                    {
                        _camera.Fov = fov; _camera.LookAtFromPosition(cam, to);
                        for (int k = 0; k < 2; k++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                        string folder = System.IO.Path.Combine(_args["strolls"], what + name);
                        System.IO.Directory.CreateDirectory(folder);
                        _view!.GetTexture().GetImage().SaveJpg(System.IO.Path.Combine(folder, $"{n:0000}.jpg"), 0.9f);
                    }
                }

                if (bobs.Count > 0) Bobs(what, bobs);
                for (int b = 0; b < bones.Length; b++) if (worst[b] > (b < 3 ? 0.8f : b < 5 ? 1.5f : 3.5f)) jumps += $" {names[b]} {worst[b]:0.0} at {when[b]:0.00},";
                GD.Print($"STROLL {what,-8} {(way is { } q ? $"{q,4:0}" : "   -")}{(spin != 0 ? $" turning {spin:0}" : "")}{(down ? " low" : "")}: slides {slid * 1000:0} mm {(slid > 0.004f ? slides : "")}, boots {stretched * 100:0.0} cm off, hands {hands * 100:0.0}, "
                    + $"head {bottom:0.00} to {top:0.00}, fastest {fall:0.00} m/s at {falls}, {landed} steps, boots {(wrong.Count > 0 ? wrong.Max() : 0):0} off the way, {narrow:0.00} at {crosses:0.00} apart; jumps, m/s in a frame:{jumps}");
            }

            s.Free();
        }
    }

    /// <summary>What of him goes up and down and to and fro with his stride: from his own mean over six tenths of a second, highest less lowest, and how unlike each other the steps are.</summary>
    private static void Bobs(string what, List<(Vector3 Head, Vector3 Pelvis, Vector3 Gun, Vector3 Look, float Pulled)> all)
    {
        var late = all.Skip(60).ToList();
        string Wave(System.Func<(Vector3 Head, Vector3 Pelvis, Vector3 Gun, Vector3 Look, float Pulled), float> of, float k = 100)
        {
            float[] v = late.Select(of).ToArray();
            var off = Enumerable.Range(18, v.Length - 36).Select(i => v[i] - v[(i - 18)..(i + 19)].Average()).ToArray();
            // Every half second by itself: a regular stride has the same swing in each.
            var parts = off.Chunk(33).Where(c => c.Length == 33).Select(c => c.Max() - c.Min()).ToArray();
            return $"{(off.Max() - off.Min()) * k:0.0} ({parts.Min() * k:0.0}-{parts.Max() * k:0.0})";
        }

        GD.Print($"BOB {what,-10} head up {Wave(b => b.Head.Y)} aside {Wave(b => b.Head.X)} ahead {Wave(b => b.Head.Z)} | hips up {Wave(b => b.Pelvis.Y)} aside {Wave(b => b.Pelvis.X)} | rifle up {Wave(b => b.Gun.Y)} aside {Wave(b => b.Gun.X)} | look aside {Wave(b => b.Look.X, 1)} up {Wave(b => b.Look.Y, 1)} deg | hips pulled down {late.Max(b => b.Pulled) * 100:0.0} most, {late.Average(b => b.Pulled) * 100:0.0} on the whole, head at {late.Average(b => b.Head.Y):0.00}");
    }
}

using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Hexcom.Game.Soldiers;

public partial class SoldierDemo
{
    /// <summary>
    /// <c>--falls --throws FOLDER [--only long,half,beside,toss,knee,wall,kneetoss] [--tell 1]</c>: a grenade thrown, from where the player's lens is behind his shoulder and
    /// from the side, thirty pictures a second; and in words how fast the hand goes, how far wrist and elbow are bent, and how near arm and lens come to each other.
    /// </summary>
    private async System.Threading.Tasks.Task Throws()
    {
        string only = _args.GetValueOrDefault("only", "");
        if (only == "grip") { Grips(); return; }
        bool drawn = _view != null && DisplayServer.GetName() != "headless", tell = _args.ContainsKey("tell");
        foreach ((string what, float far, bool low) in new[]
        {
            ("long", 18f, false), ("half", 11f, false), ("beside", 18f, false), ("toss", 5f, false), ("knee", 16f, true), ("wall", 16f, true), ("kneetoss", 5f, true),
        })
        {
            if (only != "" && !only.Split(',').Contains(what)) continue;
            Soldier s = Soldier.Create(SoldierLook.Squad(SoldierRole.Scout));
            _stage.AddChild(s); s.ByHand = true; s.SetMood(SoldierMood.Combat); s.PlaceAt(Vector3.Zero, 0);
            MeshInstance3D? wall = null;
            if (what == "wall")
            {
                // As high as his chest when he kneels, two hands' breadths before his knee.
                var box = new Aabb(new Vector3(-1.5f, 0, -1.15f), new Vector3(3, 1.0f, 0.3f));
                _stage.AddChild(wall = new MeshInstance3D { Mesh = new BoxMesh { Size = box.Size }, Position = box.GetCenter() });
                s.Barrier = at =>
                {
                    Vector3 off = (at - box.GetCenter()).Abs() - box.Size / 2;
                    return Mathf.Max(-0.6f, -(off.Max(Vector3.Zero).Length() + Mathf.Min(0, Mathf.Max(off.X, Mathf.Max(off.Y, off.Z)))));
                };
            }

            if (what == "beside")
            {
                // A wall at his right, as near as one stands who keeps to it.
                var box = new Aabb(new Vector3(0.5f, 0, -3), new Vector3(0.3f, 2.6f, 6));
                _stage.AddChild(wall = new MeshInstance3D { Mesh = new BoxMesh { Size = box.Size }, Position = box.GetCenter(), Visible = false });
                s.Barrier = at => Mathf.Clamp(at.Y > 2.6f ? -0.6f : Mathf.Min(at.X - 0.5f, 0.8f - at.X), -0.6f, 0.15f);
            }

            if (low) { s.Instant = true; _ = s.SetStance(SoldierStance.Crouched); s.Instant = false; }
            for (int f = 0; f < 90; f++) s.Advance(1 / 60f);
            Vector3 eyes = s.EyePosition, was = Vector3.Zero;
            float lens = 9, lensAt = 0, wrist = 0, wristAt = 0, wristL = 0, wristLAt = 0, fastest = 0, fastestAt = 0, leaves = 0, speed = 0, dips = 0, dipsAt = 0, foot = 0, head = 9, headAt = 0, pin = 9, jerk = 0, jerkAt = 0, before = 0, high = 0;
            bool gone = false; Vector3 let = Vector3.Zero;
            int[] ends = { Rig.HandR, Rig.HandL, Rig.FootR, Rig.FootL }; var at0 = new Vector3[4]; var v0 = new Vector3[4]; var leap = new float[4]; var leapAt = new float[4];
            s.Cue += (cue, _) => { if (cue == SoldierCue.Released) gone = true; };
            string says = "";
            static float Up(Vector3 v) => Mathf.RadToDeg(Mathf.Asin(v.Normalized().Y));
            static float Aside(Vector3 v) => Mathf.RadToDeg(Mathf.Atan2(v.X, -v.Z));
            for (int f = 0; f < 192; f++)
            {
                float t = (f - 12) / 60f;
                if (f == 12) _ = s.Throw(new Vector3(0, 0, -far));
                s.Advance(1 / 60f);
                eyes = eyes.Lerp(s.EyePosition, 1 - Mathf.Exp(-1 / 60f / 0.25f));
                Vector3 cam = eyes + new Vector3(0.31f, 0.07f, 0.74f), ball = s.GrenadeAt;
                float goes = f == 0 ? 0 : ball.DistanceTo(was) * 60;
                Vector3 Joint(int bone) => s.At(bone, Vector3.Zero);
                float Bent(int hand)
                {
                    Vector3 rest = (Rig.Rest[hand] - Rig.Rest[hand - 1]).Normalized();
                    return Mathf.RadToDeg((s.At(hand, rest) - Joint(hand)).AngleTo(Joint(hand) - Joint(hand - 1)));
                }

                float near = Mathf.Min(ball.DistanceTo(cam), Mathf.Min(Away(cam, Joint(Rig.UpperArmR), Joint(Rig.LowerArmR)), Mathf.Min(Away(cam, Joint(Rig.LowerArmR), Joint(Rig.HandR)), Away(cam, Joint(Rig.UpperArmL), Joint(Rig.LowerArmL)))));
                if (t > 0)
                {
                    if (near < lens) (lens, lensAt) = (near, t);
                    float w = Bent(Rig.HandR), wl = Bent(Rig.HandL);
                    if (t < 1.9f && w > wrist) (wrist, wristAt) = (w, t);
                    if (t < 1.9f && wl > wristL) (wristL, wristLAt) = (wl, t);
                    if (!gone && t > 0.85f)
                    {
                        // On its way to the release it may only get faster.
                        if (goes > fastest) (fastest, fastestAt) = (goes, t);
                        else if (fastest - goes > dips && goes > 2) (dips, dipsAt) = (fastest - goes, t);
                    }

                    float gains = goes - before;
                    if (!gone && Mathf.Abs(gains) > jerk) (jerk, jerkAt) = (Mathf.Abs(gains), t);
                    before = goes;
                    if (gone && leaves == 0) (leaves, speed, high) = (t, goes, ball.Y);
                    foot = Mathf.Max(foot, s.Errors().Foot);
                    float by = Away(s.At(Rig.Head, new Vector3(0, 0.10f, -0.02f)), Joint(Rig.LowerArmR), ball);
                    if (by < head) (head, headAt) = (by, t);
                    if (t is > 0.55f and < 0.8f) pin = Mathf.Min(pin, s.At(Rig.HandL, Vector3.Zero).DistanceTo(ball));
                }

                for (int e = 0; e < 4; e++)
                {
                    Vector3 now = Joint(ends[e]), v = (now - at0[e]) * 60;
                    if (f > 11 && (v - v0[e]).Length() > leap[e]) (leap[e], leapAt[e]) = ((v - v0[e]).Length(), t);
                    (at0[e], v0[e]) = (now, v);
                }

                if (gone && let == Vector3.Zero) { let = (ball - was) * 60; Vector3 arc = Fx.Lob.Leaves(ball, new Vector3(0, 0, -far), 3); says = $"hand {let.Length():0.0} m/s {Up(let):0} deg up, {Aside(let):0} aside; arc {arc.Length():0.0} m/s {Up(arc):0} deg up"; }
                was = ball;
                if (tell && t > -0.02f) GD.Print($"   {what} {t:0.00}: hand {goes:0.0} m/s at {ball.X:0.00},{ball.Y:0.00},{ball.Z:0.00} wrist {Bent(Rig.HandR):0} left {Bent(Rig.HandL):0} elbow {Mathf.RadToDeg((Joint(Rig.LowerArmR) - Joint(Rig.UpperArmR)).AngleTo(Joint(Rig.HandR) - Joint(Rig.LowerArmR))):0} lens {near:0.00} hips {Joint(Rig.Pelvis).Y:0.00} boots {(s.Sole(0) is null ? "up" : "L")} {(s.Sole(1) is null ? "up" : "R")}{(gone ? " gone" : "")}");
                if (!drawn || f % 2 != 0) continue;
                foreach ((string name, Vector3 from, Vector3 to, float fov) in new[]
                {
                    ("a", cam, cam + new Vector3(0, -0.123f, -1), 50f), ("b", new Vector3(3.6f, 1.45f, -0.75f), new Vector3(0, low ? 0.8f : 1.0f, -0.35f), 40f), ("c", ball + new Vector3(0.40f, 0.16f, -0.28f), ball, 30f),
                })
                {
                    if (name == "c" && f is not (54 or 84 or 94)) continue;
                    _camera.Fov = fov; _camera.LookAtFromPosition(from, to);
                    for (int k = 0; k < 2; k++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    string folder = System.IO.Path.Combine(_args["throws"], what + name);
                    System.IO.Directory.CreateDirectory(folder);
                    _view!.GetTexture().GetImage().SaveJpg(System.IO.Path.Combine(folder, $"{f / 2:000}.jpg"), 0.9f);
                }
            }

            GD.Print($"THROW {what,-10}: {says}; greatest change of speed in a frame: right hand {leap[0]:0.0} at {leapAt[0]:0.00}, left {leap[1]:0.0} at {leapAt[1]:0.00}, right boot {leap[2]:0.0} at {leapAt[2]:0.00}, left {leap[3]:0.0} at {leapAt[3]:0.00}");
            GD.Print($"THROW {what,-10}: leaves the hand at {leaves:0.00} s, {speed:0.0} m/s, {high:0.00} up; loses {dips:0.0} m/s on the way at {dipsAt:0.00}, most in a frame {jerk:0.0} at {jerkAt:0.00}; wrist {wrist:0} at {wristAt:0.00}, left {wristL:0} at {wristLAt:0.00}; "
                + $"lens {lens:0.00} m at {lensAt:0.00}; head {head:0.00} at {headAt:0.00}; left wrist to the ball at the pin {pin:0.00}; boots {foot * 100:0.0} cm off");
            s.Free(); wall?.QueueFree();
        }
    }

    /// <summary>How far the hand has to be open, and where the ball lies in it, for the fingers to be on it: a finger is about a centimetre thick from its bone.</summary>
    private static void Grips()
    {
        var hands = new Hands(WeaponSpec.Of(SoldierLook.Squad(SoldierRole.Scout).WeaponOrDefault)) { Round = true };
        float best = 99; string says = "";
        for (float open = 0; open < 0.8f; open += 0.03f)
        {
            Vector3[] f = hands.Fingers(open);
            for (float x = -0.02f; x < 0.09f; x += 0.005f) for (float y = -0.03f; y < 0.035f; y += 0.005f) for (float z = 0.041f; z < 0.075f; z += 0.004f)
            {
                var ball = new Vector3(x, y, z); float sum = 0; string each = "";
                for (int n = 0; n < 5; n++)
                {
                    float near = 9;
                    for (int k = 0; k < 3; k++) near = Mathf.Min(near, Away(ball, f[n * 4 + k], f[n * 4 + k + 1]));
                    float off = near - Soldier.Ball - 0.010f;
                    // Into it is worse than off it; the little finger may be off.
                    sum += (off < 0 ? -off * 3 : off) * (n == 4 ? 0.4f : 1); each += $" {off * 1000:0}";
                }

                if (sum < best) (best, says) = (sum, $"GRIP open {open:0.00} ball {ball}: fingers off by{each} mm");
            }
        }

        GD.Print(says);
        foreach (float open in new[] { 0f, 0.34f, 0.5f, 0.7f }) GD.Print($"GRIP {open}: tips {string.Join(" ", Enumerable.Range(0, 5).Select(n => $"{hands.Fingers(open)[n * 4 + 3]:0.000}"))}");
    }

    private static float Away(Vector3 at, Vector3 a, Vector3 b) => Geometry3D.GetClosestPointToSegment(at, a, b).DistanceTo(at);
}

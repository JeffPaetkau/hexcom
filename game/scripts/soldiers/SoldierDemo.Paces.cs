using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Hexcom.Game.Soldiers;

public partial class SoldierDemo
{
    /// <summary>
    /// <c>--falls --paces FOLDER [--only walk,run,...]</c>: the paces and the ways to go, fed from hex to hex as the battle does it, each from behind his head and from
    /// the side. Without a screen it only says what he does: starts, stops, slides, hands, how near his boots come to each other.
    /// </summary>
    private async System.Threading.Tasks.Task Paces()
    {
        const float hex = 1f;
        string only = _args.GetValueOrDefault("only", "");
        bool drawn = _view != null && DisplayServer.GetName() != "headless";
        // The way in degrees to the right of where he faces; how fast; how many hexes at a time; the seconds between; how often.
        foreach ((string what, float way, float fast, int steps, float gap, int times, bool low) in new[]
        {
            ("walk", 0f, 1.4f, 5, 0f, 1, false), ("run", 0f, 3f, 9, 0f, 1, false), ("sprint", 0f, 5.6f, 18, 0f, 1, false), ("crouched", 0f, 1f, 4, 0f, 1, true), ("back", 180f, 1.4f, 4, 0f, 1, false), ("right", 90f, 1.4f, 4, 0f, 1, false), ("left", -90f, 1.4f, 4, 0f, 1, false),
            ("half", 60f, 1.4f, 4, 0f, 1, false), ("halfback", -120f, 1.4f, 4, 0f, 1, false), ("one", 0f, 1.4f, 1, 0.9f, 3, false), ("keys", 0f, 1.4f, 1, 0.15f, 4, false), ("oneback", 180f, 1.4f, 1, 0.9f, 2, false), ("keysback", 180f, 1.4f, 1, 0.15f, 3, false),
            ("oneright", 90f, 1.4f, 1, 0.9f, 2, false), ("oneleft", -90f, 1.4f, 1, 0.9f, 2, false), ("keysright", 90f, 1.4f, 1, 0.15f, 3, false), ("lowback", 180f, 0.8f, 3, 0f, 1, true), ("lowright", 90f, 0.8f, 3, 0f, 1, true),
        })
        {
            if (only != "" && !only.Split(',').Contains(what)) continue;
            Soldier s = Soldier.Create(SoldierLook.Squad(SoldierRole.Scout));
            _stage.AddChild(s); s.ByHand = true; s.SetMood(SoldierMood.Alert); s.PlaceAt(Vector3.Zero, 0); s.Looks = 0;
            if (low) { s.Instant = true; _ = s.SetStance(SoldierStance.Crouched); s.Instant = false; }
            for (int f = 0; f < 90; f++) { s.Move(Vector3.Zero, 0, 0, low); s.Advance(1 / 60f); }
            Vector3 dir = new Vector3(Mathf.Sin(Mathf.DegToRad(way)), 0, -Mathf.Cos(Mathf.DegToRad(way)));
            float takes = steps * hex / fast, turn = takes + gap, till = 0.3f + times * turn + (what == "sprint" ? 3.2f : 1.0f);
            if (what == "sprint") s.Runs = true;
            float worst = 0, hands = 0, near = 9, wide = 0, jerk = 0, was = 0, bent = 0; int starts = 0; bool went = false; Vector3 last = Vector3.Zero; float vel = 0;
            Vector3 follows = Vector3.Zero, eyes = Vector3.Zero;
            var slid = new List<float>(); var from = new Vector3?[2]; var far = new float[2]; var says = new List<string>();
            for (int f = 0; f < till * 60; f++)
            {
                float t = f / 60f - 0.3f; int n = Math.Clamp((int)Mathf.Floor(t / turn), 0, times - 1); float within = t - n * turn;
                float gone = (n + Mathf.Clamp(within / takes, 0, 1)) * steps * hex;
                s.WillStop = dir * ((n + 1) * steps * hex);
                s.Sprints = what == "sprint" && t >= 0 && within < takes;
                s.Move(dir * gone, 0, t >= 0 && within < takes ? fast : 0, low);
                s.Advance(1 / 60f);
                if (s.Walks && !went) starts++;
                went = s.Walks;
                Vector3 hips = s.At(Rig.Pelvis, Vector3.Zero), l = s.At(Rig.FootL, Vector3.Zero), r = s.At(Rig.FootR, Vector3.Zero);
                near = Math.Min(near, (r - l).X); wide = Math.Max(wide, new Vector2(r.X - l.X, r.Z - l.Z).Length());
                float v = (hips - last).Dot(dir) * 60; last = hips;
                if (f > 1) jerk = Math.Max(jerk, Math.Abs(v - vel) * 60);
                vel = v; was = Math.Max(was, v);
                (float foot, float hand, float bend) = s.Errors();
                worst = Math.Max(worst, foot); hands = Math.Max(hands, hand); bent = Math.Max(bent, bend);
                for (int side = 0; side < 2; side++)
                {
                    Vector3? sole = s.Sole(side);
                    if (sole is { } at && from[side] is { } set) far[side] = Math.Max(far[side], new Vector2(at.X - set.X, at.Z - set.Z).Length());
                    else if (sole is { } fresh) { from[side] = fresh; far[side] = 0; }
                    if (sole == null) { if (from[side] != null) slid.Add(far[side] * 1000); from[side] = null; }
                }

                if (f % 6 == 0) says.Add($"{t:0.0}: {gone:0.00} hips {hips.Dot(dir):0.00} at {v:0.0}, L {l.X:0.00},{-l.Z:0.00} R {r.X:0.00},{-r.Z:0.00}{(s.Walks ? "" : " stands")}");
                Vector3 eye = s.EyePosition, body = s.GlobalPosition;
                // The lens after his head as in the battle: it keeps to his body, softly, and not to every nod.
                if (f == 0) (follows, eyes) = (body, eye - body);
                follows = follows.Lerp(body, 1 - Mathf.Exp(-1 / 60f / 0.08f)); eyes = eyes.Lerp(eye - body, 1 - Mathf.Exp(-1 / 60f / 0.35f));
                if (!drawn || f % (Has("fine") ? 2 : 4) != 0) continue;
                if (Has("fine")) eye = follows + eyes;
                foreach ((string name, Vector3 cam, Vector3 to, float fov) in new[] { ("a", new Vector3(body.X + 0.14f, eye.Y + 0.09f, eye.Z + 0.68f), new Vector3(body.X + 0.12f, eye.Y - 0.35f, eye.Z - 3), 62f), ("b", body + (Math.Abs(way) is > 45 and < 135 ? new Vector3(0.6f, 1.2f, -3.4f) : new Vector3(3.1f, 1.2f, -1.6f)), body + new Vector3(0, 0.88f, 0), 42f) })
                {
                    _camera.Fov = fov; _camera.LookAtFromPosition(cam, to);
                    for (int k = 0; k < 2; k++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                    System.IO.Directory.CreateDirectory(System.IO.Path.Combine(_args["paces"], what + name));
                    _view!.GetTexture().GetImage().SaveJpg(System.IO.Path.Combine(_args["paces"], what + name, $"{f:000}.jpg"), 0.9f);
                }
            }

            GD.Print($"PACE {what,-9}: {starts} starts, top {was:0.0} m/s, hardest push {jerk:0} m/s2, slides {slid.DefaultIfEmpty().Max():0.0} mm, boots {worst * 100:0.0} cm off, hands {hands * 100:0.0}, ankle {bent:0}, right boot {near * 100:0} cm right of the left at least, {wide * 100:0} apart at most");
            if (Has("tell")) foreach (string line in says) GD.Print("   " + line);
            s.Free();
        }
    }
}

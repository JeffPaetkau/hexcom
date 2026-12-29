using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Hexcom.Game.Soldiers;

public partial class SoldierDemo
{
    /// <summary>
    /// <c>--falls --moments FOLDER</c>: the small things people do who wait, one after another. Without a screen also ten minutes of eight men left alone: how often, never two at
    /// the same, how soon they leave off when something happens, and whether hands and boots are where they belong after it.
    /// </summary>
    private async System.Threading.Tasks.Task Moments()
    {
        bool drawn = _view != null && DisplayServer.GetName() != "headless";
        Soldier Man(bool ours, Vector3 at, float faces, int seed)
        {
            Soldier s = Soldier.Create(ours ? SoldierLook.Squad((SoldierRole)(seed % 3)) : new SoldierLook(Faction.Enemy, SoldierRole.Trooper) { Seed = seed, Variant = seed });
            _stage.AddChild(s); s.ByHand = true; s.PlaceAt(at, faces); s.SetMood(ours ? SoldierMood.Alert : SoldierMood.Relaxed);
            return s;
        }

        var men = new[] { Man(true, new(-1.7f, 0, 0), 0, 0), Man(true, new(-0.5f, 0, -0.4f), 0, 1), Man(true, new(0.75f, 0, 0), 0, 2), Man(false, new(2.0f, 0, -0.5f), 150, 3), Man(false, new(3.1f, 0, -0.1f), 200, 4) };
        _ = men[2].SetStance(SoldierStance.Crouched);
        for (int f = 0; f < 240; f++) foreach (Soldier s in men) { s.Advance(1 / 60f); if (s.AtMoment != null) Soldier.Stir(); }
        var plan = new[] { (0.3f, 0, Moment.OverShoulder), (0.8f, 3, Moment.About), (2.9f, 1, Moment.Magazine), (5.2f, 2, Moment.Visor), (7.0f, 4, Moment.Neck), (7.6f, 0, Moment.Headset), (10.2f, 1, Moment.Shoulders), (10.7f, 3, Moment.Neck), (12.9f, 2, Moment.Headset) };
        var worst = new Dictionary<Moment, (float Hand, float Boot, float Left)>();
        for (int f = 0; f < 15 * 60; f++)
        {
            foreach ((float at, int who, Moment what) in plan)
                if (f == (int)(at * 60) && !men[who].Begins(what)) GD.Print($"MOMENT {what} of {who}: he will not");
            foreach (Soldier s in men)
            {
                s.Advance(1 / 60f);
                if (s.AtMoment is not { } now) continue;
                (float foot, float hand, _) = s.Errors(); var had = worst.GetValueOrDefault(now);
                worst[now] = (Mathf.Max(had.Hand, hand), Mathf.Max(had.Boot, foot), Mathf.Max(had.Left, had.Left + 1 / 60f));
            }

            if (!drawn || f % (int)Number("every", 6) != 0 || f < Number("from", 0) * 60 || f > Number("till", 99) * 60) continue;
            foreach ((string name, Vector3 cam, Vector3 to, float fov) in new[] { ("a", new Vector3(0.7f, 1.75f, 3.5f), new Vector3(0.6f, 1.05f, 0), 58f), ("b", new Vector3(-1.2f, 1.6f, -4.1f), new Vector3(0.55f, 1.0f, -0.2f), 56f) })
            {
                _camera.Fov = fov; _camera.LookAtFromPosition(cam, to);
                for (int k = 0; k < 2; k++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                System.IO.Directory.CreateDirectory(System.IO.Path.Combine(_args["moments"], name));
                _view!.GetTexture().GetImage().SaveJpg(System.IO.Path.Combine(_args["moments"], name, $"{f:000}.jpg"), 0.9f);
            }
        }

        foreach ((Moment what, var w) in worst) GD.Print($"MOMENT {what,-12}: {w.Left:0.0} s, a hand meant to be on it off by {w.Hand * 100:0.0} cm, a boot by {w.Boot * 100:0.0}");
        foreach (Soldier s in men) s.Free();
        if (drawn) return;

        men = Enumerable.Range(0, 8).Select(i => Man(i < 5, new(i * 3, 0, 0), 0, i)).ToArray();
        var seen = new Dictionary<Moment, int>(); var was = new Moment?[8]; int twice = 0, together = 0; float late = 0, since = 99, jerk = 0; var last = new Vector3[8]; var went = new Vector3[8];
        var gaps = new List<float>(); float gap = 0;
        for (int f = 0; f < 600 * 30; f++)
        {
            since += 1 / 30f; gap += 1 / 30f;
            if (f % 1800 == 1799) { Soldier.Stir(); since = 0; }
            for (int i = 0; i < 8; i++)
            {
                men[i].Advance(1 / 30f);
                Moment? now = men[i].AtMoment;
                if (now != null && now != was[i]) { seen[now.Value] = seen.GetValueOrDefault(now.Value) + 1; gaps.Add(gap); gap = 0; }
                was[i] = now;
                if (now != null && since < 5) late = Mathf.Max(late, since);
                Vector3 hand = men[i].At(Rig.HandL, Vector3.Zero), goes = hand - last[i];
                if (f > 60) jerk = Mathf.Max(jerk, (goes - went[i]).Length());
                (last[i], went[i]) = (hand, goes);
            }

            var at = was.Where(w => w != null).ToList();
            together = Math.Max(together, at.Count); if (at.Distinct().Count() < at.Count) twice++;
        }

        GD.Print($"MOMENTS ten minutes, 8 men: {string.Join(", ", seen.Select(s => $"{s.Key} {s.Value}"))}; {gaps.Average():0} s between two on the mean; {together} at once at most, {twice} frames with two at the same; left off {late:0.00} s after something happened; the left hand's hardest jerk {jerk * 100:0.0} cm a frame at 30");
        foreach (Soldier s in men) s.Free();
    }
}

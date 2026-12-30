using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Hexcom.Game.Interface;
using Hexcom.Rules.Battles;

namespace Hexcom.Game.Play;

// For --free-test --in-sight: with the key held past the end of a house, where a guard comes in sight who then notices him. Neither may stop him or make him falter,
// and what the guard has noticed has to stand on his tag, and be said, while he walks on.
public sealed partial class HandTest
{
    private async Task InSight(SiteView site)
    {
        await Frames(90);
        if (RaidScene.PastTheHouse(site.Site) is not { } way) { Check("there is a house to walk past", false); return; }
        for (var i = 0; i < 6 && _referee.View.Active is null; i++) await Next();
        var me = _referee.View.Active!;
        await Facing(me, way.Bearing);

        var (came, said, frame) = (new List<(int Frame, int Guard)>(), _playback.Noticed, 0);
        void Hears(BattleEvent e) { if (e is ContactChanged { Contact: { InView: true, Rung: >= Rung.Alerted } c, WasInView: false } && _stage.IsOurs(c.Observer)) came.Add((frame, c.Subject)); }
        _playback.Played += Hears;
        var rises = new List<(double At, Mind Mind, int Said)>();
        var slow = new List<string>();
        Check("nobody is in sight as he sets out", _hud.State.Enemies.Count == 0, $"{_hud.State.Enemies.Count}");

        // Without a screen the frames go by faster than the clock the rules think by: so it waits for that.
        var clock = System.Diagnostics.Stopwatch.StartNew();
        double played = 0, time = 0;
        float least = 99, went = 0;
        Mind? was = null;
        var halted = false;
        var last = Drawn(me.Id);
        _tookLast = GetProcessDeltaTime();
        Button(Key.W, true);
        for (; frame < 1200 && went < 10; frame++)
        {
            if (DisplayServer.GetName() == "headless" && (played += GetProcessDeltaTime()) - clock.Elapsed.TotalSeconds is > 0.001 and var early) System.Threading.Thread.Sleep((int)(1000 * early));
            await Frames(1);
            // At this signal all stands as the frame before left it, and so it is that one's time.
            var took = (float)Math.Max(1e-4, _tookLast);
            _tookLast = GetProcessDeltaTime();
            time += took;
            var by = Flat(Drawn(me.Id) - last);
            last = Drawn(me.Id);
            went += by;
            var mind = _hud.State.Enemies.FirstOrDefault(e => e.Mind is not null)?.Mind;
            if (mind > (was ?? Mind.Unaware)) rises.Add((time, mind.Value, _playback.Noticed - said));
            was = mind ?? was;
            // Until then he gathers way.
            if (time < 0.35) continue;
            least = Math.Min(least, by / took);
            if (by / took < 1) slow.Add($"{by / took:0.00} m/s at {went:0.0} m after {_playback.LastPlayed}, waits for {_playback.WaitsFor(me.Id)}");
            halted |= !_intent.Walking;
            if (halted || _intent.Offer is not null) break;
        }
        var by2 = _intent.StoppedBy;
        Button(Key.W, false);
        _playback.Played -= Hears;
        await Told();
        GD.Print($"sight: {went:0.0} m in {time:0.0} s, least {least:0.00} m/s; {came.Count} came in sight, {rises.Count} times a guard's mark went up ({string.Join(", ", rises.Select(r => $"{r.Mind} at {r.At:0.0} s"))}), said {_playback.Noticed - said} times; stopped by {by2}, offer {_intent.Offer is not null}");
        foreach (var s in slow.Take(8)) GD.Print($"sight:   {s}");
        Check("somebody came in sight on the way, and a guard's mark went up", came.Count > 0 && rises.Count > 0, $"{came.Count} {rises.Count}");
        Check("he never halted and never went slower than 1 m/s", !halted && went >= 10 && least >= 1, $"{halted} {went:0.0} m {least:0.00} m/s, {by2}");
        Check("each time it was said as the mark went up", rises.Count > 0 && rises.All(r => r.Said >= rises.IndexOf(r) + 1), string.Join(" ", rises.Select(r => r.Said)));
    }
}

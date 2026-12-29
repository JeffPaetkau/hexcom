using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Hexcom.Rules.Battles;

namespace Hexcom.Game.Play;

// For --step-test --long-run: he runs until the step that costs him points in his next turn, is asked once, runs on, and has them missing then.
public partial class HandTest
{
    private async Task FarRun()
    {
        await Frames(60);
        var limit = _referee.View.Rules.Paces.LongRun;
        for (var turn = 0; turn < 8; turn++)
        {
            var me = _referee.View.Active!;
            if (me.Ap < 95) { await Next(); continue; }
            if (me.Stance == Stance.Crouching) { _intent.Give(new StanceOrder(Stance.Standing)); await Told(); }
            _intent.SetPace(Gait.Run);
            await Frames(5);
            var full = me.Ap;
            for (var i = 0; i < 40 && !Asked() && me.Ap > 6 && _referee.View.Active == me; i++)
            {
                // Round whatever is in the way: a turn of his costs little.
                if (_intent.Next is not { Plan.Allowed: true, Asks: null }) { await Press(Key.E); await Told(); await Frames(20); continue; }
                await Press(Key.W);
                await Told();
                await Frames(5);
            }
            GD.Print($"hand: {me.Name} ran {me.MetresRun:0.0} m of {limit} with {full - me.Ap} points; {_intent.Next?.Asks ?? _intent.StoppedBy}");
            if (!Asked() || _referee.View.Active != me) { await Next(); continue; }

            var less = _intent.Next!.Plan.TiresBy;
            Check("the step that takes him over it asks for the key twice, with the rules' figure", me.MetresRun <= limit && _hud.State.Step?.Asks?.Contains($"{less} AP fewer next turn") == true, $"{me.MetresRun:0.0} m, {_hud.State.Step?.Asks}");
            await Frames(40);
            await Film("run-asks");
            var stood = me.Hex;
            await Press(Key.W);
            await Told();
            Check("once is not enough", me.Hex == stood && _intent.Next is { Armed: true });
            await ToSignal(GetTree().CreateTimer(0.5), SceneTreeTimer.SignalName.Timeout);
            await Press(Key.W);
            await Told();
            await Frames(20);
            // The plan counts the slope and the run does not: he can be asked a step too soon.
            for (var i = 0; i < 4 && me.Hex != stood && _referee.View.TiresBy(me) == 0; i++)
            {
                GD.Print($"hand: warned {i + 1} too soon, at {me.MetresRun:0.00} m");
                await Press(Key.W);
                await ToSignal(GetTree().CreateTimer(0.5), SceneTreeTimer.SignalName.Timeout);
                await Press(Key.W);
                await Told();
                await Frames(20);
            }
            Check("the second press runs on, and what it costs him is told", me.Hex != stood && me.MetresRun > limit && _referee.View.TiresBy(me) == less && _hud.State.Soldier?.TiresBy == less, $"{me.MetresRun:0.0} m, {_hud.State.Soldier?.TiresBy}");
            Check("and it is not asked again", !Asked(), $"{_intent.Next?.Asks}");
            await Film("run-told");
            for (var i = 0; i < 12; i++)
            {
                await Next();
                if (_referee.View.Active == me) break;
            }
            Check("in his next turn he has so many fewer, and the panel says why", _referee.View.Active == me && me.TiredBy == less && me.Ap == 100 - less && _hud.State.Soldier?.TiredBy == less, $"{me.Ap} points, {me.TiredBy}, {_hud.State.Soldier?.TiredBy}");
            await Film("run-tired");
            return;
        }
        Check("somebody could run so far", false);

        bool Asked() => _intent.Next is { Plan: { Allowed: true, TiresBy: > 0 } };
    }
}

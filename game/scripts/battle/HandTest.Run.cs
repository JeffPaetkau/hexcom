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
                Button(Key.W, true);
                for (var n = 0; n < 900 && (n < 10 || _intent.Strolling); n++) await Frames(1);
                Button(Key.W, false);
                await Told();
                await Frames(20);
            }
            GD.Print($"hand: {me.Name} ran {me.MetresRun:0.0} m of {limit} with {full - me.Ap} points; {_intent.Next?.Asks ?? _intent.StoppedBy}");
            if (!Asked() || _referee.View.Active != me) { await Next(); continue; }

            var less = _intent.LongRun!.Value;
            // By what the rules would take from him, not by the metres: they let him have a few centimetres over.
            GD.Print($"hand: he stands at {me.MetresRun:0.000} m and has {_referee.View.TiresBy(me)} AP fewer for it");
            Check("he stops before what takes him over it, and it asks for the key twice, with the rules' figure", _referee.View.TiresBy(me) == 0 && _hud.State.Step?.Asks?.Contains($"{less} AP fewer next turn") == true, $"{me.MetresRun:0.0} m, {_hud.State.Step?.Asks}");
            await Frames(40);
            await Film("run-asks");
            await Really(300);
            var stood = Drawn(me.Id);
            await Trod(Key.W);
            // The plan counts the slope and the run does not: he can be asked a step too soon.
            for (var i = 0; i < 4 && Flat(Drawn(me.Id) - stood) > 0.1f && _referee.View.TiresBy(me) == 0; i++)
            {
                GD.Print($"hand: warned {i + 1} too soon, at {me.MetresRun:0.00} m");
                await Trod(Key.W);
            }
            Check("pressed again he runs on, and what it costs him is told", Flat(Drawn(me.Id) - stood) > 0.1f && me.MetresRun > limit && _referee.View.TiresBy(me) == less && _hud.State.Soldier?.TiresBy == less, $"{me.MetresRun:0.0} m, {_hud.State.Soldier?.TiresBy}");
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

        bool Asked() => _intent.LongRun is not null;
    }
}

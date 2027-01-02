using System.Linq;
using System.Threading.Tasks;
using Godot;
using Hexcom.Game.Interface;
using Hexcom.Rules;
using Hexcom.Rules.Battles;

namespace Hexcom.Game.Play;

public sealed partial class HandTest
{
    /// <summary>Down and up with one key, the pace with the other, and the ground that shows what he would reach then.</summary>
    private async Task Stances()
    {
        Soldier Him() => _referee.View.Active!;
        ActionView Act(string id) => _intent.Actions.First(a => a.Id == id);
        async Task Changes()
        {
            await Press(Key.Key9);
            for (var i = 0; i < 900 && !(_intent.Open && !_referee.Busy); i++) await Frames(1);
            await Frames(3);
        }

        // Whoever has the core, where somebody has it.
        if (_referee.View.Own.FirstOrDefault(o => o.CarriesCore) is { } laden) { await Press(Key.F1 + laden.Id); await Frames(30); }
        if (Him().Stance == Stance.Crouching) await Changes();
        if (Him().CarriesCore)
        {
            await Press(Key.H);
            Check("with the core he walks, and H says why", _intent.Pace == Gait.Walk && Act("pace").Refusal == "Cannot run with the core", $"{_intent.Pace} {Act("pace").Refusal}");
            await Changes();
            Check("and crouching he sneaks with it", _intent.Pace == Gait.Crouched && Him().Stance == Stance.Crouching || Act("stance").Refusal is { } none && none.Contains("short"), $"{_intent.Pace} {Act("stance").Refusal} {Him().Ap} {_referee.Busy} {_intent.Open}");
            return;
        }

        var id = Him().Id;
        Check("9 gets him up", Him().Stance == Stance.Standing && Act("stance").Name == "Crouch", $"{Him().Stance} {Act("stance").Name}");
        await Press(Key.H);
        var run = _intent.Pace;
        await Press(Key.H);
        Check("standing, H changes between walk and run", run == Gait.Run && _intent.Pace == Gait.Walk && Act("pace").Refusal is null, $"{run} {_intent.Pace}");
        await Press(Key.H);
        var (running, ap) = (_intent.Shown, Him().Ap);

        Button(Key.Key9, true);
        await Really(500);
        var then = _intent.Shown;
        var place = _referee.View.Reach(Him(), Gait.Crouched).All.Count();
        await Picture();
        var (moved, hex) = (0, Him().Hex);
        if (_referee.View.Reach(Him(), Gait.Crouched).All.Where(r => r.Cost > 15 && Clear(r.Hex) && OnTheScreen(_intent.PlaceOf(r.Hex))).Select(r => (Hex?)r.Hex).FirstOrDefault() is { } to)
        {
            await Point(to);
            await Right(_at);
            await Frames(10);
            moved = Him().Hex == hex ? 0 : 1;
        }
        Button(Key.Key9, false);
        await Frames(4);
        Check("9 held shows how far he would sneak, and only shows it", then == place && then < running && moved == 0 && Him().Stance == Stance.Standing && Him().Ap == ap, $"{then} {place} {running} {moved} {Him().Stance}");
        Check("and then the ground is as it was", _intent.Shown == running, $"{_intent.Shown} {running}");

        await Changes();
        Check("9 gets him down, and he sneaks", Him().Id == id && Him().Stance == Stance.Crouching && _intent.Pace == Gait.Crouched && Act("stance").Name == "Stand up", $"{Him().Stance} {_intent.Pace}");
        await Press(Key.H);
        Check("crouching, H changes nothing and says why", _intent.Pace == Gait.Crouched && Act("pace").Refusal == "Stand up to walk or run", $"{_intent.Pace} {Act("pace").Refusal}");
        Check("what the ground shows is what he has left at a sneak", _intent.Shown == _referee.View.Reach(Him(), Gait.Crouched).All.Count());
        await Changes();
        Check("up again he runs as before", Him().Stance == Stance.Standing && _intent.Pace == Gait.Run, $"{Him().Stance} {_intent.Pace}");

        await ToTheLast();
    }

    /// <summary>He walks with the last of his points: the orders stay with him until he is there, and go on by themselves only then. Asked for meanwhile, another has them at once.</summary>
    private async Task ToTheLast()
    {
        Soldier Him() => _referee.View.Active!;
        var instant = _playback.Instant;
        try
        {
            foreach (var asked in new[] { false, true })
            {
                for (var k = 0; k < 12 && Him().Ap > 42; k++)
                {
                    await Press(Key.Key9);
                    for (var i = 0; i < 900 && !(_intent.Open && !_referee.Busy); i++) await Frames(1);
                    await Frames(3);
                }
                if (Him().Stance == Stance.Crouching) await Press(Key.Key9);
                for (var i = 0; i < 900 && !(_intent.Open && !_referee.Busy); i++) await Frames(1);
                await Still();
                var him = Him();
                if (_referee.View.Reach(him, _intent.Pace).All.Where(r => him.Ap - r.Cost < 8 && Clear(r.Hex) && OnTheScreen(_intent.PlaceOf(r.Hex))).OrderByDescending(r => r.Cost).Select(r => (Hex?)r.Hex).FirstOrDefault() is not { } far)
                { Check("somewhere to go with the last of his points", false, $"{him.Name} {him.Ap}"); return; }
                // Without a screen nobody walks: this once he does.
                _playback.Instant = false;
                await Point(far);
                await Right(_at);
                float Off() => Flat(_cast.Of(him.Id)!.Feet - _intent.PlaceOf(him.Hex));
                int? gone = null;
                var (off, frames, left) = (0f, 0, him.Ap);
                if (asked) { await Really(500); await Press(Key.Tab); }
                for (; frames < 1500 && gone is null; frames++)
                {
                    await Frames(1);
                    if (_intent.Chosen is { } now && now != him.Id) (gone, off) = (now, Off());
                }
                if (asked) Check("another asked for while he walks has the orders at once", gone is not null && off > 0.8f, $"{him.Name} {left} left, to {gone} after {frames} frames, {off:0.0} m before he was there");
                else Check("the orders go on by themselves only once he has arrived", gone is not null && off < 0.3f && left < 8, $"{him.Name} {left} left, to {gone} after {frames} frames, {off:0.0} m before he was there");
                for (var i = 0; i < 1500 && !(_playback.Idle && _intent.Open && !_referee.Busy); i++) await Frames(1);
                _playback.Instant = instant;
                await Frames(3);
            }
        }
        finally { _playback.Instant = instant; }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Hexcom.Rules.Battles;

namespace Hexcom.Game.Play;

// When the picture is cut to where it happens: every kill of ours, two shots in five, a grenade among people, and whoever is seen for the first time.
public sealed partial class Playback
{
    private const double OfShots = 0.4;

    /// <summary>The camera for it; null where there is none, as for a bot that plays without a picture.</summary>
    public ActionCamera? Action { get; set; }

    /// <summary>For tests: every shot, and not two in five.</summary>
    public bool EveryShot { get; set; }

    private readonly Random _cuts = new(7);

    /// <summary>The picture is of something that bursts. In one of a shot a burst has no business: who threw it nobody saw, and its dust would hide the man.</summary>
    private bool _ofBurst;

    private void Note(string what) { if (EveryShot) GD.Print($"cut {Action?.Cuts}: {what}, {Action?.Blocked} without a place so far; the last one stayed {Action?.After:0.00} s after a fall"); }

    /// <summary>
    /// Nothing but what the picture is of goes on while it is somewhere else: who is alerted by a shot, sees us or comes up is told when it is back, for
    /// nobody would have seen it. What a shot does to people may come after something of that kind, and then that has to go first.
    /// </summary>
    private bool Elsewhere(object next)
    {
        if (Action is not { Holding: true } action) return false;
        if (Hurrying) { action.CutBack(); return false; }
        if (next is not Snapshot && !Starts(next))
            foreach (var item in _waiting)
            {
                // The lamps go out in the picture of the core, for that is why.
                if (item is PowerCut && action.Of is { } of && _stage.Mission is { Carrier: { } carrier } && carrier == of.Id) return false;
                if (item is ShotFired { Round: > 1 } or Hurt or WentDown { FoundSo: false } or GrenadeBurst or GlassBroken or GasGrew or SmokeGrew) return false;
                if (item is Snapshot || Starts(item)) break;
            }
        HoldUntil(() => !action.Holding, 8 * Rate);
        return true;

        // Another thing altogether, with what comes of it.
        bool Starts(object item) => !_ofBurst && item is (GrenadeBurst or GasGrew or SmokeGrew) || item is ShotFired { Round: <= 1 } or ShotGlimpsed or GrenadeThrown or Knifed or TurnBegan or Stepped or Reacted;
    }

    /// <summary>A cut for what is about to be shown. True when it was made: the event begins a moment later, so that one sees first who it is.</summary>
    private bool CutTo(BattleEvent e)
    {
        if (Action is not { } action || Hurrying || Instant) return false;
        action.Told = "";
        _ofBurst = false;
        switch (e)
        {
            case ShotFired { Round: <= 1 } s when Drawn(s.Shooter) is { } shooter:
                var ours = _stage.IsOurs(s.Shooter);
                var target = Drawn(s.Aimed);
                var kills = ours && _waiting.TakeWhile(w => w is not Snapshot).Any(w => w is WentDown { FoundSo: false } d && d.By == s.Shooter && !_stage.IsOurs(d.Soldier));
                var quiet = ours && s.Weapon == "Silenced pistol";
                if (!(kills || quiet || EveryShot || _cuts.NextDouble() < OfShots)) return false;
                var at = target?.Chest ?? s.End.ToVector();
                // Of a kill every second is seen from beside the one who goes down.
                var close = kills && target is not null && _cuts.NextDouble() < 0.5;
                // One who has no idea, from behind and with next to no sound: both of them from the side, as with the knife.
                if (quiet && target is not null && shooter.Chest.DistanceTo(at) < 7f && action.Beside(shooter, target))
                {
                    Note($"{action.Told}; quiet shot at {shooter.Chest.DistanceTo(at):0} m");
                    _hud.CutTo(Tell(s, new List<ShotFired> { s }, false));
                    Hold(0.4);
                    return true;
                }
                // Past his head where it is when he shoots: until then he may well be down behind what he shoots over.
                // It is known beforehand whether it will reach him, and a hit belongs to somebody who is seen as it lands.
                var hits = target is not null && _waiting.TakeWhile(w => w is not Snapshot).Any(w => w is Hurt h && h.Soldier == target.Id || w is WentDown { FoundSo: false } d && d.Soldier == target.Id);
                if (!(close && action.CloseOn(target!, shooter.Chest, true) || action.OverShoulder(shooter, at, LeanEye(s, shooter), target, hits)
                    || target is not null && ((!hits || kills) && action.CloseOn(target, shooter.Chest, kills) || hits && action.CloseOnHit(target, shooter.Chest)))) return false;
                Note($"{(close ? "close wanted, " : "")}{(s.Leaning ? "leaning, " : "")}{action.Told}; {(kills ? "kill" : "shot")} of {(ours ? "ours" : "theirs")} at {shooter.Chest.DistanceTo(at):0} m");
                _hud.CutTo(Tell(s, new List<ShotFired> { s }, false));
                // Long enough to read who fires at whom.
                Hold(0.35);
                return true;
            case Knifed k when Drawn(k.By) is { } hand && Drawn(k.Soldier) is { Down: false } other:
                if (!action.Beside(hand, other)) { Note($"no cut: {action.Told}; {(k.Down ? "knife" : "knife that fails")}"); return false; }
                Note($"{action.Told}; {(k.Down ? "knife" : "knife that fails")}");
                // A breath before it, and nothing written over it.
                Hold(0.4);
                return true;
            case CoreTaken c when _stage.IsOurs(c.By) && Drawn(c.By) is { } taker && _site.CoreAt is { } core && core.DistanceTo(taker.Chest) < 3f:
                if (!action.At(taker, core)) { Note($"no cut: {action.Told}; core"); return false; }
                Note($"{action.Told}; core");
                // He turns to it while one sees what it is; what he does with it comes with the event.
                taker.Wanted = Bearings.From(taker.Feet, core, taker.Bearing);
                Hold(0.35);
                return true;
            default:
                return false;
        }
    }

    /// <summary>He turns to the core first: the rules let him work at it whichever way he looks, and what his hands do holds his feet where they are.</summary>
    private void WorksAtCore(Actor worker)
    {
        var turns = 0.0;
        // Out of his cover for as long as it takes, or he would stay with his shoulder to the stand.
        worker.Works = true;
        worker.Figure.Covers(null);
        Later(Action is { Holding: true } ? 2.4 : 1.2, () => worker.Works = false);
        if (_site.CoreAt is { } core)
        {
            worker.Wanted = Bearings.From(worker.Feet, core, worker.Bearing);
            turns = Mathf.Abs(Bearings.Difference(worker.Bearing, worker.Wanted)) / 260f;
        }
        if (turns < 0.05) worker.Figure.Do(Deed.Use, 0.9f);
        else Hold(turns + 0.1, () => worker.Figure.Do(Deed.Use, 0.9f));
    }

    /// <summary>It is done and he has let go of him: a breath, and back.</summary>
    private void Laid() => Action?.Done(0.5f);

    /// <summary>
    /// The core is out of its stand: the lamps feel it, and go out if what comes of it says so. Then back, with the camera turned the way he has to go now, which is to
    /// the nearest way out; and only there is it said.
    /// </summary>
    private void Lifted(CoreTaken c, Action say, bool felt = false)
    {
        if (!felt) _site.Falter();
        var cut = Action is { Holding: true };
        if (_cast.Of(c.By) is { } taker && _stage.Mission is { Exits: { Count: > 0 } exits } && !Instant)
        {
            var out_ = exits.Select(e => new Vector3((float)e.At.X, taker.Feet.Y, (float)e.At.Z)).MinBy(e => e.DistanceTo(taker.Feet));
            _eye.Toward(taker.Feet, out_, atOnce: cut);
        }
        if (!cut) { say(); Hold(0.6); return; }
        Action!.Done(1.3f);
        HoldUntil(() => Action is not { Holding: true }, 5 * Rate, say);
    }

    /// <summary>Somebody new in sight while it is quiet is cut to, one for a group; and then nobody need glide there first.</summary>
    private bool WillMeet(ContactChanged c) => Action is not null && !Hurrying && !Instant && !_stage.Fighting && _clock - _bannered > 60 && _stage.ArrivedOf(c.Observer) is not null;

    /// <summary>He has come into view and stands there: his face, and not his back, or past the shoulder of whoever saw him.</summary>
    private void Meet(int subject, int observer)
    {
        if (Action is not { } action || Hurrying || Drawn(subject) is not { Down: false } met) return;
        action.Told = "";
        _ofBurst = false;
        var finder = _cast.Of(observer);
        var face = action.CloseOn(met, met.Chest + Bearings.Ahead(met.Bearing) * 3f);
        if (face || finder is { Down: false } && action.OverShoulder(finder, met.Chest, null, met))
        {
            Note($"{action.Told}; first seen at {finder?.Feet.DistanceTo(met.Feet):0} m, {(face ? "his face" : "over the shoulder")}");
            action.Done(1.6f);
            return;
        }
        Note($"no cut: {action.Told}; first seen");
        _eye.Look(met.Feet);
        Hold(0.8 * Rate);
    }

    /// <summary>A shot has done what it does: the picture stays for a moment; where somebody falls, until he is down and hardly longer.</summary>
    private void SawIt(IReadOnlyList<Actor> fallen)
    {
        if (fallen.Count == 0) Action?.Done(1.2f);
        else Action?.Done(0.7f, () => fallen.All(one => one.Figure.HeadTop.Y < one.Feet.Y + 0.5f || Lies(one.Id)));
    }

    /// <summary>Something to burst is on its way there: seen from near by, if it comes down among people.</summary>
    private void SeesItBurst(Vector3 from, Vector3 to)
    {
        if (Action is not { } action || Hurrying || Instant || _waiting.Count == 0) return;
        // Those it hurts first, and of them those it kills; if it hurts nobody, whoever had it fall beside him.
        var comes = _waiting.TakeWhile(w => w is not Snapshot).ToList();
        var near = _cast.All.Where(a => !a.Down && Seen(a.Id) && a.Feet.DistanceTo(to) < 6f)
            .OrderBy(a => comes.Any(c => c is WentDown { FoundSo: false } d && d.Soldier == a.Id) ? 0 : comes.Any(c => c is Hurt h && h.Soldier == a.Id) ? 1 : 2).ThenBy(a => a.Feet.DistanceTo(to)).ToList();
        if (near.Count == 0 || comes.OfType<GrenadeBurst>().FirstOrDefault() is not { } bang) return;
        action.Told = "";
        _ofBurst = true;
        var any = action.Burst(to, from, near.Take(3).ToList(), _effects.HazeToCome(to, (float)bang.Radius));
        Note(any ? $"{action.Told}; grenade among {near.Count}, of {action.Of!.Id}{(action.Opens is { } home ? $", {home} open" : "")}" : $"no cut: {action.Told}; grenade among {near.Count}");
    }
}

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
                if (!(kills || EveryShot || _cuts.NextDouble() < OfShots)) return false;
                var at = target?.Chest ?? s.End.ToVector();
                // Of a kill every second is seen from beside the one who goes down.
                var close = kills && target is not null && _cuts.NextDouble() < 0.5;
                // Past his head where it is when he shoots: until then he may well be down behind what he shoots over.
                if (!(close && action.CloseOn(target!, shooter.Chest, true) || action.OverShoulder(shooter, at, LeanEye(s, shooter), target) || target is not null && action.CloseOn(target, shooter.Chest, kills))) return false;
                Note($"{(close ? "close wanted, " : "")}{(s.Leaning ? "leaning, " : "")}{action.Told}; {(kills ? "kill" : "shot")} of {(ours ? "ours" : "theirs")} at {shooter.Chest.DistanceTo(at):0} m");
                _hud.CutTo(Tell(s, new List<ShotFired> { s }, false));
                // Long enough to read who fires at whom.
                Hold(0.35);
                return true;
            default:
                return false;
        }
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
        if (near.Count == 0) return;
        action.Told = "";
        _ofBurst = true;
        var any = action.Burst(to, from, near.Take(3).ToList());
        Note(any ? $"{action.Told}; grenade among {near.Count}, of {action.Of!.Id}{(action.Opens is { } home ? $", {home} open" : "")}" : $"no cut: {action.Told}; grenade among {near.Count}");
    }
}

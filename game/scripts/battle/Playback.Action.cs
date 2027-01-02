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

    private void Note(string what) { if (EveryShot) GD.Print($"cut {Action?.Cuts}: {what}, {Action?.Blocked} without a place so far"); }

    /// <summary>Nothing new begins, and no order is asked for, until the picture is back where the player had it.</summary>
    private bool Elsewhere(BattleEvent e)
    {
        if (Action is not { Holding: true } action) return false;
        if (Hurrying) { action.CutBack(); return false; }
        if (e is not (TurnBegan or TurnEnded or Stepped or ShotFired { Round: <= 1 } or ShotGlimpsed or GrenadeThrown or Knifed or StanceChanged or Turned or ContactChanged or Reacted)) return false;
        HoldUntil(() => !action.Holding, 8 * Rate);
        return true;
    }

    /// <summary>A cut for what is about to be shown. True when it was made: the event begins a moment later, so that one sees first who it is.</summary>
    private bool CutTo(BattleEvent e)
    {
        if (Action is not { } action || Hurrying || Instant) return false;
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
                Note($"{action.Told}; {(kills ? "kill" : "shot")} of {(ours ? "ours" : "theirs")} at {shooter.Chest.DistanceTo(at):0} m");
                _hud.CutTo(Tell(s, new List<ShotFired> { s }, false));
                // Long enough to read who fires at whom.
                Hold(0.35);
                return true;
            case ContactChanged c when Cast.Drawn(c.Contact) && !_announced.Contains(c.Subject) && !_stage.Fighting && Drawn(c.Subject) is { Down: false } met && _stage.ArrivedOf(c.Observer) is { } observer:
                // His face, and not his back; or past the shoulder of whoever saw him.
                var face = action.CloseOn(met, met.Chest + Bearings.Ahead(met.Bearing) * 3f);
                if (!face && !(_cast.Of(observer.Id) is { Down: false } finder && action.OverShoulder(finder, met.Chest, null, met))) return false;
                Note($"first seen at {At(observer).DistanceTo(met.Feet):0} m, {(face ? "his face" : "over the shoulder")}");
                action.Done(1.5f);
                Hold(0.2);
                return true;
            default:
                return false;
        }
    }

    /// <summary>A shot has done what it does: the picture stays for a moment, and longer for somebody who falls.</summary>
    private void SawIt(bool fell) => Action?.Done(fell ? 2.2f : 1.2f);

    /// <summary>Something to burst is on its way there: seen from near by, if it comes down among people.</summary>
    private void SeesItBurst(Vector3 from, Vector3 to)
    {
        if (Action is not { } action || Hurrying || Instant || !_cast.All.Any(a => !a.Down && Seen(a.Id) && a.Feet.DistanceTo(to) < 6f)) return;
        if (action.On(to, from)) Note("grenade");
    }
}

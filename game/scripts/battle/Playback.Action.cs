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
                // Long enough to read who fires at whom. Whoever has ducked meanwhile behind what he stands at is gone to, for a hit belongs to somebody who is seen.
                Hold(0.35, () =>
                {
                    if (!hits || target is not { } struck || !action.Loses(struck)) return;
                    // Two pictures in a fifth of a second would be a flicker: each is there long enough to be read.
                    HoldUntil(() => action.Since > 0.5f || !action.Holding, 2 * Rate, () =>
                    {
                        if (!action.Loses(struck) || !action.CloseOnHit(struck, shooter.Chest)) return;
                        Note($"{action.Told}; he has ducked, so to him");
                        Hold(0.3 * Rate);
                    });
                });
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

    /// <summary>Who has come into view and is still to be gone to: all those of one moment together.</summary>
    private readonly List<(int Subject, int Observer)> _meeting = new();

    private Sighting? _sighting;

    /// <summary>The line between two, which is made when it is first needed.</summary>
    private Sighting Join
    {
        get
        {
            if (_sighting is null) AddChild(_sighting = new Sighting());
            return _sighting;
        }
    }

    /// <summary>Another new one of theirs comes into view before anything else happens.</summary>
    private bool MoreToMeet()
        => _waiting.TakeWhile(w => w is not (Snapshot or Stepped or TurnBegan or ShotFired or Reacted)).OfType<ContactChanged>().Any(c => _stage.IsOurs(c.Observer) && Cast.Drawn(c.Contact) && !_announced.Contains(c.Subject));

    /// <summary>
    /// The nearest of them is flown to, by whoever saw him, and the others are marked. Of him his face if he half looks this way, but always from the side he is seen from: a
    /// lens that had gone round him would leave nobody knowing where he stands.
    /// </summary>
    private void Meet()
    {
        var all = _meeting.Select(m => (Man: Drawn(m.Subject), Finder: _cast.Of(m.Observer), m.Observer)).Where(m => m.Man is { Down: false }).OrderBy(m => m.Finder?.Feet.DistanceTo(m.Man!.Feet) ?? 99).ToList();
        _meeting.Clear();
        if (Action is not { } action || Hurrying || all.Count == 0) return;
        var (met, finder) = (all[0].Man!, all[0].Finder is { Down: false } one ? one : null);
        var others = all.Skip(1).Select(m => m.Man!.Feet).ToList();
        action.Told = "";
        _ofBurst = false;
        var from = finder?.Feet ?? met.Feet + Bearings.Ahead(met.Bearing);
        var side = Bearings.From(met.Feet, from);
        var found = action.CloseOn(met, met.Chest + Bearings.Ahead(side + Mathf.Clamp(Bearings.Difference(side, met.Bearing), -50f, 50f)) * 3f)
            || finder is not null && action.OverShoulder(finder, met.Chest, null, met);
        action.FlyTo(met, finder, others);
        Join.Of(met, finder, others, alone: false);
        if (finder is not null) _hud.Sights(_stage.ArrivedOf(all[0].Observer)?.Name ?? "Somebody", NameOf(met.Id), Mathf.RoundToInt(from.DistanceTo(met.Feet)), Whereabouts(from, met.Feet));
        Note($"{(found ? "" : "no place for a picture of him, ")}{action.Told}; {NameOf(met.Id)}{(met.Feet.Y - _site.GroundAt(met.Feet.X, met.Feet.Z) > 1.5f ? " up there" : "")} first seen at {from.DistanceTo(met.Feet):0} m with {others.Count} more");
    }

    /// <summary>By a house if he is at one, and else which way from him who sees him.</summary>
    private string Whereabouts(Vector3 from, Vector3 at)
    {
        var plan = new Rules.Sites.Point(at.X, at.Z);
        foreach (var building in _site.Site.Buildings)
        {
            var name = building.Id switch { "main" => "the command block", "shed" => "the generator hut", _ => "the " + building.Name.ToLowerInvariant() };
            if (Rules.Sites.Plan.Inside(building.Outline, plan)) return "in " + name;
            for (var i = 0; i < building.Outline.Count; i++)
            {
                Rules.Sites.Point a = building.Outline[i], b = building.Outline[(i + 1) % building.Outline.Count];
                var near = Geometry2D.GetClosestPointToSegment(new Vector2(at.X, at.Z), new Vector2((float)a.X, (float)a.Z), new Vector2((float)b.X, (float)b.Z));
                if (near.DistanceTo(new Vector2(at.X, at.Z)) < 4f) return "at " + name;
            }
        }
        return Bearings.Words(Bearings.From(from, at));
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
        // Those it hurts first, and of them those it kills; if it hurts nobody, whoever had it fall beside him, and not behind a wall.
        var comes = _waiting.TakeWhile(w => w is not Snapshot).ToList();
        var ranked = _cast.All.Where(a => !a.Down && Seen(a.Id) && a.Feet.DistanceTo(to) < 6f)
            .Select(a => (Man: a, Rank: comes.Any(c => c is WentDown { FoundSo: false } d && d.Soldier == a.Id) ? 0 : comes.Any(c => c is Hurt h && h.Soldier == a.Id) ? 1 : 2))
            .Where(a => a.Rank < 2 || action.Reaches(to, a.Man)).OrderBy(a => a.Rank).ThenBy(a => a.Man.Feet.DistanceTo(to)).ToList();
        var (near, harmed) = (ranked.Select(a => a.Man).ToList(), ranked.Count(a => a.Rank < 2));
        if (comes.OfType<GrenadeBurst>().FirstOrDefault() is not { } bang) return;
        if (near.Count == 0)
        {
            Note($"no cut: grenade at {to:0.0} that reaches nobody in sight");
            return;
        }
        action.Told = "";
        _ofBurst = true;
        var any = action.Burst(to, from, near.Take(3).ToList(), harmed, _effects.HazeToCome(to, (float)bang.Radius));
        Note(any ? $"{action.Told}; grenade among {near.Count}, {harmed} hurt, of {action.Of!.Id}{(action.Opens is { } home ? $", {home} open" : "")}" : $"no cut: {action.Told}; grenade among {near.Count}, {harmed} hurt");
    }
}

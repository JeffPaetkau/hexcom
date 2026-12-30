using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Grounds;

namespace Hexcom.Rules.Battles;

// An action as it runs, and the moments at which others may act inside it. The points an action costs are a clock: a reaction that starts at
// one tick and costs so many lands that many later, against wherever the mover has got to.
public sealed partial class Battle
{
    /// <summary>An order being carried out: a walk along its steps, or something done on the spot.</summary>
    private sealed class Running
    {
        public Running(Soldier subject, int began, IReadOnlyList<PathStep> steps) => (Subject, Began, Steps) = (subject, began, steps);

        /// <summary>Whom any reaction is to.</summary>
        public readonly Soldier Subject;

        public readonly int Began;

        /// <summary>For a move: how he goes.</summary>
        public Gait Gait;
        public readonly IReadOnlyList<PathStep> Steps;

        /// <summary>The step he has reached.</summary>
        public int At;

        public int Tick;

        /// <summary>He was stopped by somebody he had not seen.</summary>
        public bool Stopped;

        /// <summary>For a move: whom he had in his own view as it began, and whom at any time since. Null for somebody relaxed, who goes his way, or told to keep looking the way he does.</summary>
        public HashSet<int>? Had, Seen;

        /// <summary>What he does one after the other without moving from the spot, each at its tick.</summary>
        public readonly Queue<Doing> Acts = new();

        /// <summary>What he threw has left his hand.</summary>
        public bool Thrown;

        /// <summary>From this tick on there is a shut door between him and those behind it.</summary>
        public (int Tick, HashSet<int> From)? Shuts;

        /// <summary>For an ambush: who gave the signal. The answers are then his own side's.</summary>
        public Soldier? Springer;

        /// <summary>He is walked by hand, and this is a piece of it.</summary>
        public bool ByHand;

        /// <summary>It is a piece of a walk by hand, by strides or from hex to hex, and what has been begun against him goes on into the next.</summary>
        public Walk? Of;

        /// <summary>He has halted: those who were asked before and had no shot, because he was as good as gone, are asked once more if they have one now.</summary>
        public HashSet<int>? Again;

        /// <summary>The friends who make room for him on this piece.</summary>
        public IReadOnlyList<MakesRoom> Room = Array.Empty<MakesRoom>();

        /// <summary>What comes after it, if he is still up.</summary>
        public Action? Then;

        public HashSet<int> Asked { get; init; } = new();

        /// <summary>The guards who let a shot go, and at what chance. Infinite for whoever has been asked again: a third time there is not.</summary>
        public Dictionary<int, double> Declined { get; init; } = new();
        public readonly List<Pending> Pending = new();

        public bool Walking => !Stopped && At + 1 < Steps.Count;

        /// <summary>For a piece of a walk: how the others expect it to go on.</summary>
        public Func<IReadOnlyList<PathStep>>? Foresees;

        private IReadOnlyList<PathStep>? _way;

        /// <summary>The steps he takes, and after them those everybody expects of him: by these the others choose what to do, and when.</summary>
        public IReadOnlyList<PathStep> Way => _way ??= Foresees?.Invoke() ?? Steps;

        /// <summary>Where he will be at a tick, if nothing else stops him.</summary>
        public Where WhereAt(int tick)
        {
            if (Steps.Count == 0) return Subject.Where;
            var at = At;
            while (at + 1 < Way.Count && Way[at + 1].Tick <= tick) at++;
            return Way[at].Where;
        }

        /// <summary>Which way he will be facing then.</summary>
        public double FacingAt(int tick)
        {
            var at = At;
            while (at + 1 < Way.Count && Way[at + 1].Tick <= tick) at++;
            return Steps.Count == 0 || at == At ? Subject.Facing : Way[at].Facing;
        }
    }

    /// <param name="NeedsHim">Nothing comes of it once he is out of it. What has left his hand goes off without him.</param>
    private sealed record Doing(int Tick, bool NeedsHim, Action Do);

    /// <summary>A reaction on its way: first its start, then its landing.</summary>
    private sealed record Pending(int At, bool Lands, ReactionOffer Offer, ReactionOption Option);

    private Running? _running;

    private void Run(Running running)
    {
        _running = running;
        GoOn();
    }

    /// <summary>Carry the running action on to its end, or to the next moment somebody has to answer.</summary>
    private void GoOn()
    {
        var run = _running!;

        if (run.Steps.Count == 0 && run.Subject.InPlay && Offer(run)) return;
        if (AskToStop()) return;

        while (true)
        {
            if (run.Subject.InPlay && run.Walking)
            {
                var next = run.Steps[run.At + 1];
                Overtake(run.Began + next.Tick - 1);
                LandThrough(run, next.Tick - 1);
                if (!run.Subject.InPlay) continue;

                Clock = run.Began + next.Tick;
                run.Tick = next.Tick;
                if (!TakeStep(run, run.Steps[run.At], next)) continue;

                LandThrough(run, next.Tick);
                Flush();
                if (run.Subject.InPlay && Offer(run)) return;
                if (AskToStop()) return;
            }
            else if (NextAct(run) is { } act)
            {
                Overtake(run.Began + act.Tick - 1);
                LandThrough(run, act.Tick - 1);
                if (NextAct(run) != act) continue;

                run.Acts.Dequeue();
                Clock = run.Began + act.Tick;
                run.Tick = act.Tick;
                act.Do();
                LandThrough(run, act.Tick);
                Flush();
                if (run.Subject.InPlay && Offer(run)) return;
                if (AskToStop()) return;
            }
            else if (run.Pending.Count > 0 && (run.Of is null || run.Stopped || !run.Subject.InPlay)) LandThrough(run, run.Pending.Min(p => p.At));
            else if (_due.Any(d => d.Kind == DueKind.Stop)) Overtake(_due.Where(d => d.Kind == DueKind.Stop).Min(d => d.At));
            else if (AskToStop()) return;
            else break;
        }

        if (run.Steps.Count > 0 && run.Subject.InPlay)
        {
            TurnToNewcomer(run);
            PickOut(run.Subject);
            if (!run.ByHand) Note(new MoveEnded(run.Subject.Id, run.Subject.Hex), Audience(run.Subject));
        }

        run.Of?.Flights.AddRange(run.Pending.Select(p => p with { At = run.Began + p.At }));
        _running = null;
        _startled.Clear();
        CheckVerdict();
        if (_verdict == Verdict.Undecided && Active is { InPlay: false }) EndTurn();
        else if (_verdict == Verdict.Undecided) run.Then?.Invoke();
    }

    /// <summary>One stride: a door if there is one, the sound of it, and a look for everybody who had a view of it.</summary>
    private bool TakeStep(Running run, PathStep from, PathStep to)
    {
        var s = run.Subject;
        var began = run.Began + from.Tick;
        if ((to.Free ? InTheWay(s, to) : Standing(to.Hex) ?? Opponents(s).FirstOrDefault(o => Field.Brushes(from.Spot, to.Spot, Field.Stand(o.Where)))) is { } someone && someone != s && (someone.Side != s.Side || run.At + 2 >= run.Steps.Count))
        {
            // Round a corner and into somebody. He stops short, gets back what he did not spend, and they both know it.
            run.Stopped = true;
            var back = run.Steps[^1].Tick - from.Tick;
            Clock = Math.Max(Clock, began);
            if (to.Door is not null && Field.ShutBetween(from.Hex, to.Hex) is { } between)
            {
                // The door comes first: it is open now, and there he stands.
                var price = s.Stats.Costs.Handle(Rules.Prices.Door);
                back = Math.Max(0, back - price);
                Clock += price;
                MoveDoor(s, between, DoorState.Open, Clock);
            }

            GiveBack(run, back);
            StepAside(s);
            _ranInto.Add(someone.Hex);
            if (someone.Side != s.Side)
            {
                Raise(Of(s, someone), Rules.Noticing.Engaged, LearnedBy.Sight, someone.Hex, 0);
                Raise(Of(someone, s), Rules.Noticing.Engaged, LearnedBy.Sight, s.Hex, 0);
                SettleAll(s);
            }

            return false;
        }

        // He had not known that somebody lies there, and does not stop on top of him.
        if (run.At + 2 >= run.Steps.Count && (to.Free ? LiesAt(to.Spot) : Fallen(to.Hex)) is not null)
        {
            run.Stopped = true;
            GiveBack(run, run.Steps[^1].Tick - from.Tick);
            Clock = Math.Max(Clock, began);
            StepAside(s);
            FindBodies(s);
            return false;
        }

        var before = InViewOf(s.Side.Other(), s);
        if ((to.Free ? Field.ShutAcross(from.Spot, to.Spot) : Field.ShutBetween(from.Hex, to.Hex)) is { } shut)
        {
            if (to.Door is null)
            {
                // He had thought it stood open. He finds it shut, and thinks again.
                run.Stopped = true;
                GiveBack(run, run.Steps[^1].Tick - from.Tick);
                Clock = Math.Max(Clock, began);
                if (_mistaken[(int)s.Side].Contains(shut)) Learn(s, shut, Clock, asItHappened: false, forced: false);
                StepAside(s);
                return false;
            }

            MoveDoor(s, shut, DoorState.Open, began);
        }

        s.Where = to.Where;
        s.Facing = to.Facing;
        if (_gas.Values.FirstOrDefault(g => g.Covers.Contains(s.Hex)) is { } gas) Breathe(s, gas, began);
        var metres = from.Where.Plan.DistanceTo(to.Where.Plan);
        s.Record.MetresMoved += metres;
        if (run.Gait == Gait.Run) s.MetresRun += metres;
        run.At++;

        // Before the last look, so that whoever came up on the way is not lost by it.
        if (!run.Walking) TurnToNewcomer(run);
        Watch(s, to.Tick - from.Tick, moving: true, run.Gait);
        run.Seen?.UnionWith(InHisView(s));
        var after = InViewOf(s.Side.Other(), s);
        var own = new Stepped(s.Id, from.Hex, to.Hex, from.Spot, to.Spot, to.Kind, s.Stance, to.Facing, to.Tick - from.Tick, after)
        {
            Squeezes = to.Squeezes, Room = to.Room, Over = to.Over ?? (to.Free ? LiesAt(to.Spot) : Fallen(to.Hex))?.Id, Gait = run.Gait, Free = run.ByHand, Passing = to.Passing,
        };

        // The others are not told of a man they do not see by the way somebody else makes room for him.
        var others = s.Side.Other();
        var told = own with
        {
            Squeezes = own.Squeezes is { } friend && InViewOf(others, _everyone[friend]) ? friend : null, Over = own.Over is { } body && KnownFallen(others, _everyone[body]) ? body : null,
        };
        if (told.Squeezes is null) told = told with { Room = default };
        if (told == own || !(before || after)) Note(own, s.Side.Flag() | (before || after ? others.Flag() : Sides.None), began);
        else
        {
            Note(own, s.Side.Flag(), began);
            Note(told, others.Flag(), began);
        }

        foreach (var makes in run.Room.Where(m => m.Leaves >= from.Tick && m.Leaves < to.Tick))
            Note(new MadeRoom(makes.Soldier, makes.For, makes.Passing, makes.Home, makes.Aside, makes.There - makes.Leaves, makes.Returns - makes.Leaves, makes.Back - makes.Leaves), s.Side.Flag(), run.Began + makes.Leaves);
        if (run.ByHand) Tread(s, run.Gait, metres);
        else Footfall(s, run.Gait, metres);
        return true;
    }

    private void Footfall(Soldier s, Gait gait, double metres)
        => Sound(s, s.Where, NoiseKind.Footsteps, Rules.Noise.Of(gait) * s.Stats.Loudness, Rules.Noise.FootfallGain * metres);

    private IEnumerable<int> InHisView(Soldier s) => Opponents(s).Where(o => Of(s, o).InView).Select(o => o.Id);

    /// <summary>
    /// He came upon somebody on his way, and can still see him from where he stops if he looks: then he ends the move facing him, for nothing. Only if
    /// that is the one opponent in sight, for with two of them it is his to choose.
    /// </summary>
    private void TurnToNewcomer(Running run)
    {
        if (run.Seen is null || run.Had is null) return;
        var s = run.Subject;
        var inSight = Opponents(s).Where(o => run.Seen.Contains(o.Id) && Field.Exposure(s.Where, s.Stance, o.Where, o.Stance, s.Alertness >= Alertness.Alert, Leans(o, s.Where)) >= Rules.Noticing.LeastExposure
                                              && Metres(s.Where, o.Where) <= Rules.Noticing.FarthestMetres).Take(2).ToList();
        if (inSight.Count == 1 && !run.Had.Contains(inSight[0].Id) && Bearing.Of(s.Where, inSight[0].Where) is { } toward && Bearing.Apart(s.Facing, toward) >= 1) Face(s, toward, 0);
    }

    /// <summary>Stopped while passing a friend or stepping over somebody, he does not end up standing on him.</summary>
    private void StepAside(Soldier s)
    {
        if (s.Free is not null)
        {
            BackToRoom(s);
            return;
        }

        if (_everyone.FirstOrDefault(o => o != s && (o.InPlay || o.Down) && o.Hex == s.Hex) is not { } there) return;
        if (Field.Nearest(Field.Stand(s.Where).Plan, h => Standing(h) is not null || Fallen(h) is not null) is not { } free) return;

        // It costs him nothing, but it is a step like any other to whoever watches.
        Spot from = Field.Stand(s.Where), to = Field.Stand(free);
        var step = new Stepped(s.Id, s.Hex, free, from, to, StepKind.Walk, s.Stance, s.Facing, 2, InViewOf(s.Side.Other(), s))
        {
            Squeezes = there.InPlay ? there.Id : null, Room = there.InPlay ? Field.RoomBeside(from, to, from) : default,
        };
        s.Hex = free;
        Note(step, s.Side.Flag());
        if (step.ToView) Note(step with { Squeezes = null, Room = default }, s.Side.Other().Flag());
    }

    // ---- the window ----

    /// <summary>Whether anybody has something to choose at this moment; if so the battle stops here for the answers.</summary>
    private bool Offer(Running run)
    {
        var offers = new List<ReactionOffer>();
        var subject = run.Subject;
        var sprung = run.Springer is not null;

        if (!sprung)
        {
            foreach (var reactor in Opponents(subject))
            {
                if (run.Asked.Contains(reactor.Id))
                {
                    if (SecondThought(run, reactor) is { } second) offers.Add(second);
                    continue;
                }

                var watching = reactor.Held is { } arc && Of(reactor, subject).InView && arc.Covers(Bearing.Of(reactor.Where, subject.Where) ?? arc.Bearing);

                // A trap closes when there is something in it, not at the first glimpse across the yard.
                if (watching && reactor.Held!.Ambush && AmbushOffer(run, reactor) is { } ready && BestChance(ready) >= Rules.Reactions.AskChance) sprung = true;
                else if (watching && !reactor.Held!.Ambush && HeldOffer(run, reactor) is { } held) offers.Add(held);
                else if (_startled.Contains((reactor.Id, subject.Id)) && SurpriseOffer(run, reactor) is { } surprise && (run.Again?.Contains(reactor.Id) != true || BestChance(surprise) > 0)) offers.Add(surprise);
            }
        }

        if (sprung)
            foreach (var member in Armed(run.Springer ?? Opponents(subject).First(), subject))
            {
                offers.RemoveAll(o => o.Reactor == member.Id);
                if (AmbushOffer(run, member) is { } trap) offers.Add(trap);
            }

        if (run.Of is { } walk)
        {
            walk.Missed.UnionWith(_startled.Where(x => x.Subject == subject.Id && !run.Asked.Contains(x.Observer)).Select(x => x.Observer));
            walk.Missed.ExceptWith(offers.Where(o => BestChance(o) > 0).Select(o => o.Reactor));
        }

        _startled.Clear();
        foreach (var quiet in offers.Where(o => !WorthAsking(run, o)).ToList())
        {
            offers.Remove(quiet);
            Carry(run, quiet, Unasked(run, quiet));
        }

        if (offers.Count == 0) return false;

        foreach (var offer in offers) run.Asked.Add(offer.Reactor);
        var asked = _everyone[offers[0].Reactor].Side;
        Window = new ReactionWindow(asked, subject.Id, run.Tick, run.Steps.Count > 0 ? run.Steps[^1].Tick : run.Tick, offers.OrderBy(o => o.Reactor).ToList());
        Note(new WindowOpened(asked, subject.Id), asked.Flag());
        Flush();
        return true;
    }

    /// <summary>He let this man go as a poor mark, and now he is a good one.</summary>
    private ReactionOffer? SecondThought(Running run, Soldier reactor)
    {
        if (Rules.Reactions.SecondThought <= 0 || !run.Declined.TryGetValue(reactor.Id, out var before) || double.IsInfinity(before) || before * Rules.Reactions.SecondThought > 1) return null;
        if (_atALoss.Contains(reactor.Id) || _due.Any(d => d.Who == reactor) || ShotOut(reactor) || !Of(reactor, run.Subject).InView || reactor.Held is { Ambush: true }) return null;
        var watching = reactor.Held is { } arc && arc.Covers(Bearing.Of(reactor.Where, run.Subject.Where) ?? arc.Bearing);
        if ((watching ? HeldOffer(run, reactor) : SurpriseOffer(run, reactor)) is not { } offer || BestChance(offer) < before * Rules.Reactions.SecondThought) return null;
        run.Declined[reactor.Id] = double.PositiveInfinity;
        return offer;
    }

    /// <summary>Those of a side lying in wait who can see the prey.</summary>
    private IEnumerable<Soldier> Armed(Soldier of, Soldier prey)
        => _everyone.Where(m => m.InPlay && m.Side == of.Side && m.Held is { Ambush: true } && Of(m, prey).InView);

    private ReactionOffer? HeldOffer(Running run, Soldier reactor)
    {
        // He may wait for the moment, anywhere on the way still to go, when most of him shows.
        var options = new List<ReactionOption>();
        foreach (var mode in reactor.Weapon.Modes)
        {
            var cost = reactor.Stats.Costs.Shot(mode.Ap);
            if (cost > reactor.Bank || WeaponRefusal(reactor, mode) is not null) continue;

            ReactionOption? best = null;
            foreach (var start in Starts(run, cost))
            {
                var at = run.WhereAt(start + cost);
                if (!reactor.Held!.Covers(Bearing.Of(reactor.Where, at) ?? reactor.Held.Bearing)) continue;
                if (Aimed(run, reactor, mode, start, cost, Rules.Reactions.Aim(reactor.Held)) is { } o && (best is null || o.Worth > best.Worth + 0.2)) best = o;
            }

            if (best is not null && best.Shot!.Chance >= Rules.Reactions.LeastChance) options.Add(best);
        }

        // He is set to shoot, but a man who walks by none the wiser is not worth the whole raid.
        var quietly = reactor.Side == Side.Player && Quiet(reactor.Side) && DangerTo(run, reactor) == Danger.None && Unnoticed(Of(reactor, run.Subject));
        return Made(run, reactor, ReactionKind.Overwatch, reactor.Bank, options, holding: 0, quietly);
    }

    private static IEnumerable<int> Starts(Running run, int cost)
    {
        yield return run.Tick;
        for (var i = run.At + 1; i < run.Way.Count; i++)
            if (run.Way[i].Tick - cost > run.Tick) yield return run.Way[i].Tick - cost;
    }

    private ReactionOffer? AmbushOffer(Running run, Soldier member)
    {
        var options = new List<ReactionOption>();
        foreach (var mode in member.Weapon.Modes)
        {
            var cost = member.Stats.Costs.Shot(mode.Ap) + TurnToShoot(member, member.Where, member.Facing, run.Subject.Where, member.Alertness);
            if (cost > member.Bank || WeaponRefusal(member, mode) is not null) continue;
            if (Aimed(run, member, mode, run.Tick, cost, Rules.Reactions.Ambush) is { } shot) options.Add(shot);
        }

        return Made(run, member, ReactionKind.Ambush, member.Bank, options, holding: 0);
    }

    private ReactionOffer? SurpriseOffer(Running run, Soldier reactor)
    {
        var subject = run.Subject;
        var options = new List<ReactionOption>();
        var costs = reactor.Stats.Costs;

        // In a fight already, and the man is on top of him or will be by the time he can fire: there is no surprise in it.
        var quickest = costs.Shot(reactor.Weapon.Modes.Min(m => m.Ap));
        var dumbstruck = Dumbstruck(reactor, subject);
        var atHand = !dumbstruck && reactor.Alertness == Alertness.Combat
            && Math.Min(Metres(reactor.Where, subject.Where), Metres(reactor.Where, run.WhereAt(run.Tick + quickest))) <= Rules.Reactions.AtHandMetres;
        var purse = atHand ? reactor.Bank : (int)(reactor.Bank * Rules.Reactions.SurpriseShare);
        if (purse <= 0) return null;
        var start = run.Tick + (atHand ? 0 : dumbstruck ? Rules.Quiet.Stares : Rules.Reactions.SurpriseDelay);

        if (Of(reactor, subject).InView)
            foreach (var mode in reactor.Weapon.Modes)
            {
                var cost = costs.Shot(mode.Ap) + TurnToShoot(reactor, reactor.Where, reactor.Facing, subject.Where, reactor.Alertness);
                if (cost > purse || WeaponRefusal(reactor, mode) is not null) continue;
                if (Aimed(run, reactor, mode, start, cost, 1) is { } shot) options.Add(shot);
            }

        // Somebody of the squad who has not been noticed has more to lose by a shot than a shot is likely to win: he keeps still and watches,
        // or gets down if the man is about to look his way.
        var danger = reactor.Side == Side.Player ? DangerTo(run, reactor) : Danger.None;
        var hidden = reactor.Side == Side.Player && danger != Danger.Knows && Unnoticed(Of(reactor, subject));
        const double keepStill = 9;

        var toward = Bearing.Of(reactor.Where, Of(reactor, subject).Place) ?? reactor.Facing;
        var angle = Bearing.Apart(toward, reactor.Facing);
        var turning = costs.Turn(Rules.Prices.TurnPerSixth * angle / 60);
        if (angle > 30 && turning <= purse)
            options.Add(new ReactionOption(ReactionAction.Turn, turning, start, start + turning, run.WhereAt(start + turning).Hex,
                hidden && FreeToTurn(reactor, subject, toward) ? keepStill + 0.2 : angle > Rules.Noticing.FrontArc / 2 ? 3 : 1, "Turn to face him", Facing: toward));

        var ducking = costs.Turn(Rules.Prices.Stance);
        if (reactor.Stance == Stance.Standing && ducking <= purse)
        {
            var hex = run.WhereAt(start + ducking);
            var worth = 0.5 + 6 * SparedByDucking(reactor, hex, subject.Stance);
            options.Add(new ReactionOption(ReactionAction.Crouch, ducking, start, start + ducking, hex.Hex, hidden && danger == Danger.WillSee ? keepStill + worth : worth, "Get down"));
        }

        var calling = costs.Handle(Rules.Prices.Radio);
        if (calling <= purse && Unreported(reactor).Count > 0)
            options.Add(new ReactionOption(ReactionAction.Call, calling, start, start + calling, run.WhereAt(start + calling).Hex, reactor.Side == Side.Hostile ? 4 : 1, "Call it in"));

        return Made(run, reactor, ReactionKind.Surprise, purse, options, holding: hidden ? keepStill : 0.4, quietly: hidden && Quiet(reactor.Side)) is { } offer ? offer with { Dumbstruck = dumbstruck } : null;
    }

    /// <summary>The shots each has fired, or begun, out of turn since his own last turn.</summary>
    private readonly Dictionary<int, int> _shotsOut = new();

    internal bool ShotOut(Soldier reactor)
        => Rules.Reactions.ShotsBetweenTurns is > 0 and var most && _shotsOut.GetValueOrDefault(reactor.Id) >= most;

    /// <summary>A shot started at a tick, against wherever he will be when it lands; null when there would be nothing to hit.</summary>
    private ReactionOption? Aimed(Running run, Soldier reactor, FireMode mode, int start, int cost, double aim)
    {
        if (ShotOut(reactor)) return null;
        var lands = start + cost;
        if (run.Shuts is { } shuts && lands >= shuts.Tick && shuts.From.Contains(reactor.Id)) return null;
        var hex = run.WhereAt(lands);
        var moving = run.Steps.Count > 0 && lands <= run.Way[^1].Tick;
        var shot = Shot(FieldOf(reactor.Side), reactor, reactor.Where, reactor.Stance, run.Subject, hex, run.Subject.Stance, mode, aim, moving,
            Leans(run.Subject.Alertness, run.FacingAt(lands), hex, reactor.Where), off: OffHisGuard(run, reactor, lands));
        if (shot.Chance < 0.03) return null;

        var worth = shot.ExpectedDamage + 12 * shot.DownChance - 0.05 * cost;
        var words = $"{mode.Name}, {shot.Chance:P0}{(mode.Rounds > 1 ? $" a round, {mode.Rounds} rounds" : "")}" + (shot.Risk >= 0.01 ? $", may hit {shot.Risks[0].Name} {100 * shot.Risk:0}%" : "");
        return new ReactionOption(ReactionAction.Fire, cost, start, lands, hex.Hex, worth, words, shot);
    }

    private ReactionOffer? Made(Running run, Soldier reactor, ReactionKind kind, int purse, List<ReactionOption> options, double holding, bool quietly = false)
    {
        if (options.Count == 0) return null;
        options.Add(new ReactionOption(ReactionAction.Hold, 0, run.Tick, run.Tick, run.Subject.Hex, holding, "Hold"));

        // The advice is what a new player takes without thinking, so it never gives the squad away. The shots are there for whoever wants them.
        var suggested = options.Where(o => o.Action != ReactionAction.Fire || !quietly && !(o.Shot?.Risk > Rules.Reactions.FriendRisk)).OrderByDescending(o => o.Worth).First();
        return new ReactionOffer(reactor.Id, run.Subject.Id, kind, purse, options, suggested, Stretches(run, reactor));
    }

    /// <summary>The rest of the way as the reactor will see it: how much of the mover shows, from which tick to which.</summary>
    private IReadOnlyList<Stretch> Stretches(Running run, Soldier reactor)
    {
        var stretches = new List<Stretch>();
        for (var i = run.At; i < run.Way.Count; i++)
        {
            var until = i + 1 < run.Way.Count ? run.Way[i + 1].Tick : run.Way[i].Tick;
            var shows = FieldOf(reactor.Side).Exposure(reactor.Where, reactor.Stance, run.Way[i].Where, run.Subject.Stance, true,
                Leans(run.Subject.Alertness, i == run.At ? run.Subject.Facing : run.Way[i].Facing, run.Way[i].Where, reactor.Where));
            if (stretches.Count > 0 && Math.Abs(stretches[^1].Exposure - shows) < 0.05) stretches[^1] = stretches[^1] with { To = until };
            else stretches.Add(new Stretch(run.Way[i].Tick, until, shows));
        }

        return stretches;
    }

    /// <summary>Answer one offer of the open window with one of its options. The last answer sends the battle on.</summary>
    public void Answer(int reactor, ReactionOption option)
    {
        var window = Window ?? throw new InvalidOperationException("Nothing is waiting for an answer.");
        var offer = window.Open.FirstOrDefault(o => o.Reactor == reactor) ?? throw new ArgumentException("He was not asked, or has answered.", nameof(reactor));
        if (!offer.Options.Contains(option)) throw new ArgumentException("That was not one of the options.", nameof(option));

        window.Put(reactor, option);
        if (window.Open.Any()) return;

        Window = null;
        var run = _running!;
        foreach (var o in window.Offers)
        {
            var chosen = window.Answers[o.Reactor];
            if (chosen.Action != ReactionAction.Fire && BestChance(o) > 0) _passedUp[(o.Reactor, o.Subject)] = BestChance(o);
            if (chosen.Action == ReactionAction.Hold && BestChance(o) > 0 && _everyone[o.Reactor].Side == Side.Hostile) run.Declined.TryAdd(o.Reactor, BestChance(o));
            Carry(run, o, chosen);
        }

        GoOn();
        Flush();
    }

    /// <summary>Pay for an answer and set it on its way.</summary>
    private void Carry(Running run, ReactionOffer offer, ReactionOption chosen)
    {
        if (offer.Kind == ReactionKind.Interrupt)
        {
            CarryStop(offer, chosen);
            return;
        }

        var who = _everyone[offer.Reactor];

        // The trap is sprung for everybody who lay in it, whether or not he fired.
        if (offer.Kind == ReactionKind.Ambush) who.Held = who.Watches = null;
        if (chosen.Action == ReactionAction.Hold)
        {
            if (offer.Dumbstruck) PutOff(run, offer, chosen);
            return;
        }

        who.Bank -= chosen.Cost;
        if (chosen.Action == ReactionAction.Fire) _shotsOut[who.Id] = _shotsOut.GetValueOrDefault(who.Id) + 1;
        who.Record.Reactions++;
        if (offer.Dumbstruck)
        {
            PutOff(run, offer, chosen);
            return;
        }

        run.Pending.Add(new Pending(chosen.Starts, false, offer, chosen));
        run.Pending.Add(new Pending(chosen.Lands, true, offer, chosen));
    }

    /// <summary>Answer everything still open with its suggestion.</summary>
    public void AnswerSuggested()
    {
        foreach (var offer in Window?.Open.ToList() ?? new List<ReactionOffer>()) Answer(offer.Reactor, offer.Suggested);
    }

    // ---- landing ----

    private void LandThrough(Running run, int tick)
    {
        while (run.Pending.Where(p => p.At <= tick).OrderBy(p => p.At).ThenBy(p => p.Lands).ThenBy(p => p.Offer.Reactor).FirstOrDefault() is { } next)
        {
            run.Pending.Remove(next);
            Clock = run.Began + next.At;
            var who = _everyone[next.Offer.Reactor];
            if (!who.InPlay) continue;

            if (!next.Lands)
            {
                if (next.Option.Action != ReactionAction.Fire || run.Subject.InPlay)
                    Note(new Reacted(who.Id, next.Offer.Kind, next.Option.Action), Audience(who));
                continue;
            }

            Land(run, who, next);
        }
    }

    private void Land(Running run, Soldier who, Pending reaction)
    {
        var option = reaction.Option;
        switch (option.Action)
        {
            case ReactionAction.Fire when run.Subject.InPlay:
                var aim = reaction.Offer.Kind switch
                {
                    ReactionKind.Overwatch when who.Held is { } arc => Rules.Reactions.Aim(arc),
                    ReactionKind.Ambush => Rules.Reactions.Ambush,
                    _ => 1,
                };
                Shoot(who, run.Subject, option.Shot!.Mode, Clock, aim, moving: run.Steps.Count > 0 && reaction.At <= run.Steps[^1].Tick);
                break;

            case ReactionAction.Turn:
                Face(who, option.Facing!.Value, option.Cost);
                var walks = run.Walking || run.Of is not null;
                Look(who, run.Subject, option.Cost, walks, pace: walks ? run.Gait : null);
                break;

            case ReactionAction.Crouch:
                TakeStance(who, Stance.Crouching, option.Cost);
                break;

            case ReactionAction.Call:
                CallOutOfTurn(who, Clock - option.Cost);
                break;
        }

        if (who.Held is not null && (ShotOut(who) || who.Bank < who.Weapon.Modes.Min(m => who.Stats.Costs.Shot(m.Ap))))
        {
            who.Held = null;
            Note(new ArcDropped(who.Id), who.Side.Flag());
        }
    }
}

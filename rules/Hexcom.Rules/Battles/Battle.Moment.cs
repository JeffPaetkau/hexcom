using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Grounds;

namespace Hexcom.Rules.Battles;

// The moment of being seen. A guard who comes face to face with one of the squad does not have the whole station awake in the same breath: he stares,
// gets his handset off his belt and says it, or gets to the panel and pulls it, and all that takes time. Meanwhile the others go on: whoever is
// moving may use what he has left, and those with points saved are asked. What is under way waits here, by the battle's clock, for its time to come.
public sealed partial class Battle
{
    private enum DueKind
    {
        /// <summary>He has seen somebody and has not begun to do anything about it.</summary>
        Stare,

        /// <summary>He is about it: bringing his rifle up, turning, getting down.</summary>
        Act,
        Call,
        Alarm,

        /// <summary>One of the squad is about to stop one of those.</summary>
        Stop,
    }

    private sealed record Due(DueKind Kind, int At, Soldier Who, Action Do, IReadOnlyList<Track> News)
    {
        /// <summary>The squad has been asked about it.</summary>
        public bool Asked { get; set; }
    }

    private readonly List<Due> _due = new();

    /// <summary>What he says has been seen to be said already.</summary>
    private bool _announced;

    /// <summary>What is under way that a side can see, or that one of its own is doing.</summary>
    internal IReadOnlyList<Pressing> PressingFor(Side side)
        => _due.Where(d => d.Kind != DueKind.Stop && (d.Who.Side == side || InViewOf(side, d.Who))).OrderBy(d => d.At).Select(d => new Pressing(d.Who.Id, d.Kind switch
        {
            DueKind.Stare => PressingKind.Staring,
            DueKind.Act => PressingKind.Acting,
            DueKind.Call => PressingKind.Calling,
            _ => PressingKind.AtTheAlarm,
        }, Math.Max(0, d.At - Clock))).ToList();

    /// <summary>Whoever came face to face with one of them and is not through with his first answer to it.</summary>
    private readonly HashSet<int> _atALoss = new();

    /// <summary>He still will be when so much time has gone by.</summary>
    private bool Startled(Soldier s, int after) => _atALoss.Contains(s.Id) && TimeToStop(s) >= after;

    /// <summary>Whom somebody has seen and, for staring, has not pointed out to the others.</summary>
    private readonly HashSet<Track> _unpointed = new();

    private void PointOut(Soldier s)
    {
        foreach (var track in _unpointed.Where(t => t.Observer == s.Id).ToList())
        {
            _unpointed.Remove(track);
            if (s.InPlay && track.InView) Tell(s, Channel.Hand, new[] { track });
        }
    }

    private bool Stares(Soldier s) => _due.Any(d => d.Who == s && d.Kind == DueKind.Stare);

    /// <summary>How long somebody has to be stopped in before what he is at is done, or null. Of one who only stares it is not known what he will do: this is the soonest anything can come of it.</summary>
    private int? TimeToStop(Soldier s)
        => _due.Where(d => d.Who == s && d.Kind != DueKind.Stop).OrderBy(d => d.At).FirstOrDefault() is { } d
            ? d.At - Clock + (d.Kind == DueKind.Stare ? Soonest(s) : 0) : null;

    /// <summary>What to say of an order that lets so much time go by that somebody gets through with his call.</summary>
    private string? LetsHimFinish(Soldier s, int ticks)
        => _due.Where(d => d.Who.Side != s.Side && d.Kind != DueKind.Stop && d.At <= Clock + ticks && InViewOf(s.Side, d.Who)).OrderBy(d => d.At).FirstOrDefault() switch
        {
            { Kind: DueKind.Alarm } => "By then the alarm goes",
            { Kind: DueKind.Call } => "By then he has said it",
            { } => "By then he has come to himself",
            _ => null,
        };

    private int Soonest(Soldier s) => Math.Min(Rules.Quiet.CallTakes, s.Stats.Costs.Shot(s.Weapon.Modes.Min(m => m.Ap)));

    /// <summary>
    /// Whether a call of his takes its time. Only the garrison's, who carry a handset on the belt, and only when there is one of the squad to see it: what nobody
    /// could have stopped is as good as said.
    /// </summary>
    private bool TakesTime(Soldier s) => Rules.Quiet.Moment && s.Side == Side.Hostile && InViewOf(Side.Player, s);

    /// <summary>He had no idea of anybody when this turn began, and stands face to face with one of them.</summary>
    private bool Dumbstruck(Soldier s, Soldier by) => Rules.Quiet.Moment && s.Side == Side.Hostile && s.Unready && Of(s, by).New;

    /// <summary>He begins to say it. It is heard when he is through, unless somebody stops him.</summary>
    private void BeginCall(Soldier s, Channel channel, int began, IReadOnlyList<Track> news, Action say)
    {
        var alarm = channel == Channel.Siren;
        var takes = alarm ? Rules.Quiet.AlarmTakes : Rules.Quiet.CallTakes;
        foreach (var track in news) track.Reported = true;

        // Whatever else he has to say goes with what he is saying already.
        var kind = alarm ? DueKind.Alarm : DueKind.Call;
        var under = _due.FirstOrDefault(d => d.Who == s && d.Kind == kind);
        if (under is null)
        {
            // He may have begun in the middle of somebody's step that is told already. Then it is told now, with what is left of it.
            var told = Math.Max(began, _log.Count > 0 ? _log[^1].At : 0);
            Note(new SeenCalling(s.Id, channel, takes - (told - began)), Side.Player.Flag(), told);
        }

        _due.Add(new Due(kind, under?.At ?? began + takes, s, () =>
        {
            _announced = true;
            say();
            _announced = false;
        }, news) { Asked = under is not null });
    }

    /// <summary>What he does about somebody he has just come face to face with, put off until he has got over it.</summary>
    private void PutOff(Running run, ReactionOffer offer, ReactionOption chosen)
    {
        Soldier who = _everyone[offer.Reactor], whom = run.Subject;
        var begins = run.Began + chosen.Starts;
        if (chosen.Action == ReactionAction.Hold) begins = Clock + Rules.Quiet.Stares;
        Note(new Stared(who.Id, whom.Id, begins - Clock), Audience(who));
        _atALoss.Add(who.Id);
        _due.Add(new Due(DueKind.Stare, begins, who, Begin, Array.Empty<Track>()));

        void Begin()
        {
            PointOut(who);
            if (chosen.Action == ReactionAction.Hold) return;
            Note(new Reacted(who.Id, offer.Kind, chosen.Action), Audience(who));
            if (chosen.Action == ReactionAction.Call) CallOutOfTurn(who, Clock);
            else _due.Add(new Due(DueKind.Act, Clock + chosen.Cost, who, () => Act(who, whom, chosen), Array.Empty<Track>()));
        }
    }

    private void CallOutOfTurn(Soldier who, int began)
    {
        var news = Unreported(who);
        if (TakesTime(who)) BeginCall(who, Channel.Radio, began, news, () => Tell(who, Channel.Radio, news));
        else Tell(who, Channel.Radio, news);
    }

    private void Act(Soldier who, Soldier whom, ReactionOption chosen)
    {
        switch (chosen.Action)
        {
            case ReactionAction.Fire when whom.InPlay && Of(who, whom).InView:
                Shoot(who, whom, chosen.Shot!.Mode, Clock);
                break;
            case ReactionAction.Turn:
                Face(who, chosen.Facing!.Value, chosen.Cost);
                if (whom.InPlay) Look(who, whom, chosen.Cost, moving: false);
                break;
            case ReactionAction.Crouch when who.Stance == Stance.Standing:
                TakeStance(who, Stance.Crouching, chosen.Cost);
                break;
        }
    }

    /// <summary>He is hit, or chokes, or has a knife to deal with: whatever he was saying or about to do comes to nothing.</summary>
    private void CutShort(Soldier who, int at)
    {
        _atALoss.Remove(who.Id);
        var told = new HashSet<DueKind>();
        foreach (var d in _due.Where(d => d.Who == who).ToList())
        {
            _due.Remove(d);
            foreach (var track in d.News) track.Reported = false;
            if (d.Kind is DueKind.Call or DueKind.Alarm && told.Add(d.Kind)) Note(new CallCutShort(who.Id, d.Kind == DueKind.Alarm ? Channel.Siren : Channel.Radio), Audience(who), at);
        }
    }

    /// <summary>Nobody holds the lever down who has gone off to do something else.</summary>
    private void LetGo(Soldier s, Order order)
    {
        if (order is MoveOrder or StrideOrder or FireOrder or ThrowOrder or ThrowInOrder or KnifeOrder && _due.Any(d => d.Who == s && d.Kind == DueKind.Alarm)) CutShort(s, Clock);
    }

    /// <summary>The clock goes on, and what comes due by then happens.</summary>
    private void Overtake(int clock)
    {
        while (_due.Where(d => d.At <= clock).OrderBy(d => d.At).ThenByDescending(d => d.Kind).ThenBy(d => d.Who.Id).FirstOrDefault() is { } next)
        {
            _due.Remove(next);
            if (!next.Who.InPlay) continue;
            Clock = Math.Max(Clock, next.At);
            next.Do();
            if (_due.All(d => d.Who != next.Who)) _atALoss.Remove(next.Who.Id);
        }
    }

    /// <summary>His own turn has come: he has had the time to finish what he was at.</summary>
    private void FinishWhatHeWasAt(Soldier s)
    {
        PointOut(s);
        while (s.InPlay && _due.Where(d => d.Who == s).OrderBy(d => d.At).FirstOrDefault() is { } own)
        {
            _due.Remove(own);
            own.Do();
        }

        _atALoss.Remove(s.Id);
    }

    // ---- stopping him ----

    /// <summary>
    /// One of theirs has seen one of ours, or has begun to call: whoever of the squad has him in sight and points saved may stop him, if he can before it is
    /// through. Not once they all know anyway; a hand on the alarm is worth stopping as long as it has not gone.
    /// </summary>
    private bool AskToStop()
    {
        foreach (var d in _due.Where(d => !d.Asked && d.Who.Side == Side.Hostile && d.Kind is DueKind.Stare or DueKind.Call or DueKind.Alarm).ToList())
        {
            d.Asked = true;
            var him = d.Who;
            if (!him.InPlay || _alarm || d.Kind != DueKind.Alarm && !StillASecret(him)) continue;

            var within = TimeToStop(him) ?? 0;
            var run = new Running(him, Clock, Array.Empty<PathStep>());
            var offers = new List<ReactionOffer>();
            foreach (var o in Opponents(him).Where(o => o != Active && o.Bank > 0 && !_due.Any(x => x.Who == o)).ToList())
            {
                // Whoever looks that way has the time to make him out, and loses a beat by it.
                var late = Of(o, him).InView ? 0 : Rules.Reactions.SurpriseDelay;
                if (late > 0) Look(o, him, Rules.Quiet.Stares, moving: false);
                if (StopOffer(run, o, within, late) is { } offer) offers.Add(offer);
            }

            if (offers.Count == 0) continue;
            Window = new ReactionWindow(him.Side.Other(), him.Id, 0, within, offers);
            Note(new WindowOpened(him.Side.Other(), him.Id), him.Side.Other().Flag());
            Flush();
            return true;
        }

        return false;
    }

    /// <summary>As far as the squad can tell nobody but this one knows that they are here.</summary>
    private bool StillASecret(Soldier but)
        => _firstShot is null && Contacts(but.Side.Other()).All(c => c.Subject == but.Id || c.Mind.Noticed is null or < Rung.Alerted);

    private ReactionOffer? StopOffer(Running run, Soldier reactor, int within, int late)
    {
        var him = run.Subject;
        if (!Of(reactor, him).InView) return null;
        var options = new List<ReactionOption>();
        foreach (var weapon in new[] { reactor.Main, reactor.Sidearm })
        {
            if (weapon is null || ShotOut(reactor)) continue;
            foreach (var mode in weapon.Modes)
            {
                var cost = reactor.Stats.Costs.Shot(mode.Ap) + Drawing(reactor, weapon == reactor.Sidearm) + TurnToShoot(reactor, reactor.Where, reactor.Facing, him.Where, reactor.Alertness);
                if (cost > Math.Min(reactor.Bank, within - late) || WeaponRefusal(reactor, mode, weapon) is not null) continue;
                var shot = Shot(FieldOf(reactor.Side), reactor, reactor.Where, reactor.Stance, him, him.Where, him.Stance, mode, targetLeans: Leans(him, reactor.Where), with: weapon, off: Startled(him, late + cost) ? OffGuard.Unready : OffGuard.No);
                if (shot.Chance < Rules.Reactions.LeastChance) continue;

                // Any hit stops him. A loud one tells the others that there is shooting, though not who or how many.
                var worth = 12 * shot.Chance + 12 * shot.DownChance - (weapon.Silenced ? 0 : 5) - 0.05 * cost;
                options.Add(new ReactionOption(ReactionAction.Fire, cost, late, late + cost, him.Hex, worth, $"{weapon.Name}, {mode.Name.ToLowerInvariant()}, {shot.Chance:P0}", shot));
            }
        }

        var stab = reactor.Stats.Costs.Handle(Rules.Quiet.KnifeAp);
        if (Rules.Quiet.Knife && stab <= Math.Min(reactor.Bank, within - late) && KnifeRefusal(reactor, him) is null && Stroke(reactor.Where, him.Where, him.Facing, him.Alertness, NoIdeaOf(him, reactor), Stares(him)) is { } stroke)
            options.Add(new ReactionOption(ReactionAction.Knife, stab, late, late + stab, him.Hex, 26 * stroke.Chance, $"The knife, {stroke.Chance:P0}") { Knife = new KnifePlan(reactor.Id, him.Id, stroke.Chance, stroke.From) });

        return Made(run, reactor, ReactionKind.Interrupt, Math.Min(reactor.Bank, within), options, holding: 2);
    }

    private void CarryStop(ReactionOffer offer, ReactionOption chosen)
    {
        if (chosen.Action == ReactionAction.Hold) return;
        Soldier who = _everyone[offer.Reactor], him = _everyone[offer.Subject];
        who.Bank -= chosen.Cost;
        who.Record.Reactions++;
        Note(new Reacted(who.Id, offer.Kind, chosen.Action), Audience(who));
        if (chosen.Shot is { } shot)
        {
            _shotsOut[who.Id] = _shotsOut.GetValueOrDefault(who.Id) + 1;
            TakeInHand(who, shot.Weapon == who.Sidearm, Drawing(who, shot.Weapon == who.Sidearm), Clock);
        }

        var began = Clock + chosen.Starts;
        _due.Add(new Due(DueKind.Stop, Clock + chosen.Lands, who, () =>
        {
            if (!him.InPlay) return;
            if (chosen.Action == ReactionAction.Knife)
            {
                if (KnifeRefusal(who, him) is null) Stab(who, him, began, Clock);
            }
            else if (chosen.Shot is { } fired) Shoot(who, him, fired.Mode, Clock);

            if (who.Held is null || !ShotOut(who)) return;
            who.Held = null;
            Note(new ArcDropped(who.Id), who.Side.Flag());
        }, Array.Empty<Track>()));
    }
}

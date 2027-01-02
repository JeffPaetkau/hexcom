using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Battles;

// The raid itself: the core, the ways out, the alarm and who it brings.
public sealed partial class Battle
{
    private readonly Dictionary<int, Point> _reliefAt = new();
    private readonly HashSet<string> _cut = new();
    private List<Place> _exits = new();
    private Place? _objective;
    private CoreState _core;
    private Hex? _coreAt, _stand;
    private Verdict _verdict;
    private bool _alarm, _reliefHere;
    private int? _reliefRound, _alarmRound, _firstShot, _firstSpotted;

    public MissionState Mission => new(
        _core, _core == CoreState.Carried ? Carrier!.Hex : _coreAt, Carrier?.Id, _exits, _alarm, _reliefRound, _reliefHere, _verdict,
        new MissionStatistics(Round, Squad.Count(s => s.Left), Squad.Count(s => s.Down), _everyone.Count(s => s.Side == Side.Hostile && s.Down),
            Squad.Sum(s => s.Record.Shots), Squad.Sum(s => s.Record.Hits), _firstShot, _firstSpotted, _alarmRound)
        {
            SquadCold = Squad.Count(s => s.OutCold), HostilesCold = _everyone.Count(s => s.Side == Side.Hostile && s.OutCold),
        }, _powerCut, ReliefBy)
    {
        WorkLeft = _core == CoreState.InPlace ? CoreWorkLeft : 0, WorkNow = _core == CoreState.InPlace ? CoreWorkNow : 0, WorkInAll = (int)Math.Round(Rules.Prices.TakeCore),
        StandLocked = StandLocked, Unlocking = AtTheStand?.Id,
    };

    /// <summary>The way the relief will come, if there is a relief: the squad was told at the briefing.</summary>
    private Place? ReliefBy => _reliefAt.Count > 0 ? Site.Places.FirstOrDefault(p => p.Kind == PlaceKind.Relief) : null;

    private IEnumerable<Soldier> Squad => _everyone.Where(s => s.Side == Side.Player);

    private Soldier? Carrier => _everyone.FirstOrDefault(s => s.CarriesCore && s.InPlay);

    private void SetUpMission()
    {
        _exits = Site.Places.Where(p => p.Kind == PlaceKind.Exit).ToList();
        _objective = Site.Places.FirstOrDefault(p => p.Kind == PlaceKind.Objective);
        _stand = _coreAt = _objective is null ? null : Field.Nearest(_objective.At);
    }

    /// <summary>
    /// The way out somebody could leave by from a hex: near its middle, or anywhere beyond that toward the edge of the map, in a fan that widens the way
    /// the exit faces. Nobody has to come back to a spot to leave.
    /// </summary>
    internal Place? ExitAt(Hex hex)
    {
        var feet = Field.Stand(hex).Plan;
        return _exits.Where(e => Leads(e, feet)).MinBy(e => e.At.DistanceTo(feet));
    }

    private static bool Leads(Place exit, Point feet)
    {
        if (exit.At.DistanceTo(feet) <= exit.Radius) return true;
        var (dx, dz) = Bearing.Vector(exit.FacingDegrees);
        double x = feet.X - exit.At.X, z = feet.Z - exit.At.Z, beyond = x * dx + z * dz;
        return beyond >= 0 && Math.Abs(x * dz - z * dx) <= exit.Radius + beyond;
    }

    /// <summary>How far it is from a hex to the nearest that one can leave from, in whole metres.</summary>
    private int ShortOfExit(Hex hex)
    {
        _leavable ??= Field.Standable().Where(h => ExitAt(h) is not null).Select(h => Field.Stand(h).Plan).ToList();
        var feet = Field.Stand(hex).Plan;
        return Math.Max(1, (int)Math.Ceiling(_leavable.Select(p => p.DistanceTo(feet)).DefaultIfEmpty(_exits.Min(e => e.At.DistanceTo(feet))).Min()));
    }

    private List<Point>? _leavable;

    private void DropCore(Soldier carrier, int at)
    {
        if (!carrier.CarriesCore) return;
        carrier.CarriesCore = false;
        _core = CoreState.Dropped;
        _coreAt = carrier.Hex;
        Note(new CoreDropped(carrier.Hex), Sides.Both, at);
    }

    /// <summary>What a soldier could use from where he is: the core or a panel, with the price and where it is, or why not.</summary>
    private (string? Refusal, double Price, Action<Soldier>? Do, Point At) Usable(Soldier soldier, string? placeId)
    {
        var feet = Field.Stand(soldier.Where).Plan;
        var reach = Rules.Mission.Reach;

        if (soldier.Side == Side.Player && (placeId is null || placeId == _objective?.Id))
        {
            var near = _core switch
            {
                CoreState.InPlace => _objective is not null && _objective.At.DistanceTo(feet) <= Math.Max(reach, _objective.Radius),
                CoreState.Dropped => _coreAt is { } lies && Field.Stand(lies).Plan.DistanceTo(feet) <= reach,
                _ => false,
            };
            if (near) return _core == CoreState.InPlace ? (null, 0, Loosen, _objective!.At) : (null, Rules.Prices.PickUpCore, TakeCore, _coreAt!.Value.Point());
            if (placeId is not null) return (_core is CoreState.Carried or CoreState.Out ? "It has been taken" : "Too far away", 0, null, feet);
        }

        if (SwitchBy(soldier, placeId) is { } generator)
        {
            if (_powerCut) return ("The power is already off", 0, null, feet);
            return soldier.Side == Side.Player ? (null, Rules.Prices.CutPower, s => CutPower(generator, s), generator.At) : ("Best left running", 0, null, feet);
        }

        var panel = Site.Places.Where(p => p.Kind == PlaceKind.Alarm && (placeId is null || p.Id == placeId))
            .OrderBy(p => p.At.DistanceTo(feet)).FirstOrDefault();
        if (panel is null || panel.At.DistanceTo(feet) > reach) return (placeId is null ? "Nothing to use here" : "Too far away", 0, null, feet);
        if (_powerCut) return ("There is no power", 0, null, feet);
        if (_cut.Contains(panel.Id)) return ("The panel is dead", 0, null, feet);
        if (soldier.Side == Side.Player) return (null, Rules.Prices.CutAlarm, s => CutAlarm(panel, s), panel.At);
        if (_alarm) return ("The alarm is already going", 0, null, feet);
        return (null, Rules.Prices.RaiseAlarm, s => RaiseAlarm(panel, s), panel.At);
    }

    /// <summary>The generator's switch, if he can reach it and means it.</summary>
    private Place? SwitchBy(Soldier soldier, string? placeId)
        => Site.Places.FirstOrDefault(p => p.Kind == PlaceKind.Power && (placeId is null || p.Id == placeId) && p.At.DistanceTo(Field.Stand(soldier.Where).Plan) <= Rules.Mission.Reach);

    /// <summary>Points put into freeing the core so far, whoever did it.</summary>
    private int _loosened;

    /// <summary>How much of it in which round.</summary>
    private (int Round, int Done) _worked;

    /// <summary>How much of what is left can still be done this round.</summary>
    private int CoreWorkNow => Rules.Prices.CoreARound > 0
        ? Math.Min(CoreWorkLeft, Math.Max(0, (int)Math.Round(Rules.Prices.CoreARound) - (_worked.Round == Round ? _worked.Done : 0))) : CoreWorkLeft;

    private int CoreWorkLeft => Math.Max(0, (int)Math.Round(Rules.Prices.TakeCore) - _loosened);

    /// <summary>He puts in what points he has, up to what there is left to do. Whoever has none cannot.</summary>
    private OrderPlan Working(Soldier s, Order order)
    {
        if (StandLocked)
        {
            // It takes the price to start, and then whatever is left of his turn.
            if (AtTheStand is { } there) return No(order, there == s ? "He is at it: free at his next turn" : $"{there.Name} is at it");
            var start = s.Stats.Costs.Handle(Rules.Prices.TakeCore);
            return Priced(s, order, Math.Max(start, s.Ap), Hearers(s, s.Where, Rules.Noise.Work)) with { FreeNextTurn = true, Silences = Hums, Warning = "Alarm: the stand is locked. Free at his next turn" };
        }

        var all = (int)Math.Round(Rules.Prices.TakeCore);
        if (CoreWorkNow == 0) return No(order, $"The next lock lets go next round: {CoreWorkLeft} of {all} left");
        var puts = Math.Max(1, Math.Min(s.Ap, CoreWorkNow));
        var left = CoreWorkLeft - puts;
        return Priced(s, order, puts, Hearers(s, s.Where, Rules.Noise.Work)) with
        {
            WorkLeft = left, Silences = left == 0 && Hums, Warning = left > 0 ? $"{left} of {all} points of work left after this{(Rules.Prices.CoreARound > 0 ? $", no more than {Rules.Prices.CoreARound:0} in a round" : "")}. What is done stays done" : null,
        };
    }

    private bool StandLocked => _alarm && Rules.Mission.StandLocks && _core == CoreState.InPlace;

    private int? _unlocking;

    /// <summary>Whoever is working at the locked stand. Hit but on his feet he goes on; down, or away from it, he has left it for the next.</summary>
    private Soldier? AtTheStand => StandLocked && _unlocking is { } id && _everyone[id] is { InPlay: true } s && Field.Stand(s.Where).Plan.DistanceTo(_objective!.At) <= Math.Max(Rules.Mission.Reach, _objective.Radius) ? s : null;

    private void Unlock(Soldier s)
    {
        _unlocking = s.Id;
        Note(new CoreUnlocking(s.Id), Audience(s));
        Sound(s, s.Where, NoiseKind.Work, Rules.Noise.Work);
    }

    /// <summary>His turn begins: the lock he has been working at lets go.</summary>
    private void LetGo(Soldier s)
    {
        if (AtTheStand == s) TakeCore(s);
        if (_unlocking == s.Id) _unlocking = null;
    }

    private void Work(Soldier s, int left)
    {
        var done = CoreWorkLeft - left;
        _loosened += done;
        _worked = (Round, done + (_worked.Round == Round ? _worked.Done : 0));
        Note(new CoreLoosened(s.Id, left), Audience(s));
        Sound(s, s.Where, NoiseKind.Work, Rules.Noise.Work);
        if (left == 0) TakeCore(s);
    }

    /// <summary>The mark of an order that is work, which goes by the plan and not by one price.</summary>
    private void Loosen(Soldier soldier) => Work(soldier, 0);

    private void TakeCore(Soldier soldier)
    {
        var hums = Hums;
        _core = CoreState.Carried;
        _coreAt = null;
        soldier.CarriesCore = true;
        Note(new CoreTaken(soldier.Id), Audience(soldier));
        if (hums) FallSilent(soldier);
    }

    /// <summary>The relay is at work: the core is in its stand, and there is power.</summary>
    private bool Hums => _core == CoreState.InPlace && !_powerCut;

    /// <summary>Where those who stand guard had their posts when the night began.</summary>
    private readonly Dictionary<int, Hex> _postedAt = new();

    /// <summary>
    /// Whoever is at his post, by a panel or in the building hears the hum stop and sees the lamps on the sets go out. That tells him that the core is out, and nothing of who has it or
    /// where he is.
    /// </summary>
    private void FallSilent(Soldier by)
    {
        var home = _stand is { } stand ? Field.BuildingAt(stand) : null;
        var near = Rules.Mission.SilenceNoticed;
        var sets = Site.Places.Where(p => p.Kind is PlaceKind.Post or PlaceKind.Alarm or PlaceKind.Power).Select(p => p.At).ToList();
        var notice = InPlay.Where(s => s.Side == Side.Hostile && !s.Coughs).Where(s => (home is not null && Field.BuildingAt(s.Hex) == home)
            || _postedAt.TryGetValue(s.Id, out var post) && Metres(s.Where, post) <= near || sets.Any(at => at.DistanceTo(Field.Stand(s.Where).Plan) <= near)).ToList();
        foreach (var s in notice)
        {
            LearnNews(s, Topic.CoreGone);
            Rouse(s, Alertness.Alert);
        }

        Note(new RelaySilent(by.Id, Array.Empty<int>()), Sides.Player);
        Note(new RelaySilent(null, notice.Select(s => s.Id).ToArray()), Sides.Hostile);
    }

    private void CutAlarm(Place panel, Soldier by)
    {
        _cut.Add(panel.Id);
        Note(new AlarmCut(panel.Id, by.Id), Audience(by));
    }

    private void RaiseAlarm(Place panel, Soldier by)
    {
        _alarm = true;
        _alarmRound = Round;
        _reliefRound = Round + Rules.Mission.ReliefAfter;
        var seen = InViewOf(Side.Player, by);
        Note(new AlarmRaised(seen ? panel.Id : null, seen ? by.Id : null, _reliefRound.Value, ReliefBy?.Name), Sides.Both);
        foreach (var s in InPlay.Where(s => s.Side == Side.Hostile)) Rouse(s, Alertness.Combat);
        Tell(by, Channel.Siren, ContactsOf(by).Select(c => _tracks[by.Id, c.Subject]).ToList());
        var hears = InPlay.Where(s => s.Side == Side.Hostile && s != by).Select(s => s.Id).ToArray();
        if (hears.Length > 0) Note(new NoiseHeard(NoiseKind.Siren, by.Hex, 0, hears[0], hears, true), Sides.Hostile);
    }

    private void BringRelief()
    {
        if (_reliefHere || _reliefRound is not { } due || Round < due) return;
        _reliefHere = true;

        var team = _everyone.Where(s => s.Waiting).ToList();
        foreach (var s in team)
        {
            s.Waiting = false;
            Settle(s, _reliefAt[s.Id]);
            Rouse(s, Alertness.Combat);
        }

        if (team.Count > 0) Note(new ReliefArrived(team.Select(s => s.Id).ToArray(), ReliefBy?.Name), Sides.Hostile);
        foreach (var s in team)
            foreach (var o in Opponents(s)) Settle(Of(o, s));
    }

    private void Leave(Soldier soldier, Place exit)
    {
        soldier.Left = true;
        var withCore = soldier.CarriesCore;
        if (withCore)
        {
            soldier.CarriesCore = false;
            _core = CoreState.Out;
        }

        Note(new SoldierLeft(soldier.Id, exit.Id, withCore), Sides.Player | Audience(soldier));
        foreach (var o in _everyone)
            if (o.Side != soldier.Side)
            {
                // What he had before his eyes to the last, the others remember from now.
                if (_tracks[soldier.Id, o.Id].InView) (_tracks[soldier.Id, o.Id].Confirmed, _tracks[soldier.Id, o.Id].At) = (Round, Clock);
                _tracks[o.Id, soldier.Id].InView = _tracks[soldier.Id, o.Id].InView = false;
            }
    }

    private void Withdraw()
    {
        foreach (var s in Squad.Where(s => s.InPlay).ToList())
            if (ExitAt(s.Hex) is { } exit) Leave(s, exit);
        End();
    }

    private void CheckVerdict()
    {
        if (_verdict == Verdict.Undecided && !Squad.Any(s => s.InPlay)) End();
    }

    private void End()
    {
        _verdict = _core == CoreState.Out ? Verdict.Won : Squad.Any(s => s.Left) ? Verdict.Abandoned : Verdict.Lost;
        Active = null;
        Window = null;
        Note(new MissionEnded(_verdict), Sides.Both);
    }
}

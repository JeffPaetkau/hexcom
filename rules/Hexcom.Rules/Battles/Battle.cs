using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Battles;

/// <summary>What the battle is waiting for.</summary>
public enum Phase
{
    /// <summary>An order for <see cref="Battle.Active"/>.</summary>
    Order,

    /// <summary>Answers to <see cref="Battle.Window"/>.</summary>
    Reaction,

    Over,
}

/// <summary>
/// One raid, from its first turn to its verdict. Driven from outside by orders and answers, and wholly decided by the seed and those.
/// </summary>
public sealed partial class Battle
{
    private readonly List<Soldier> _everyone = new();
    private readonly List<BattleEvent> _log = new();
    private readonly List<BattleEvent> _unsorted = new();
    private readonly Random _dice;
    private readonly SideView[] _views;

    /// <summary>This round's order, those who have acted included.</summary>
    private List<Soldier> _order = new();

    /// <param name="start">
    /// The way in: the group of some of the site's start places, "gate", "gap", "rear" or "pad". Each of the squad takes one of them, in the
    /// roster's order; if there are too few, all move together to the first and keep their places round it. Left out, everybody starts where
    /// the roster says.
    /// </param>
    public Battle(Site site, IReadOnlyList<RosterEntry> roster, int seed, RuleBook? rules = null, string? start = null)
    {
        if (start is not null) roster = Moved(site, roster, start);
        Rules = rules ?? RuleBook.Default;
        Site = site;
        Seed = seed;
        Field = new Field(site, Rules.Moving) { SmokeHides = Rules.Smoke.Hides };
        _asKnown = new[] { new Field(site, Rules.Moving) { SmokeHides = Rules.Smoke.Hides }, new Field(site, Rules.Moving) { SmokeHides = Rules.Smoke.Hides } };
        _dice = new Random(seed);
        _echoes = new Random(seed ^ 0x3c5a);
        _glimpses = new Random(seed ^ 0x61b7);
        _views = new[] { new SideView(this, Side.Player), new SideView(this, Side.Hostile) };

        foreach (var listed in roster)
        {
            var entry = listed with { Sidearm = Rules.Quiet.Pistol ? listed.Sidearm : null, Gases = Rules.Quiet.Gas ? listed.Gases : 0 };
            var soldier = new Soldier(_everyone.Count, entry) { Waiting = entry.Relief, Bank = Rules.Turns.OpeningBank };
            _everyone.Add(soldier);
            if (!entry.Relief) Settle(soldier, entry.At);
            else _reliefAt[soldier.Id] = entry.At;
        }

        _tracks = new Track[_everyone.Count, _everyone.Count];
        for (var i = 0; i < _everyone.Count; i++)
        for (var j = 0; j < _everyone.Count; j++)
            if (_everyone[i].Side != _everyone[j].Side) _tracks[i, j] = new Track(i, j);
        _damageSeen = new int[_everyone.Count];
        var lot = new Random(seed ^ 0x2f93);
        _keys = Enumerable.Range(1, _everyone.Count).OrderBy(_ => lot.Next()).Select(k => -k).ToArray();

        SetUpMission();
        BeginRound();
        NextTurn();
        Flush();
    }

    public Site Site { get; }

    public int Seed { get; }

    public RuleBook Rules { get; }

    /// <summary>The ground as it is. A side plans on the ground as it knows it: <see cref="SideView.Field"/>.</summary>
    public Field Field { get; }

    public Phase Phase => _verdict != Verdict.Undecided ? Phase.Over : Window is not null ? Phase.Reaction : Phase.Order;

    public int Round { get; private set; }

    /// <summary>Ticks since the battle began. Every action moves it on by what it cost.</summary>
    public int Clock { get; private set; }

    /// <summary>Whose turn it is. Null only when it is over.</summary>
    public Soldier? Active { get; private set; }

    public ReactionWindow? Window { get; private set; }

    /// <summary>Everybody, both sides: the truth. For the referee, the runner and tests; a screen or a mind reads a <see cref="SideView"/>.</summary>
    public IReadOnlyList<Soldier> Everyone => _everyone;

    /// <summary>Everything that has happened, in order, both sides' secrets included.</summary>
    public IReadOnlyList<BattleEvent> Log => _log;

    public SideView View(Side side) => _views[(int)side];

    internal IReadOnlyList<Soldier> TurnOrder => _order;

    /// <summary>Whom a side has at some time found, or known somebody to be there: he is no stranger in its turn order after that.</summary>
    private readonly HashSet<(Side, int)> _met = new();

    /// <summary>Numbers for the turn order, below nought and drawn by lot, since a man's own number goes by his post.</summary>
    private readonly int[] _keys;

    internal int OrderKey(Soldier soldier) => soldier.Side == Side.Player ? soldier.Id : _keys[soldier.Id];

    internal bool Met(Side side, Soldier soldier) => _met.Contains((side, soldier.Id));

    internal bool Knew(Side side, Soldier soldier) => _everyone.Any(o => o.Side == side && _tracks[o.Id, soldier.Id].Identified);

    private IEnumerable<Soldier> InPlay => _everyone.Where(s => s.InPlay);

    private IEnumerable<Soldier> Opponents(Soldier of) => _everyone.Where(s => s.InPlay && s.Side != of.Side);

    private IEnumerable<Soldier> Friends(Soldier of) => _everyone.Where(s => s.InPlay && s.Side == of.Side && s != of);

    /// <summary>Those who are down and whose opponents do not know it: to them each is still somebody to reckon with.</summary>
    private IEnumerable<Soldier> FallenUnseen => _everyone.Where(FallUnknown);

    /// <summary>He is down, and the other side has neither seen it happen nor found him.</summary>
    internal bool FallUnknown(Soldier soldier) => soldier.Down && !_fallKnown.Contains((soldier.Side.Other(), soldier.Id));

    /// <summary>Whether a side knows that somebody lies where he fell. The squad knows of its own; a guard has to have been found.</summary>
    private bool KnownFallen(Side side, Soldier fallen)
        => fallen.Side != side ? _fallKnown.Contains((side, fallen.Id)) : side == Side.Player || _bodiesFound.Any(b => b.Body == fallen.Id);

    private Soldier? Fallen(Hex hex) => _everyone.FirstOrDefault(s => s.Down && s.Hex == hex);

    /// <remarks>Whoever stands off his hex's own place may be so near that of the next one that nobody can stand there either.</remarks>
    private Soldier? Standing(Hex hex) => _everyone.FirstOrDefault(s => s.InPlay && (s.Hex == hex || s.Free is { } feet && feet.DistanceTo(Field.Stand(hex)) < Rules.Moving.Shoulders));

    private static IReadOnlyList<RosterEntry> Moved(Site site, IReadOnlyList<RosterEntry> roster, string start)
    {
        var starts = site.Places.Where(p => p.Kind == PlaceKind.Start).ToList();
        var places = starts.Where(p => p.Group == start).ToList();
        if (places.Count == 0) throw new ArgumentException($"{site.Name} has no way in called {start}: {string.Join(", ", starts.Select(p => p.Group ?? p.Id).Distinct())}.", nameof(start));
        if (roster.FirstOrDefault(r => r.Side == Side.Player) is not { } first) return roster;

        // Where the site has picked a spot for each of them, those are the spots: somebody has made sure they are out of sight.
        if (places.Count >= roster.Count(r => r.Side == Side.Player))
        {
            var next = 0;
            return roster.Select(r => r.Side != Side.Player ? r : r with { At = places[next].At, Facing = places[next++].FacingDegrees }).ToList();
        }

        var to = places[0];
        var from = starts.MinBy(p => p.At.DistanceTo(first.At))!;
        return roster.Select(r => r.Side != Side.Player ? r : r with
        {
            At = new Point(r.At.X + to.At.X - from.At.X, r.At.Z + to.At.Z - from.At.Z),
            Facing = Bearing.Wrap(r.Facing + to.FacingDegrees - from.FacingDegrees),
        }).ToList();
    }

    private void Settle(Soldier soldier, Point at)
    {
        soldier.Hex = Field.Nearest(at, h => Standing(h) is { } s && s != soldier, within: 8)
            ?? throw new ArgumentException($"There is nowhere for {soldier.Name} to stand near {at}.");
    }

    // ---- the log ----

    /// <summary>
    /// Note something that happened. While an action runs its events are gathered and put in order of time before they are logged, because
    /// a shot may land half way through a stride that is only known to be finished later.
    /// </summary>
    private void Note(BattleEvent e, Sides knownTo, int? at = null) => _unsorted.Add(e with { At = at ?? Clock, KnownTo = knownTo });

    private void Flush()
    {
        SettleTheWoken();
        foreach (var e in _unsorted.OrderBy(e => e.At)) _log.Add(e with { Index = _log.Count });
        _unsorted.Clear();
        _cried.Clear();
    }

    /// <summary>His own side, and the other if anybody there has him in view.</summary>
    private Sides Audience(Soldier soldier)
        => soldier.Side.Flag() | (InViewOf(soldier.Side.Other(), soldier) ? soldier.Side.Other().Flag() : Sides.None);

    // ---- rounds and turns ----

    private void BeginRound()
    {
        Round++;
        Note(new RoundBegan(Round), Sides.Both);
        ThinTheSmoke();
        AirTheGas();
        BringRelief();

        foreach (var s in _everyone) s.Acted = false;

        // Somebody who fell unseen keeps his place in the order, or the others would read there that he is dead. His dice are not the battle's.
        _order = InPlay.Select(s => (Soldier: s, Roll: s.Stats.Initiative + _dice.NextDouble() * Rules.Turns.Luck))
            .Concat(FallenUnseen.Select(s => (Soldier: s, Roll: s.Stats.Initiative + _echoes.NextDouble() * Rules.Turns.Luck)))
            .OrderByDescending(x => x.Roll).ThenBy(x => x.Soldier.Id).Select(x => x.Soldier).ToList();
    }

    private void NextTurn()
    {
        while (true)
        {
            CheckVerdict();
            if (_verdict != Verdict.Undecided)
            {
                Active = null;
                return;
            }

            if (_order.FirstOrDefault(s => !s.Acted) is not { } next)
            {
                BeginRound();
                continue;
            }

            if (!next.InPlay)
            {
                next.Acted = true;
                continue;
            }

            Active = next;
            BeginTurn(next);
            if (_running is not null || next.InPlay || Active != next) return;
            next.Acted = true;
        }
    }

    /// <summary>Points fewer he will have in his next turn, for what he has run by now.</summary>
    internal int TiresBy(Soldier soldier) => TiresAfter(soldier.MetresRun);

    /// <summary>For so many metres on the plan, whatever they rise. Twelve steps of a metre are twelve metres, however they add up.</summary>
    private int TiresAfter(double metres) => metres > Rules.Paces.LongRun + 0.05 ? Rules.Paces.LongRunCosts : 0;

    private void BeginTurn(Soldier soldier)
    {
        _passedUp.Clear();
        _ranInto.Clear();
        _fired.Clear();
        MarkTheUnaware();
        soldier.TiredBy = TiresBy(soldier);
        soldier.Ap = Soldier.FullTurn - soldier.TiredBy;
        soldier.MetresRun = 0;
        soldier.Walked = 0;
        _walk = null;
        soldier.Swivel = Rules.Moving.TurnsPerMetre;
        soldier.Bank = 0;
        soldier.Ran = soldier.Winded = false;
        _shotsOut.Remove(soldier.Id);
        soldier.Heat = Math.Max(0, soldier.Heat - soldier.Weapon.CoolsPerTurn);
        if (soldier.Held is not null)
        {
            soldier.Held = null;
            Note(new ArcDropped(soldier.Id), soldier.Side.Flag());
        }

        Note(new TurnBegan(soldier.Id), Audience(soldier));
        if (Overcome(soldier)) return;
        LetGo(soldier);
        CoolDown(soldier);
        FinishWhatHeWasAt(soldier);
        if (!soldier.InPlay) return;
        Report(soldier);
        PickOut(soldier);

        // Somebody has begun to call, he or the man before him: the others may stop him before this one does anything.
        if (_due.All(d => d.Asked)) return;
        var begins = new Running(soldier, Clock, Array.Empty<PathStep>());
        begins.Asked.UnionWith(_everyone.Select(s => s.Id));
        Run(begins);
    }

    /// <summary>His last look round, the bank, and on to the next man.</summary>
    private void EndTurn()
    {
        var soldier = Active!;
        LeanBack(soldier);

        // The points he has not used are time as well: whatever would be done by then is done.
        if (soldier.InPlay) Overtake(Clock + soldier.Ap);
        if (soldier.InPlay)
        {
            LookRound(soldier);
            Report(soldier);
            soldier.Bank = soldier.Coughs ? 0 : Kept(soldier, soldier.Ap);
            soldier.Winded = false;
            CatchHisBreath(soldier);
            soldier.Ap = 0;
            Note(new TurnEnded(soldier.Id, soldier.Bank), soldier.Side.Flag());
        }

        soldier.Acted = true;
        NextTurn();
    }

    /// <summary>What he keeps for acting out of turn of so many points.</summary>
    /// <param name="runs">He is about to run, if he has not yet.</param>
    internal int Kept(Soldier soldier, int left, bool runs = false)
        => Rules.Turns.Banked(soldier.Ran || runs ? (int)(left * Rules.Paces.BankAfterRun) : left);

    private void CoolDown(Soldier soldier)
    {
        var quiet = Round - soldier.LastTrouble;
        var before = soldier.Alertness;
        if (before == Alertness.Combat && quiet > Rules.Noticing.CombatCools) Become(soldier, Alertness.Alert);
        else if (soldier.Side == Side.Player) return; // on a raid nobody goes off the boil
        else if (before == Alertness.Alert && quiet > Rules.Noticing.AlertCools) Become(soldier, Alertness.Wary);
        else if (before == Alertness.Wary && !soldier.EverAlerted && quiet > Rules.Noticing.AlertCools) Become(soldier, Alertness.Relaxed);
    }

    private void Become(Soldier soldier, Alertness alertness)
    {
        if (soldier.Alertness == alertness) return;
        Note(new AlertnessChanged(soldier.Id, soldier.Alertness, alertness), soldier.Side.Flag());
        var awake = soldier.Alertness >= Alertness.Alert;
        soldier.Alertness = alertness;
        if (alertness >= Alertness.Alert != awake && soldier.InPlay && Field.LeansFrom(soldier.Where, soldier.Stance).Count > 0) _unsettled.Add(soldier.Id);
        if (alertness >= Alertness.Alert) soldier.EverAlerted = true;
    }

    /// <summary>Something nobody could sleep through: he is at least this awake, and believes what he sees from now on.</summary>
    private void Rouse(Soldier soldier, Alertness least)
    {
        soldier.Dozing = false;
        if (least >= Alertness.Alert) soldier.Unready = false;
        Stir(soldier, least);
    }

    /// <summary>Trouble: he is at least this awake, and the quiet is counted from now.</summary>
    private void Stir(Soldier soldier, Alertness least)
    {
        soldier.LastTrouble = Round;
        if (soldier.Alertness < least) Become(soldier, least);
    }
}

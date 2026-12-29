using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Minds;

/// <summary>What came of one match played by two minds, with what is needed to judge how the enemy behaved.</summary>
/// <param name="Oblivious">Hostiles within hearing of a loud fight that had gone on two rounds who still had no idea of it.</param>
/// <param name="Joined">Round each hostile first knew of trouble, by name; absent if he never did.</param>
/// <param name="NoticedAt">Metres at which each hostile first became sure of somebody by seeing him.</param>
/// <param name="Shooters">How many hostiles fired at all.</param>
/// <param name="ThinkMs">Average and longest time a hostile turn took to think.</param>
public sealed record RehearsalResult(
    int Seed, string Approach, Verdict Verdict, MissionStatistics Statistics, IReadOnlyList<string> Oblivious,
    IReadOnlyDictionary<string, int> Joined, IReadOnlyList<double> NoticedAt, int Shooters, double AverageThinkMs, double WorstThinkMs, int Refusals, bool TimedOut)
{
    public override string ToString()
        => $"seed {Seed,3} {Approach,-5} {Verdict,-9} rounds {Statistics.Rounds,2}  squad down {Statistics.SquadDown} out {Statistics.SquadOut}  theirs down {Statistics.HostilesDown,2}  "
           + $"spotted R{Statistics.FirstSpottedRound?.ToString() ?? "-"} shot R{Statistics.FirstShotRound?.ToString() ?? "-"} alarm R{Statistics.AlarmRound?.ToString() ?? "-"}  "
           + $"knew {Joined.Count} fired {Shooters} oblivious {Oblivious.Count}  noticed at {(NoticedAt.Count > 0 ? NoticedAt.OrderBy(x => x).ElementAt(NoticedAt.Count / 2) : 0):0} m  "
           + $"think {AverageThinkMs:0}/{WorstThinkMs:0} ms{(Refusals > 0 ? $"  refused {Refusals}" : "")}{(TimedOut ? "  TIMED OUT" : "")}";
}

/// <summary>Plays matches with nobody watching and keeps the battle, so that it can be measured and read.</summary>
public sealed class Rehearsal
{
    public Rehearsal(Site site, IReadOnlyList<RosterEntry> roster, IMind player, HostileMind hostile, int seed, string approach = "", RuleBook? rules = null, int roundLimit = 40, Func<Battle, Action<string>>? watcher = null)
    {
        Battle = new Battle(site, roster, seed, rules);
        Hostile = hostile;
        Player = player;
        _after = watcher?.Invoke(Battle);
        Result = Play(seed, approach, roundLimit);
    }

    private readonly Action<string>? _after;

    public Battle Battle { get; }

    public HostileMind Hostile { get; }

    public IMind Player { get; }

    public RehearsalResult Result { get; }

    public List<string> Refused { get; } = new();

    /// <summary>Hostiles dropped within a few steps of where another had just been: each one is somebody who walked into the same trap.</summary>
    public int Followed { get; private set; }

    /// <summary>Turns a man on a post ended with his back to somebody he knew to be about, and all the turns he knew it.</summary>
    public (int Turns, int Of) BackTurned { get; private set; }

    /// <summary>Hostile turns that took too long to think about.</summary>
    public List<string> Slow { get; } = new();

    private RehearsalResult Play(int seed, string approach, int roundLimit)
    {
        var battle = Battle;
        var watch = new Stopwatch();
        var thinking = new List<double>();
        double turn = 0;
        (int, int) whose = (-1, -1);
        int refusedNow = 0, orders = 0;
        var joined = new Dictionary<string, int>();
        var loudSince = new Dictionary<int, int>();
        var oblivious = new HashSet<string>();
        var noticed = new Dictionary<int, double>();
        var read = 0;
        var fell = new List<(int Round, Point At, Point[] Then)>();
        Hostile.Prepare(battle.View(Side.Hostile));

        while (battle.Phase != Phase.Over && battle.Round <= roundLimit && orders < 20000)
        {
            orders++;
            if (battle.Phase == Phase.Reaction)
            {
                var window = battle.Window!;
                var mind = window.Asked == Side.Player ? Player : Hostile;
                foreach (var offer in window.Open.ToList())
                {
                    watch.Restart();
                    var answer = mind.React(battle.View(window.Asked), offer);
                    if (window.Asked == Side.Hostile) turn += watch.Elapsed.TotalMilliseconds;
                    battle.Answer(offer.Reactor, answer);
                }
            }
            else
            {
                var active = battle.Active!;
                if (whose != (battle.Round, active.Id))
                {
                    if (whose.Item2 >= 0 && battle.Everyone[whose.Item2].Side == Side.Hostile)
                    {
                        thinking.Add(turn);
                        var man = battle.Everyone[whose.Item2];
                        var near = !man.InPlay || man.Role is not (Role.Sentry or Role.Watchman) ? null
                            : battle.View(Side.Hostile).ContactsOf(man.Id).Where(c => c.RoundsOld <= 1 && c.Certainty >= 50 && c.How != LearnedBy.Body).OrderBy(c => man.Hex.Point().DistanceTo(c.Place.Point())).FirstOrDefault();
                        if (near is not null && Bearing.Of(man.Hex, near.Place) is { } there)
                        {
                            if (Bearing.Apart(there, man.Held?.Bearing ?? man.Facing) > 90) Slow.Add($"BACK R{battle.Round} {man.Name} knows {near.How} {near.Certainty:0} at {man.Hex.Point().DistanceTo(near.Place.Point()):0} m: {man.Reason}");
                            BackTurned = (BackTurned.Turns + (Bearing.Apart(there, man.Held?.Bearing ?? man.Facing) > 90 ? 1 : 0), BackTurned.Of + 1);
                        }
                    }

                    turn = 0;
                    refusedNow = 0;
                    whose = (battle.Round, active.Id);
                }

                var mind = active.Side == Side.Player ? Player : Hostile;
                watch.Restart();
                var traced = battle.Field.Traced;
                var cpu = Process.GetCurrentProcess().TotalProcessorTime;
                var collected = GC.CollectionCount(2);
                var order = mind.Decide(battle.View(active.Side), active);
                if (watch.ElapsedMilliseconds > 150 && active.Side == Side.Hostile) Slow.Add($"R{battle.Round} {active.Name} {Trace.Say(order)} {watch.ElapsedMilliseconds} ms, {(Process.GetCurrentProcess().TotalProcessorTime - cpu).TotalMilliseconds:0} ms of processor, {battle.Field.Traced - traced} looks, {GC.CollectionCount(2) - collected} collections");
                turn += watch.Elapsed.TotalMilliseconds;
                var plan = battle.Commit(order);
                // A walk by hand is many orders and one movement: the bound is for a match that gets nowhere.
                if (plan.Allowed && order is StrideOrder or HaltOrder) orders--;
                if (!plan.Allowed)
                {
                    Refused.Add($"R{battle.Round} {active.Name}: {Trace.Say(order)}: {plan.Refusal}");
                    if (++refusedNow >= 5) battle.Commit(new EndTurnOrder());
                }
            }

            _after?.Invoke($"seed {seed}, round {battle.Round}, order {orders}");
            for (; read < battle.Log.Count; read++)
            {
                switch (battle.Log[read])
                {
                    case WentDown d when (d.FoundSo || d.KnownTo.Includes(Side.Hostile)) && battle.Everyone[d.Soldier] is { Side: Side.Hostile } dead:
                        if (fell.Any(o => battle.Round - o.Round <= 2 && o.At.DistanceTo(dead.Hex.Point()) < 4 && o.Then[dead.Id].DistanceTo(o.At) > 5))
                        {
                            Followed++;
                            Slow.Add($"FOLLOWED R{battle.Round} {dead.Name}: {Hostile.Trace.Thoughts.LastOrDefault(t => t.Soldier == dead.Id && t.Order.Contains("to ("))}");
                        }

                        fell.Add((battle.Round, dead.Hex.Point(), battle.Everyone.Select(s => s.Hex.Point()).ToArray()));
                        break;
                    case NoiseHeard { Noise: NoiseKind.Shot or NoiseKind.Blast } n when battle.Everyone[n.Listener].Side == Side.Hostile:
                        foreach (var id in n.Listeners) loudSince.TryAdd(id, battle.Round);
                        break;
                    case AlertnessChanged { After: >= Alertness.Alert } a when battle.Everyone[a.Soldier].Side == Side.Hostile:
                        joined.TryAdd(battle.Everyone[a.Soldier].Name, battle.Round);
                        break;
                    case ContactChanged { Contact: { How: LearnedBy.Sight, Rung: >= Rung.Alerted } c } when battle.Everyone[c.Observer].Side == Side.Hostile:
                        noticed.TryAdd(c.Observer, battle.Everyone[c.Observer].Hex.Point().DistanceTo(battle.Everyone[c.Subject].Hex.Point()));
                        break;
                }
            }

            foreach (var (id, since) in loudSince)
                if (battle.Round >= since + 2 && battle.Everyone[id] is { InPlay: true, Alertness: Alertness.Relaxed } s) oblivious.Add(s.Name);
        }

        return new RehearsalResult(seed, approach, battle.Mission.Verdict, battle.Mission.Statistics, oblivious.ToList(), joined, noticed.Values.ToList(),
            battle.Everyone.Count(s => s.Side == Side.Hostile && s.Record.Shots > 0), thinking.DefaultIfEmpty(0).Average(), thinking.DefaultIfEmpty(0).Max(), Refused.Count, battle.Phase != Phase.Over);
    }

    // ---- reading it ----

    /// <summary>The match in order, thoughts and happenings together, one line each.</summary>
    public string Story(int fromRound = 0, int toRound = 99, bool squad = true)
    {
        var marks = new Landmarks(Battle.Field);
        var text = new StringBuilder();
        var names = Battle.Everyone.ToDictionary(s => s.Id, s => s.Name);
        string N(int id) => names[id];
        var thoughts = Hostile.Trace.Thoughts.Concat(squad && Player is SquadBot b ? b.Trace.Thoughts : Enumerable.Empty<Thought>()).OrderBy(t => t.At).ToList();
        var plans = Hostile.Trace.Plans;
        int ti = 0, pi = 0, round = 0;
        for (var i = 0; i <= Battle.Log.Count; i++)
        {
            if (i < Battle.Log.Count && Battle.Log[i] is RoundBegan r) round = r.Round;
            var show = round >= fromRound && round <= toRound;
            for (; pi < plans.Count && plans[pi].At <= i; pi++)
                if (show) text.AppendLine($"    == {plans[pi].Words}");
            for (; ti < thoughts.Count && thoughts[ti].At <= i; ti++)
            {
                var t = thoughts[ti];
                if (show && t.Order != "ends his turn")
                    text.AppendLine($"  {(Battle.Everyone[t.Soldier].Side == Side.Player ? "+" : "-")} {t.Name} ({marks.Of(t.Hex)}) [{t.Mood}] {t.Reason}: {Known(t.Order)}{(t.Detail.Length > 0 ? $"  {{{t.Detail}}}" : "")}");
            }

            if (i == Battle.Log.Count || !show) continue;
            var line = Battle.Log[i] switch
            {
                RoundBegan e => $"---- round {e.Round}",
                ShotFired e => $"      {N(e.Shooter)} fires at {N(e.Aimed)}: {(e.StruckSoldier is { } s ? "hits " + N(s) : "misses" + (e.Struck == Struck.Nothing ? "" : ", " + e.Struck.ToString().ToLowerInvariant()))}",
                Hurt e => $"      {N(e.Soldier)} is hurt for {e.Damage}, {e.HitPointsLeft} left",
                WentDown e => $"      ** {N(e.Soldier)} is {(e.OutCold ? "out cold" : "down")}{(e.Quietly ? ", without a sound" : "")}",
                ContactChanged e when e.Before != e.Contact.Rung && e.Contact.Rung > e.Before => $"      {N(e.Observer)} -> {N(e.Subject)}: {e.Before} to {e.Contact.Rung} by {e.Contact.How.ToString().ToLowerInvariant()}, {Metres(e):0} m",
                WordPassed { Topic: not Topic.Contacts } e => $"      ** {N(e.Caller)} to {(e.Reached.Count > 4 ? $"all {e.Reached.Count}" : string.Join(", ", e.Reached.Select(N)))}: {Saying(e.Topic)} ({e.Channel.ToString().ToLowerInvariant()})",
                WordPassed e => $"      {N(e.Caller)} tells {string.Join(", ", e.Reached.Select(N))} about {N(e.About)} ({e.Channel.ToString().ToLowerInvariant()})",
                AlarmRaised e => $"      ** THE ALARM, relief in round {e.ReliefRound}",
                ReliefArrived => "      ** the relief arrives",
                SmokeGrew e => $"      ** smoke {marks.Of(new Hexcom.Rules.Sites.Point(e.Cloud.Centre.X, e.Cloud.Centre.Z).Hex())}, gone in round {e.GoneRound}",
                GrenadeBurst e => "      ** a grenade goes off",
                CoreUnlocking e => $"      ** {N(e.By)} works at the locked stand",
                CoreLoosened e => $"      ** {N(e.By)} works at the core, {e.Left} left",
                GasGrew e => $"      ** gas {marks.Of(new Hexcom.Rules.Sites.Point(e.Cloud.Centre.X, e.Cloud.Centre.Z).Hex())}",
                Coughing e => $"      {N(e.Soldier)} coughs",
                Knifed e => $"      {N(e.By)} takes the knife to {N(e.Soldier)}{(e.Down ? "" : " and fails")}",
                Stared e => $"      {N(e.Soldier)} stares at {N(e.Whom)}",
                SeenCalling { Takes: > 0 } e => $"      {N(e.Caller)} begins to call ({e.Channel.ToString().ToLowerInvariant()})",
                CallCutShort e => $"      ** {N(e.Caller)} is cut short",
                CoreTaken e => $"      ** {N(e.By)} has the core",
                SoldierLeft e => $"      {N(e.Soldier)} gets out{(e.WithCore ? " with the core" : "")}",
                Suppressed e => $"      {N(e.Soldier)} is pinned",
                MissionEnded e => $"==== {e.Verdict}",
                _ => null,
            };
            if (line is not null) text.AppendLine(line);
        }

        return text.ToString();

        string Known(string order)
        {
            foreach (var s in Battle.Everyone.Reverse()) order = order.Replace($"#{s.Id}", s.Name);
            return order;
        }

        double Metres(ContactChanged e) => e.Contact.Place.Point().DistanceTo(Battle.Everyone[e.Observer].Hex.Point());
    }

    private static string Saying(Topic topic) => topic switch
    {
        Topic.CoreGone => "the core is gone",
        Topic.ManDown => "a man is down",
        Topic.Shooting => "what is that shooting",
        Topic.RollCall => "calling round",
        Topic.GoAndSee => "go and see why he does not answer",
        _ => "orders",
    };
}

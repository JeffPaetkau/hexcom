using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Minds;

namespace Hexcom.Play;

/// <summary>The truth, for after the match: everything that happened and every reason the other side gave.</summary>
internal sealed class Reveal
{
    private readonly Table _t;
    private readonly Battle _b;

    public Reveal(Table table) => (_t, _b) = (table, table.Battle);

    private static string P(Hex h) => h.Point() is var p ? $"{p.X:0},{p.Z:0}" : "";

    private string N(int id) => id < 0 ? "nobody" : _b.Everyone[id].Name + (_b.Everyone[id].Side == Side.Hostile ? $"/{_b.Everyone[id].Role.ToString()[..2]}" : "");

    public void Story(int fromRound, int toRound)
    {
        var thoughts = _t.Trace.Thoughts;
        var plans = _t.Trace.Plans;
        int ti = 0, pi = 0, si = 0, round = 0;
        for (var i = 0; i <= _b.Log.Count; i++)
        {
            if (i < _b.Log.Count && _b.Log[i] is RoundBegan r) round = r.Round;
            var show = round >= fromRound && round <= toRound;
            for (; pi < plans.Count && plans[pi].At <= i; pi++) if (show) Console.WriteLine($"    == {plans[pi].Words}");
            for (; si < _t.Said.Count && _t.Said[si].At <= i; si++) if (show) Console.WriteLine($"  > {_t.Said[si].Words}");
            for (; ti < thoughts.Count && thoughts[ti].At <= i; ti++)
            {
                var t = thoughts[ti];
                if (show && t.Order != "ends his turn" && !(t.Mood == "Routine" && t.Order.StartsWith("turns"))) Console.WriteLine($"  - {t.Name} at {P(t.Hex)} [{t.Mood}] {t.Reason}: {Names(t.Order)}{(t.Detail.Length > 0 ? $" {{{t.Detail}}}" : "")}");
            }
            if (i == _b.Log.Count || !show) continue;
            if (Say(_b.Log[i]) is { } line) Console.WriteLine("      " + line);
        }
    }

    private string Names(string order)
    {
        foreach (var s in _b.Everyone.Reverse()) order = order.Replace($"#{s.Id}", s.Name);
        return order;
    }

    private string? Say(BattleEvent e) => e switch
    {
        RoundBegan r => $"---- round {r.Round}",
        TurnBegan t when _b.Everyone[t.Soldier].Side == Side.Player => $"[{N(t.Soldier)}]",
        ShotFired f => $"{N(f.Shooter)} fires at {N(f.Aimed)}: {(f.StruckSoldier is { } s ? "hits " + N(s) : $"misses, {f.Struck}")}",
        Hurt h => $"{N(h.Soldier)} loses {h.Damage}, {h.HitPointsLeft} left",
        WentDown d when !d.FoundSo => $"** {N(d.Soldier)} is {(d.OutCold ? "out cold" : "down")}{(d.Quietly ? ", quietly" : "")}",
        Stared x => $"{N(x.Soldier)} stares at {N(x.Whom)}",
        SeenCalling x => $"{N(x.Caller)} begins to call ({x.Channel}, {x.Takes})",
        CallCutShort x => $"{N(x.Caller)} is cut short",
        Coughing x => $"{N(x.Soldier)} coughs",
        GasGrew => "** gas",
        ContactChanged c when c.Contact.Rung > c.Before && (c.Contact.Rung >= Rung.Alerted || c.Contact.How is not (LearnedBy.Told or LearnedBy.Sound)) && _b.Everyone[c.Observer].Side == Side.Hostile => $"{N(c.Observer)} about {N(c.Subject)}: {c.Before} -> {c.Contact.Rung} by {c.Contact.How}, thinks {P(c.Contact.Place)}",
        WordPassed w when w.Channel != Channel.Hand && _b.Everyone[w.Caller].Side == Side.Hostile => $"{N(w.Caller)} tells {string.Join(", ", w.Reached.Select(N))} {(w.About < 0 ? $"({w.Topic})" : "about " + N(w.About))} by {w.Channel}",
        AlertnessChanged a when _b.Everyone[a.Soldier].Side == Side.Hostile => $"{N(a.Soldier)} is {a.After} (was {a.Before})",
        Reacted r => $"{N(r.Soldier)} REACTS: {r.Kind} {r.Action}",
        HeldFire h => $"{N(h.Soldier)} holds fire: no line any more",
        AlarmRaised a => $"** ALARM, relief in round {a.ReliefRound}",
        ReliefArrived => "** relief arrives",
        GrenadeBurst => "** grenade",
        PowerCut => "** power cut",
        CoreTaken c => $"** {N(c.By)} has the core",
        SoldierLeft l => $"{N(l.Soldier)} gets out",
        MissionEnded m => $"==== {m.Verdict}",
        _ => null,
    };

    /// <summary>What to judge fairness by.</summary>
    public void Summary()
    {
        var s = _b.Mission.Statistics;
        Console.WriteLine($"seed {_t.Seed} night {_t.Night}: {_b.Mission.Verdict}, {s.Rounds} rounds, out {s.SquadOut}, down {s.SquadDown}, hostiles down {s.HostilesDown}, hits {s.Hits}/{s.Shots}, spotted R{s.FirstSpottedRound}, first shot R{s.FirstShotRound}, alarm R{s.AlarmRound}");
        var round = 0;
        var roused = new Dictionary<int, int>();
        var firstShot = new Dictionary<int, int>();
        var firstSeen = new Dictionary<int, (int Round, double Metres, string Whom)>();
        var heard = new Dictionary<int, int>();
        var shooting = new Dictionary<int, HashSet<int>>();
        foreach (var e in _b.Log)
            switch (e)
            {
                case RoundBegan r: round = r.Round; break;
                case AlertnessChanged { After: >= Alertness.Alert } a: roused.TryAdd(a.Soldier, round); break;
                case ShotFired f:
                    firstShot.TryAdd(f.Shooter, round);
                    if (_b.Everyone[f.Shooter].Side == Side.Hostile) (shooting.TryGetValue(round, out var set) ? set : shooting[round] = new()).Add(f.Shooter);
                    break;
                case NoiseHeard { Noise: NoiseKind.Shot or NoiseKind.Blast } n: foreach (var id in n.Listeners) heard.TryAdd(id, round); break;
                case ContactChanged { Contact: { InView: true, Rung: >= Rung.Alerted } c }: firstSeen.TryAdd(c.Observer, (round, c.Place.Point().DistanceTo(_b.Everyone[c.Observer].Hex.Point()), N(c.Subject))); break;
            }
        foreach (var x in _b.Everyone.Where(x => !x.Waiting))
        {
            string R(Dictionary<int, int> d) => d.TryGetValue(x.Id, out var v) ? $"R{v}" : "-";
            Console.WriteLine($"  {N(x.Id),-12} {(x.Down ? "down" : x.Left ? "out" : $"{x.HitPoints} hp"),-6} at {P(x.Hex),7} {x.Alertness,-7} heard a shot {R(heard),-4} alert {R(roused),-4} first saw one {(firstSeen.TryGetValue(x.Id, out var f) ? $"R{f.Round} {f.Whom} at {f.Metres:0} m" : "-"),-24} fired {R(firstShot),-4} hits {x.Record.Hits}/{x.Record.Shots} dealt {x.Record.DamageDone} took {x.Record.DamageTaken} moved {x.Record.MetresMoved:0} m reacted {x.Record.Reactions}");
        }
        Console.WriteLine("Hostiles firing each round: " + string.Join("  ", shooting.OrderBy(p => p.Key).Select(p => $"R{p.Key}:{p.Value.Count}")));
        Console.WriteLine($"Moments offered to the player: {_t.Asked.Count}");
        foreach (var a in _t.Asked) Console.WriteLine("  " + a);
        foreach (var r in _t.Refused) Console.WriteLine("  REFUSED " + r);
    }
}

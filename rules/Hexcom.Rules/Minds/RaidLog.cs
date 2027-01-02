using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;

namespace Hexcom.Rules.Minds;

/// <summary>
/// A raid in words, as it happens, for whoever is asked afterwards why somebody did what he did: each order with the points he had for it, what came of it, and with what a guard ended his turn, whom he saw then and
/// what he had in mind. It tells everything, whether the player could know it or not, so that it is for a file and not for the screen. It writes nothing itself: whoever plays puts the text where it belongs.
/// </summary>
public sealed class RaidLog
{
    private readonly Battle _battle;
    private readonly Landmarks _marks;
    private int _read;

    public RaidLog(Battle battle)
    {
        _battle = battle;
        _marks = new Landmarks(battle.Field);
        _read = battle.Log.Count;
    }

    /// <summary>Who is there, and where he starts.</summary>
    public string Head()
        => Lines(_battle.Everyone.Select(s => $"  {s.Id,2} {s.Name} ({(s.Side == Side.Player ? "ours" : "theirs")}), {s.Role}, {s.Weapon.Name}, {(s.InPlay ? _marks.Of(s.Hex) + " " + At(s.Hex) : "not there yet")}"));

    /// <summary>An order, before it is given: who gets it, with how many points, and what it is to cost.</summary>
    public string Order(Order order)
    {
        if (_battle.Active is not { } s || order is DeclareOrder) return "";
        var plan = _battle.Plan(order);
        return Lines(new[] { $"{Mark(s)} {s.Name}, {s.Ap} points: {Names(Trace.Say(order))}"
            + (plan.Allowed ? $", costs {plan.Cost}{(plan.Shot is { } shot ? $", {shot.Chance.ToString("P0", CultureInfo.InvariantCulture)}" : "")}" : $". Refused: {plan.Refusal}") });
    }

    /// <summary>What somebody does out of his turn.</summary>
    public string Answer(int reactor, ReactionOption option)
        => Lines(new[] { $"{Mark(_battle.Everyone[reactor])} {N(reactor)} out of turn: {option.Action}{(option.Shot is { } shot ? $", {shot.Chance.ToString("P0", CultureInfo.InvariantCulture)}" : "")}" });

    /// <summary>What has happened since this was asked last, a line for each thing worth one.</summary>
    public string News()
    {
        var lines = new List<string>();
        for (; _read < _battle.Log.Count; _read++)
            if (Say(_battle.Log[_read]) is { } line) lines.Add(line);
        return Lines(lines);
    }

    private static string Lines(IEnumerable<string> lines)
    {
        var text = new StringBuilder();
        foreach (var line in lines) text.Append(line).Append('\n');
        return text.ToString();
    }

    private string? Say(BattleEvent e) => e switch
    {
        RoundBegan x => $"---- round {x.Round}",
        SideTurnBegan x => $"-- {(x.Side == Side.Player ? "our" : "their")} turn",
        TurnEnded x => Ends(_battle.Everyone[x.Soldier], x.Banked),
        MoveEnded x => $"      {N(x.Soldier)} is {_marks.Of(x.Place)} {At(x.Place)}",
        StoppedBefore x => $"      {N(x.Soldier)} stops before it{(x.Saw is { } saw ? $": {N(saw)}" : "")}",
        ShotFired x => $"      {N(x.Shooter)} fires at {N(x.Aimed)} ({x.Mode}{(x.Rounds > 1 ? $" {x.Round}/{x.Rounds}" : "")}): {(x.StruckSoldier is { } hit ? "hits " + N(hit) : x.Struck == Struck.Nothing ? "misses" : "misses, " + x.Struck)}",
        Hurt x => $"      {N(x.Soldier)} loses {x.Damage}, {x.HitPointsLeft} left",
        WentDown { FoundSo: false } x => $"      ** {N(x.Soldier)} is {(x.OutCold ? "out cold" : "down")}{(x.Quietly ? ", quietly" : "")}",
        Suppressed x => $"      {N(x.Soldier)} keeps his head down, {x.BankLost} points of his bank lost",
        Knifed x => $"      {N(x.By)} takes the knife to {N(x.Soldier)}{(x.Down ? "" : " and fails")}",
        Stared x => $"      {N(x.Soldier)} stares at {N(x.Whom)}, {x.Ticks} points",
        Coughing x => $"      {N(x.Soldier)} coughs",
        ArcHeld x => $"      {N(x.Soldier)} holds {x.Arc.Degrees:0} degrees {Bearing.Name(x.Arc.Bearing)}",
        GrenadeThrown x => $"      {N(x.Soldier)} throws {x.Kind.ToString().ToLowerInvariant()}",
        GrenadeBurst => "      a grenade goes off",
        SmokeGrew { FoundSo: false } => "      smoke",
        GasGrew { FoundSo: false } => "      gas",
        GlassBroken { FoundSo: false } x => $"      glass breaks: {x.WallId}",
        DoorMoved { FoundSo: false } x => $"      door {x.DoorId} {(x.Open ? x.Forced ? "kicked in" : "open" : "shut")}{(x.By is { } by ? " by " + N(by) : "")}",
        AlertnessChanged x => $"      {N(x.Soldier)}: {x.Before} to {x.After}",
        ContactChanged { Contact: var c, WasInView: var was, Before: var before } when c.InView != was || c.Rung > before
            => $"      {N(c.Observer)} {(c.InView ? "sees" : was ? "loses sight of" : $"has an idea ({c.Rung}, by {c.How}) of")} {N(c.Subject)}, {Metres(_battle.Everyone[c.Observer].Hex, c.Place)}",
        WordPassed x => $"      {N(x.Caller)} tells {string.Join(", ", x.Reached.Select(N))}: {(x.Topic == Topic.Contacts ? x.About >= 0 ? N(x.About) : "" : x.Topic.ToString())}",
        SeenCalling { Takes: > 0 } x => $"      {N(x.Caller)} begins to call by {x.Channel}",
        CallCutShort x => $"      {N(x.Caller)} is cut short",
        HeldFire x => $"      {N(x.Soldier)} holds his fire at {N(x.Subject)}",
        AlarmRaised x => $"      ** the alarm{(x.By is { } by ? " by " + N(by) : "")}, relief in round {x.ReliefRound}",
        PowerCut x => $"      ** the power is off{(x.By is { } by ? ", " + N(by) : "")}",
        AlarmCut x => $"      ** {N(x.By)} cuts the alarm at {x.PanelId}",
        ReliefArrived x => $"      ** the relief: {string.Join(", ", x.Soldiers.Select(N))}",
        CoreLoosened x => $"      {N(x.By)} works at the core, {x.Left} left",
        CoreUnlocking x => $"      {N(x.By)} works at the locked stand",
        CoreTaken x => $"      ** {N(x.By)} has the core",
        CoreDropped x => $"      ** the core lies {_marks.Of(x.Place)}",
        SoldierLeft x => $"      ** {N(x.Soldier)} gets out by {x.ExitId}{(x.WithCore ? " with the core" : "")}",
        MissionEnded x => $"==== {x.Verdict}",
        _ => null,
    };

    private string Ends(Soldier s, int banked)
    {
        var line = $"{Mark(s)} {s.Name} ends his turn and keeps {banked}";
        if (s.Side == Side.Player) return line;
        var seen = _battle.View(Side.Hostile).ContactsOf(s.Id).Where(c => c.InView).Select(c => $"{N(c.Subject)} at {Metres(s.Hex, c.Place)}").ToList();
        return $"{line}. {s.Alertness}, {(s.Stance == Stance.Standing ? "standing" : "down")} {_marks.Of(s.Hex)}{(seen.Count > 0 ? ", sees " + string.Join(", ", seen) : "")}{(s.Reason.Length > 0 ? ". " + s.Reason : "")}";
    }

    private static char Mark(Soldier s) => s.Side == Side.Player ? '>' : '<';

    private string N(int id) => id >= 0 && id < _battle.Everyone.Count ? _battle.Everyone[id].Name : "somebody";

    private static string At(Hex hex) => $"({hex.Q}, {hex.R})";

    private static string Metres(Hex a, Hex b) => $"{a.Point().DistanceTo(b.Point()).ToString("0.0", CultureInfo.InvariantCulture)} m";

    private string Names(string order)
    {
        foreach (var s in _battle.Everyone.Reverse()) order = order.Replace($"#{s.Id}", s.Name);
        return order;
    }
}

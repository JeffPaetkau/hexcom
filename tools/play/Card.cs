using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Hexcom.Rules;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;

namespace Hexcom.Play;

// What the game's own panels say, in their words and no more: for playing as somebody who has only the screen to go by. It follows
// game/scripts/battle/HudFeed.cs and has to be read against it again whenever that changes.
internal sealed partial class Screen
{
    private static string Known(Witness w) => w is { IfLooking: true, FromMemory: true } ? ", if still there and looking" : w.FromMemory ? ", if still there" : w.IfLooking ? ", if he is looking this way" : "";

    /// <summary>The card beside the pointer when a move is being chosen.</summary>
    public void Card(string at, string? how)
    {
        if (_v.Active is not { } me) { Console.WriteLine("Not our turn."); return; }
        var hex = _t.HexOf(at);
        var gait = how is null ? me.Stance == Stance.Crouching ? Gait.Crouched : Gait.Walk : how.StartsWith('c') ? Gait.Crouched : Gait.Walk;
        var stance = gait == Gait.Crouched ? Stance.Crouching : Stance.Standing;
        var move = hex == me.Hex ? null : _v.Plan(new MoveOrder(hex, gait));
        var lines = _v.Report(hex, stance).Lines;
        var worst = lines.Count == 0 ? 0 : lines.Max(l => l.OfMe);
        var watchers = lines.Where(l => l.OfMe > 0.02 && l.Watching).Select(l => l.Enemy.Subject).ToList();
        Console.WriteLine($"[{P(hex)} {gait.ToString().ToLowerInvariant()}] {(move is null ? "here" : move.Refusal ?? $"{move.Cost} AP, banks {move.BankAfter}")}");
        if (lines.Count > 0)
            Console.WriteLine($"   {(worst >= 0.85 ? "No cover" : worst >= 0.35 ? "Some cover" : "Good cover")}, covered from {lines.Count(l => l.OfMe < 0.6)} of {lines.Count} known; seen by {(watchers.Count == 0 ? "nobody known" : string.Join(", ", watchers.Select(Enemy)))}");
        if (move is not { Allowed: true }) return;
        foreach (var w in move.Witnesses.Where(w => w.Sees && !watchers.Contains(w.Enemy)))
            Console.WriteLine($"   {Enemy(w.Enemy)}{(Known(w) is { Length: > 0 } perhaps ? perhaps : " would notice on the way")}");
        if (From(move.Move?.Shots) is { } from) Console.WriteLine($"   {from}");
        if (InSights(move, true) is { } danger) Console.WriteLine($"   {danger}");
        if (move.BankAfter < me.Weapon.Modes.Min(m => me.Stats.Costs.Shot(m.Ap))) Console.WriteLine("   Too little left to react");
        if (move.Warning is { } warning) Console.WriteLine($"   {warning}");
    }

    /// <summary>The best shot he would have from the end of the move, or why there is none though he would see somebody.</summary>
    private string? From(IReadOnlyList<ShotAfter>? shots)
    {
        if (shots is not { Count: > 0 }) return null;
        var best = shots[0];
        var who = Enemy(best.Enemy);
        if (best.StoppedBy == Stopper.EnergyFence) return $"No shot at {who}: the energy fence stops it";
        if (best.Refusal is { } no) return $"No shot at {who}: {no}";
        if (!best.Affordable) return $"A line to {who}, but no points left to shoot";
        if (best.Chance < 0.005) return null;
        return $"From there {best.Chance:P0} at {who} ({(best.StoppedBy == Stopper.Glass ? "glass first, " : "")}{(best.RoundsOld > 0 ? $"seen {best.RoundsOld} rounds ago, " : "")}{best.Mode.Name.ToLowerInvariant()})";
    }

    /// <summary>Who has him in his sights while he does it or once it is done, the likeliest first; only those who could hit him.</summary>
    private string? InSights(OrderPlan plan, bool move = false)
    {
        var those = plan.Threats.Where(t => Math.Max(t.Chance, t.OnTheWay) >= 0.05).ToList();
        if (those.Count == 0) return null;
        var odds = $"{those.Max(t => Math.Max(t.Chance, t.OnTheWay)):P0}";
        var who = Enemy(those[0].Enemy) + (those.Count > 1 ? $" and {those.Count - 1} more" : "");
        var seen = those.Any(t => t.InView);
        if (move) return $"{who} {(seen ? "can" : "might")} hit him {(those[0].Chance >= 0.05 ? "there" : "on the way")}, {odds}";
        return $"{who} {(seen ? "has" : "may have")} him in his sights, {odds}";
    }

    /// <summary>For each of ours, whether he is noticed as far as the squad can tell; nothing when he is not. The badge on his own tag.</summary>
    private string Badge(Soldier own)
    {
        var words = "";
        foreach (var c in _v.Contacts.Where(c => c.InView && c.Rung >= Rung.Alerted))
        {
            if (c.Mind.ThinksOf == own.Id && c.Mind.Noticed is Rung.Alerted or Rung.Engaged) return " NOTICED";
            if (c.Mind.ThinksOf == own.Id && c.Mind.Noticed is Rung.Suspicious or Rung.Searching) words = " SUSPECTED";
            else if (words.Length == 0 && c.Heading is { } h && _v.ContactsOf(own.Id).Any(x => x.Subject == c.Subject && x.InView) && Bearing.Of(c.Place, own.Hex) is { } b && Bearing.Apart(h, b) <= 60)
                words = " BEING WATCHED?";
        }
        return _v.ContactsOf(own.Id).Any(c => c.How == LearnedBy.BeingShot && c.RoundsOld <= 1) ? " SHOT AT" : words;
    }

    /// <summary>The tips the game gives to somebody new, as the game's own file has them.</summary>
    public static void Tips(string root)
    {
        foreach (Match m in Regex.Matches(File.ReadAllText(Path.Combine(root, "game", "scripts", "battle", "Tips.cs")), "\\[\"(\\w+)\"\\] = \\(\"([^\"]+)\", \"([^\"]+)\"\\)"))
            Console.WriteLine($"{m.Groups[1].Value,-9} {m.Groups[2].Value}. {m.Groups[3].Value}");
    }

    private void Smoke(SmokePlan s)
    {
        Console.WriteLine($"   smoke {s.Cloud.Radius:0.0} m, thins in round {s.ThinsRound}, gone in {s.GoneRound}{(s.Landings.Where(l => l.FallsShort).Sum(l => l.Chance) is > 0 and var fall ? $", falls short {fall:P0}" : "")}");
        foreach (var c in s.Cuts) Console.WriteLine($"   {Name(c.Enemy)} to {Name(c.Own)}: {c.Before:P0} -> {(c.Hidden ? "hidden" : $"{c.After:P0}")}");
    }
}

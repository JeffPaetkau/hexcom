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
        var hit = move?.Threats.Select(t => t.Chance).DefaultIfEmpty(0).Max() ?? 0;
        var watchers = lines.Where(l => l.OfMe > 0.02 && l.Watching).Select(l => l.Enemy.Subject).ToList();
        Console.WriteLine($"[{P(hex)} {gait.ToString().ToLowerInvariant()}] {(move is null ? "here" : move.Refusal ?? $"{move.Cost} AP, {Metres(move.Move)} m, banks {move.BankAfter}")}");
        if (lines.Count > 0)
            Console.WriteLine($"   {(worst >= 0.85 ? "No cover" : worst >= 0.15 || hit >= 0.05 ? "Some cover" : "Good cover")}, covered from {lines.Count(l => l.OfMe < 0.6)} of {lines.Count} known; in sight of {(watchers.Count == 0 ? "nobody known" : string.Join(", ", watchers.Select(Enemy)))}");
        if (Leans(hex, stance) is { } leans) Console.WriteLine($"   {leans}");
        if (move is not { Allowed: true }) return;
        foreach (var risk in Risks(me, move, watchers)) Console.WriteLine($"   ! {risk}");
        foreach (var w in move.Witnesses.Where(w => w.Sees && !Certain(w) && !watchers.Contains(w.Enemy)))
            Console.WriteLine($"   {Enemy(w.Enemy)} sees him if {(w is { IfLooking: true, FromMemory: true } ? "still there and looking" : w.FromMemory ? "still there" : "he looks this way")}");
        if (From(move.Move?.Shots) is { } from) Console.WriteLine($"   {from}");
        if (move.Warning is { } warning) Console.WriteLine($"   {warning}");
        // The screen draws his path. Here it is told, for a way round through a gate is not to be guessed at.
        if (move.Move is { Steps.Count: > 4 } way) Console.WriteLine($"   by way of {string.Join(" ", Enumerable.Range(1, 3).Select(i => P(way.Steps[i * (way.Steps.Count - 1) / 4].Hex)))}{string.Concat(way.Steps.Where(s => s.Door is not null || s.Kind is StepKind.Vault or StepKind.Ladder or StepKind.Stairs).Select(s => $", {s.Kind.ToString().ToLowerInvariant()} {s.Door} at {P(s.Hex)}"))}");
    }

    private static bool Certain(Witness w) => !w.IfLooking && !w.FromMemory;

    private static int Metres(MovePlan? way)
    {
        var metres = 0.0;
        for (var i = 1; i < (way?.Steps.Count ?? 0); i++) metres += way!.Steps[i].Spot.DistanceTo(way.Steps[i - 1].Spot);
        return (int)Math.Round(metres);
    }

    private string? Leans(Hex hex, Stance stance)
    {
        var (own, heads) = (_v.Field.Stand(hex), _v.Field.LeansFrom(hex, stance));
        if (heads.Count == 0) return null;
        return heads.Any(h => Math.Sqrt((h.X - own.X) * (h.X - own.X) + (h.Z - own.Z) * (h.Z - own.Z)) > 0.3) ? "Can lean out round the corner" : "Can look over the top";
    }

    /// <summary>What the move may run into, the danger first.</summary>
    private List<string> Risks(Soldier me, OrderPlan move, List<int> atTheEnd)
    {
        var risks = new List<string>();
        var all = move.Witnesses.Where(w => w.Sees && Certain(w) && !atTheEnd.Contains(w.Enemy)).Select(w => w.Enemy).ToList();
        if (InSights(move, true) is { } danger) risks.Add(danger);
        if (CouldFire(move) is { } fire) risks.Add(fire);
        risks.AddRange(AtTheDoor(move));
        all.RemoveAll(id => move.CouldFire.Any(t => t.Enemy == id));
        if (all.Count > 0 && risks.Count < 3) risks.Add(all.Count == 1 ? $"{Enemy(all[0])} would notice on the way" : $"{all.Count} would notice on the way");
        if (move.BankAfter < me.Weapon.Modes.Min(m => me.Stats.Costs.Shot(m.Ap)) && risks.Count < 2) risks.Add("Too little left to react");
        return risks;
    }

    private string? CouldFire(OrderPlan move)
    {
        var those = move.CouldFire.Where(t => Math.Max(t.Chance, t.OnTheWay) >= 0.05).ToList();
        if (those.Count == 0) return null;
        var only = !those.All(t => t.IfLooking) ? "" : those.Count > 1 ? " if they look" : " if he looks";
        return $"{Enemy(those[0].Enemy)}{(those.Count > 1 ? $" and {those.Count - 1} more" : "")} {(those.Any(t => t.InView) ? "could" : "might")} fire on the way{only}, {those.Max(t => Math.Max(t.Chance, t.OnTheWay)):P0}";
    }

    private List<string> AtTheDoor(OrderPlan plan)
    {
        var words = new List<string>();
        if (plan.Door is not { } door) return words;
        var those = door.Lines.Where(t => t.Chance >= 0.05).ToList();
        if (those.Count > 0) words.Add($"An open door {(those.Any(t => t.InView) ? "gives" : "may give")} {Enemy(those[0].Enemy)}{(those.Count > 1 ? $" and {those.Count - 1} more" : "")} a shot at him, {those.Max(t => t.Chance):P0}");
        if (door.Unseen) words.Add(plan.Move is null ? "Nobody has looked in there" : "Nobody has looked behind the door");
        return words;
    }

    /// <summary>The best shot he would have from the end of the move, or why there is none though he would see somebody.</summary>
    private string? From(IReadOnlyList<ShotAfter>? shots)
    {
        if (shots is not { Count: > 0 }) return null;
        var best = shots[0];
        var who = Enemy(best.Enemy);
        if (best.StoppedBy == Stopper.EnergyFence) return $"No shot at {who}: the energy fence stops it";
        if (best.Refusal is { } no) return $"No shot at {who}: {char.ToLowerInvariant(no[0])}{no[1..]}";
        if (!best.Affordable) return $"A line to {who}, but no points left to shoot";
        if (best.Chance < 0.005) return null;
        var notes = new List<string>();
        if (best.StoppedBy == Stopper.Glass) notes.Add("glass first");
        if (best.RoundsOld > 0) notes.Add($"seen {best.RoundsOld} rounds ago");
        else if (!best.InView) notes.Add("if still there");
        if (best.Leaning) notes.Add("leaning out");
        notes.Add(best.Mode.Name.ToLowerInvariant());
        return $"From there {best.Chance:P0} at {who} ({string.Join(", ", notes)})";
    }

    /// <summary>Who has him in his sights while he does it or once it is done, the likeliest first; only those who could hit him.</summary>
    private string? InSights(OrderPlan plan, bool move = false)
    {
        var those = plan.Threats.Where(t => Math.Max(t.Chance, t.OnTheWay) >= 0.05).ToList();
        if (those.Count == 0) return null;
        var first = those[0];
        var odds = $"{those.Max(t => Math.Max(t.Chance, t.OnTheWay)):P0}";
        var who = Enemy(first.Enemy) + (those.Count > 1 ? $" and {those.Count - 1} more" : "");
        var seen = those.Any(t => t.InView);
        if (move) return $"{who} {(seen ? "can" : "might")} hit him {(first.Chance >= 0.05 && first.Chance >= first.OnTheWay - 0.02 ? "there" : "on the way")}, {odds}";
        return $"{who} {(those.Count > 1 ? seen ? "have" : "may have" : seen ? "has" : "may have")} him in {(those.Count > 1 ? "their" : "his")} sights, {odds}";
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

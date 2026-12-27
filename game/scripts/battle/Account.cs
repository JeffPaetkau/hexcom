using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Hexcom.Game.Interface;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Minds;
using Side = Hexcom.Rules.Side;

namespace Hexcom.Game.Play;

/// <summary>
/// The other side's account of the night, for reading once it is over: what they noticed, when, and what they made of it. This is the one
/// place in the game that reads what the enemy knew, so it must never be made before the battle has ended.
/// </summary>
public static class Account
{
    public static IReadOnlyList<AccountRound> Of(Battle battle, Trace trace)
    {
        if (battle.Phase != Phase.Over) return new List<AccountRound>();

        var people = battle.Everyone.ToDictionary(s => s.Id);
        var said = new Dictionary<int, string>();
        var worst = new Dictionary<int, int>();
        var thoughts = trace.Thoughts.ToLookup(t => t.Round);
        var events = new Dictionary<int, List<BattleEvent>>();
        var round = 1;
        foreach (var e in battle.Log)
        {
            if (e is RoundBegan began) round = began.Round;
            (events.TryGetValue(round, out var list) ? list : events[round] = new List<BattleEvent>()).Add(e);
        }

        var account = new List<AccountRound>();
        foreach (var number in events.Keys.OrderBy(r => r))
        {
            var lines = new List<AccountLine>();
            string? stirred = null;
            var stir = 0;
            foreach (var own in thoughts[number].GroupBy(t => t.Soldier))
            {
                // What he set out to do this turn, unless it is what he was doing already.
                string? before = said.GetValueOrDefault(own.Key);
                var his = new List<AccountLine>();
                foreach (var thought in own)
                {
                    var words = Plain(thought.Reason);
                    if (words.Length == 0 || words == before) continue;
                    before = said[own.Key] = words;
                    his.Add(new AccountLine(Who(own.Key), words, MoodOf(thought.Mood)));

                    var rank = Rank(thought.Mood);
                    if (rank <= worst.GetValueOrDefault(own.Key) || rank <= stir) continue;
                    stir = rank;
                    stirred = $"{Who(own.Key)} {(rank switch { 1 => "notices something", 2 => "knows somebody is there and goes looking", _ => "sees one of you" })}";
                }
                // The last two things he did say enough; a man who only turned his head and went on says nothing.
                // After the first round only what is out of the ordinary is worth a line, and one is enough for a man at his usual work.
                lines.AddRange(his.Any(l => l.Mood != AccountMood.Calm) ? his.Where(l => l.Mood != AccountMood.Calm).TakeLast(2) : number == 1 ? his.Take(1) : Array.Empty<AccountLine>());
                foreach (var thought in own) worst[own.Key] = System.Math.Max(worst.GetValueOrDefault(own.Key), Rank(thought.Mood));
            }

            var happened = events[number];
            var fell = happened.OfType<WentDown>().Select(d => d.Soldier).Distinct().Where(people.ContainsKey).ToList();
            foreach (var id in fell.Where(id => people[id].Side == Side.Hostile)) lines.Add(new AccountLine(Who(id), "Down", AccountMood.Down));

            var headline = happened.OfType<AlarmRaised>().FirstOrDefault() is { } alarm ? alarm.By is { } hand ? $"{Who(hand)} sets off the alarm" : "The alarm goes"
                : happened.OfType<ReliefArrived>().Any() ? "The relief team arrives"
                : happened.OfType<PowerCut>().Any() ? "The lights go out"
                : fell.Where(id => people[id].Side == Side.Player).Select(id => $"They bring down {people[id].Name}").FirstOrDefault()
                ?? stirred
                ?? fell.Select(id => $"They lose {Who(id)}").FirstOrDefault()
                ?? trace.Plans.Where(p => p.Round == number).Select(p => Aim(p.Words)).LastOrDefault();
            if (headline is null && number > 1 && lines.All(l => l.Mood == AccountMood.Calm)) continue;
            account.Add(new AccountRound(number, headline ?? (number == 1 ? "A quiet night" : "The fight goes on"), lines));
        }
        return account;

        string Who(int id) => people.TryGetValue(id, out var s) ? s.Name.Contains('.') ? s.Name : $"{Words.Of(s.Role, s.Side == Side.Player ? s.Title : null)} {s.Name}" : "Somebody";
    }

    /// <summary>A reason as it stands in the diary, without its numbers and its shorthand.</summary>
    private static string Plain(string reason)
    {
        var words = Regex.Replace(reason, @",? ?\d+ ?%( is)?", "").Trim();
        if (words.StartsWith("surprise: ")) words = $"taken by surprise, {words["surprise: ".Length..]}";
        else if (words.StartsWith("overwatch: ")) words = words.Contains("lets it go") ? "had his sights on somebody, and let it go" : "was waiting for this, and fires";
        else if (words.IndexOf(": ") is var colon and > 0 && !words.StartsWith("calling")) words = words[(colon + 2)..];
        return Upper(words);
    }

    /// <summary>What the planner wanted, without who was told to do which part of it.</summary>
    private static string Aim(string plan)
    {
        var first = plan.Split(';')[0].Trim();
        if (first.StartsWith("trouble ")) return $"They go for you {first["trouble ".Length..]}";
        return first.StartsWith("lost them") ? $"They have lost you{first["lost them".Length..]}" : Upper(first);
    }

    private static string Upper(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];

    private static int Rank(string mood) => mood.ToLowerInvariant() switch { "suspicious" => 1, "searching" => 2, "fighting" => 3, _ => 0 };

    private static AccountMood MoodOf(string mood) => mood.ToLowerInvariant() switch
    {
        "suspicious" or "guarding" => AccountMood.Uneasy, "searching" => AccountMood.Searching, "fighting" => AccountMood.Fighting, _ => AccountMood.Calm,
    };
}

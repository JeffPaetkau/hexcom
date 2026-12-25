using System.Collections.Generic;
using System.Linq;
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
                foreach (var thought in own)
                {
                    var words = Upper(thought.Reason);
                    if (words.Length == 0 || words == before) continue;
                    before = said[own.Key] = words;
                    lines.Add(new AccountLine(Who(own.Key), words, MoodOf(thought.Mood)));

                    var rank = Rank(thought.Mood);
                    if (rank <= worst.GetValueOrDefault(own.Key) || rank <= stir) continue;
                    stir = rank;
                    stirred = $"{Who(own.Key)} {(rank switch { 1 => "notices something", 2 => "knows somebody is there and goes looking", _ => "sees one of you" })}";
                }
                foreach (var thought in own) worst[own.Key] = System.Math.Max(worst.GetValueOrDefault(own.Key), Rank(thought.Mood));
            }

            var happened = events[number];
            var fell = happened.OfType<WentDown>().Select(d => d.Soldier).Distinct().Where(people.ContainsKey).ToList();
            foreach (var id in fell.Where(id => people[id].Side == Side.Hostile)) lines.Add(new AccountLine(Who(id), "Down", AccountMood.Down));

            var headline = happened.OfType<AlarmRaised>().Any() ? "The alarm goes"
                : happened.OfType<ReliefArrived>().Any() ? "The relief team arrives"
                : happened.OfType<PowerCut>().Any() ? "The lights go out"
                : fell.Where(id => people[id].Side == Side.Player).Select(id => $"They bring down {people[id].Name}").FirstOrDefault()
                ?? stirred
                ?? fell.Select(id => $"They lose {Who(id)}").FirstOrDefault()
                ?? trace.Plans.Where(p => p.Round == number).Select(p => Upper(p.Words)).LastOrDefault();
            if (headline is null && number > 1 && lines.All(l => l.Mood == AccountMood.Calm)) continue;
            account.Add(new AccountRound(number, headline ?? (number == 1 ? "A quiet night" : "Still at it"), lines));
        }
        return account;

        string Who(int id) => people.TryGetValue(id, out var s) ? $"{Words.Of(s.Role)} {s.Name}" : "Somebody";
    }

    private static string Upper(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];

    private static int Rank(string mood) => mood.ToLowerInvariant() switch { "suspicious" => 1, "searching" => 2, "fighting" => 3, _ => 0 };

    private static AccountMood MoodOf(string mood) => mood.ToLowerInvariant() switch
    {
        "suspicious" or "guarding" => AccountMood.Uneasy, "searching" => AccountMood.Searching, "fighting" => AccountMood.Fighting, _ => AccountMood.Calm,
    };
}

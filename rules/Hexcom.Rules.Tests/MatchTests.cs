using System;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Sites;
using Xunit.Abstractions;

namespace Hexcom.Rules.Tests;

public class MatchTests
{
    private readonly ITestOutputHelper _out;

    public MatchTests(ITestOutputHelper output) => _out = output;

    private static Battle Outpost(int seed)
    {
        return new Battle(Rosters.Station, Rosters.Outpost(Rosters.Station), seed);
    }

    [Fact]
    public void Aimless_matches_run_to_an_end_without_breaking()
    {
        for (var seed = 1; seed <= (StressTests.On ? 6 : 1); seed++)
        {
            var battle = Outpost(seed);
            var result = MatchRunner.Play(battle, new Wanderer(seed), new Wanderer(seed + 100), 25);
            _out.WriteLine(result.ToString());
            foreach (var g in battle.Log.GroupBy(e => e.GetType().Name)) _out.WriteLine($"   {g.Key} {g.Count()}");
            Assert.Equal(0, result.Refusals);

            // The log is in order of time and everybody is somewhere he can stand, alone.
            for (var i = 1; i < battle.Log.Count; i++) Assert.True(battle.Log[i].At >= battle.Log[i - 1].At, $"{battle.Log[i - 1]} then {battle.Log[i]}");
            Assert.All(battle.Everyone.Where(s => s.InPlay), s => Assert.True(battle.Field.CanStand(s.Hex)));
            Assert.DoesNotContain(battle.Everyone.Where(s => s.InPlay).GroupBy(s => s.Hex), g => g.Count() > 1);
        }
    }

    [Fact]
    public void The_same_seed_and_orders_give_the_same_battle_to_the_last_event()
    {
        string Play()
        {
            var battle = Outpost(7);
            MatchRunner.Play(battle, new Wanderer(3), new Wanderer(4), 8);
            return string.Join("\n", battle.Log.Select(e => e.ToString()));
        }

        Assert.Equal(Play(), Play());
    }

    [Fact]
    public void Hovering_over_a_hex_is_quick()
    {
        var battle = Outpost(2);
        MatchRunner.Play(battle, new Wanderer(8), new Wanderer(9), 5);
        while (battle.Phase == Phase.Reaction || battle.Active!.Side != Side.Player)
            if (battle.Phase == Phase.Reaction) battle.AnswerSuggested();
            else battle.Commit(new EndTurnOrder());

        var view = battle.View(Side.Player);
        var hexes = view.Reach(battle.Active!).All.Where(r => r.Cost > 0).Select(r => r.Hex).ToList();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        foreach (var hex in hexes)
        {
            view.Plan(new MoveOrder(hex));
            view.Report(hex, Stance.Standing);
        }

        var each = clock.Elapsed.TotalMilliseconds / hexes.Count;
        _out.WriteLine($"{each:F2} ms a hex over {hexes.Count}, {view.Contacts.Count} contacts");
        Assert.True(each < 5);
    }

    [Fact]
    public void The_squad_is_told_nothing_of_a_hostile_it_has_never_noticed()
    {
        var battle = Outpost(11);
        MatchRunner.Play(battle, new Wanderer(5), new Wanderer(6), 12);
        var hostile = battle.Everyone.Where(s => s.Side == Side.Hostile).Select(s => s.Id).ToHashSet();
        var met = new System.Collections.Generic.HashSet<int>();
        foreach (var e in battle.View(Side.Player).EventsFrom(0))
        {
            // He who steps out before their eyes is met by that step: what they make of him is written down just after it.
            if (e is ContactChanged c) met.Add(c.Subject);
            if (e is Stepped { ToView: true } seen) met.Add(seen.Soldier);
            var about = e switch
            {
                Stepped s => s.Soldier,
                TurnBegan s => s.Soldier,
                Turned s => s.Soldier,
                ShotFired s => s.Shooter,
                AlertnessChanged s => s.Soldier,
                ActivityDeclared s => s.Soldier,
                TurnEnded s => s.Soldier,
                _ => -1,
            };
            if (hostile.Contains(about)) Assert.Contains(about, met);
        }
    }
}

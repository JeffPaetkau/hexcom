using System;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;
using Xunit;
using Xunit.Abstractions;

namespace Hexcom.Rules.Tests;

/// <summary>The ground a soldier could shoot at and see, as it is drawn round him.</summary>
public sealed class RangeTests
{
    private readonly ITestOutputHelper _out;

    public RangeTests(ITestOutputHelper @out) => _out = @out;

    private static float ChanceAt(SideView view, RangeAnswer answer, Hex hex) => answer.Chance[Index(view, hex)];

    private static bool SeenAt(SideView view, RangeAnswer answer, Hex hex) => answer.Seen[Index(view, hex)];

    private static int Index(SideView view, Hex hex) => view.Ranges.Places.ToList().FindIndex(p => p.Hex == hex);

    [Fact]
    public void The_range_drawn_round_a_soldier_is_what_the_rules_say_of_a_shot_at_a_man_standing_in_each_place()
    {
        var battle = new Battle(Rosters.Station, Rosters.Outpost(Rosters.Station), 1);
        var view = battle.View(Side.Player);
        var dice = new Random(5);
        var enemy = battle.Everyone.First(s => s.Side == Side.Hostile);
        int good = 0, poor = 0, hardly = 0, nothing = 0;
        foreach (var soldier in view.Own.ToList())
            foreach (var stance in new[] { Stance.Standing, Stance.Crouching })
            {
                // Crouched he is put where he has something to lean past or look over.
                var places = view.Ranges.Places.Where(p => stance == Stance.Standing || view.Field.LeansFrom(p.Hex, stance).Count > 0).ToList();
                var from = places[dice.Next(places.Count)].Hex;
                var question = view.AskRange(soldier, from, stance);
                var answer = view.Ranges.Answer(question);
                for (var k = 0; k < 400; k++)
                {
                    var i = dice.Next(answer.Chance.Length);
                    var hex = view.Ranges.Places[i].Hex;
                    var shot = battle.Shot(view.Field, soldier, from, stance, enemy, hex, Stance.Standing, question.Mode);
                    Assert.Equal(shot.Chance, answer.Chance[i], 5);
                    if (view.Field.Stand(from).DistanceTo(view.Ranges.Places[i].Spot) < battle.Rules.Noticing.FarthestMetres) Assert.Equal(shot.Chance > 0 || view.Field.Exposure(from, stance, hex, Stance.Standing, eyeLeans: true) >= battle.Rules.Noticing.LeastExposure, answer.Seen[i]);
                    if (shot.Chance >= 0.55) good++; else if (shot.Chance >= 0.25) poor++; else if (shot.Chance > 0) hardly++; else nothing++;
                }
            }
        _out.WriteLine($"good {good}, poor {poor}, hardly {hardly}, nothing {nothing}");
        Assert.True(Math.Min(Math.Min(good, poor), Math.Min(hardly, nothing)) > 0);
    }

    [Fact]
    public void It_is_the_chance_he_is_told_when_he_aims_and_a_shot_fired_makes_the_next_one_worse()
    {
        var battle = Rosters.Duel(20, Alertness.Alert, seed: 3);
        CombatTests.Until(battle, 0);
        var view = battle.View(Side.Player);
        for (var shots = 0; shots < 2; shots++)
        {
            var (me, him) = (battle.Active!, battle.Everyone[1]);
            if (him.Down) return;
            var told = view.Plan(new FireOrder(1)).Shot!;
            var answer = view.Ranges.Answer(view.AskRange(me, me.Hex, me.Stance));
            Assert.Equal(told.Chance, ChanceAt(view, answer, him.Hex), 5);
            if (shots == 1) Assert.True(ChanceAt(view, view.Ranges.Answer(view.AskRange(me, me.Hex, me.Stance, nextTurn: true)), him.Hex) > told.Chance);
            battle.Commit(new FireOrder(1));
            battle.AnswerSuggested();
            if (battle.Active != me) return;
        }
    }

    [Fact]
    public void A_wall_cuts_it_and_an_energy_fence_lets_him_see_and_not_shoot()
    {
        var battle = Rosters.Duel(30, walls: new[] { new Wall("w", new(10, -20), new(10, 0), 3), new Wall("f", new(10, 0), new(10, 20), 3, Matter.Field) });
        var view = battle.View(Side.Player);
        var answer = view.Ranges.Answer(view.AskRange(battle.Everyone[0], battle.Everyone[0].Hex, Stance.Standing));
        Hex At(double x, double z) => battle.Field.Nearest(new(x, z))!.Value;
        Assert.True(ChanceAt(view, answer, At(6, -4)) > 0.5);
        Assert.Equal((0f, false), (ChanceAt(view, answer, At(16, -6)), SeenAt(view, answer, At(16, -6))));
        Assert.Equal((0f, true), (ChanceAt(view, answer, At(16, 6)), SeenAt(view, answer, At(16, 6))));
    }

    [Fact]
    public async Task A_question_can_be_answered_on_another_thread_and_keeps_to_the_ground_as_it_was_when_asked()
    {
        var battle = Rosters.Duel(30, walls: new[] { new Wall("f", new(10, -30), new(10, 30), 3, Matter.Field) });
        var view = battle.View(Side.Player);
        var me = battle.Everyone[0];
        var before = view.AskRange(me, me.Hex, Stance.Standing);
        view.Field.CutPower();
        var after = view.AskRange(me, me.Hex, Stance.Standing);
        Assert.NotEqual(before, after);
        Assert.Equal(after, view.AskRange(me, me.Hex, Stance.Standing));
        var there = battle.Field.Nearest(new(16, 0))!.Value;
        var answers = await Task.WhenAll(new[] { before, after, before }.Select(q => Task.Run(() => view.Ranges.Answer(q))));
        Assert.Equal(new[] { true, false, true }, answers.Select(a => ChanceAt(view, a, there) == 0));
    }

    [Fact]
    public void The_whole_outpost_is_worked_out_in_a_moment()
    {
        var battle = new Battle(Rosters.Station, Rosters.Outpost(Rosters.Station), 1);
        var view = battle.View(Side.Player);
        var clock = Stopwatch.StartNew();
        var places = view.Ranges.Places;
        _out.WriteLine($"made in {clock.Elapsed.TotalMilliseconds:0} ms, {places.Count} places");
        var dice = new Random(2);
        var worst = 0.0;
        var sum = 0.0;
        foreach (var soldier in view.Own.ToList())
            for (var k = 0; k < 10; k++)
            {
                clock.Restart();
                var question = view.AskRange(soldier, places[dice.Next(places.Count)].Hex, Stance.Standing);
                var asked = clock.Elapsed.TotalMilliseconds;
                view.Ranges.Answer(question);
                var took = clock.Elapsed.TotalMilliseconds;
                if (k == 0) _out.WriteLine($"{soldier.Name}: asked in {asked:0.00} ms, answered in {took:0} ms");
                (worst, sum) = (Math.Max(worst, took), sum + took);
            }
        _out.WriteLine($"on average {sum / 40:0} ms, at worst {worst:0} ms");
        Assert.True(sum / 40 < 2000);
    }
}

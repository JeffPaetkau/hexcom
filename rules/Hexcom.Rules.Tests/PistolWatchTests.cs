using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;
using Xunit;
using Xunit.Abstractions;

namespace Hexcom.Rules.Tests;

/// <summary>Overwatch and ambush with the silenced pistol: what is said when the question comes up is what the shot then does.</summary>
public class PistolWatchTests
{
    private readonly ITestOutputHelper _out;

    public PistolWatchTests(ITestOutputHelper output) => _out = output;

    /// <summary>One of ours at the middle on the watch with the pistol, and a guard who walks. The first question about him, or null.</summary>
    private static (Battle Battle, ReactionOffer Offer)? Watch(int seed, Point guard, double facing, Point goes, Alertness awake = Alertness.Relaxed, bool ambush = false)
    {
        var battle = new Battle(Plans.Empty(), new[] { QuietTests.Ours(0, 0, 90), QuietTests.Guard(guard.X, guard.Z, facing, awake) }, seed);
        QuietTests.Study(battle);
        var toward = Bearing.Of(battle.Active!.Hex, battle.Everyone[1].Hex)!.Value;
        if (!battle.Commit(ambush ? new ArmAmbushOrder(toward, 120, true) : new OverwatchOrder(toward, 120, true)).Allowed) return null;
        CombatTests.Turn(battle, 1);
        if (battle.Active is not { Id: 1 } || !battle.Commit(new MoveOrder(QuietTests.At(battle, goes.X, goes.Z), KeepFacing: true)).Allowed) return null;
        return battle.Window is { Asked: Side.Player } window && window.Open.FirstOrDefault(o => o.Kind is ReactionKind.Overwatch or ReactionKind.Ambush) is { } offer ? (battle, offer) : null;
    }

    [Fact]
    public void The_pistol_is_drawn_and_the_arc_held_in_one_and_the_rifle_is_taken_back_the_same_way()
    {
        var battle = new Battle(Plans.Empty(), new[] { QuietTests.Ours(0, 0, 90), QuietTests.Guard(20, 0, 90) }, 1);
        var me = battle.Everyone[0];
        Assert.Equal(5, battle.Plan(new OverwatchOrder(90, 60)).Cost);
        Assert.Equal(5, battle.Plan(new OverwatchOrder(90, 60, false)).Cost);
        var plan = battle.Plan(new OverwatchOrder(90, 60, true));
        Assert.Equal((10, 62), (plan.Cost, plan.BankAfter));
        Assert.Equal(battle.Plan(new ArmAmbushOrder(90, 60)).Cost + 5, battle.Plan(new ArmAmbushOrder(90, 60, true)).Cost);

        battle.Commit(plan.Order);
        CombatTests.Turn(battle, 1);
        Assert.Same(me.Sidearm, me.Weapon);
        Assert.Equal(62, me.Bank);
        Assert.NotNull(me.Held);

        while (battle.Active!.Id != 0 && !battle.Choose(0)) battle.Commit(new EndTurnOrder());
        // Taken up again it is with what he has in his hands.
        Assert.Equal(5, battle.Plan(new EndTurnOrder()).Cost);
        Assert.Equal(10, battle.Plan(new OverwatchOrder(90, 60, false)).Cost);
        battle.Commit(new OverwatchOrder(90, 60, false));
        Assert.Same(me.Main, me.Weapon);
    }

    [Fact]
    public void Without_the_points_for_both_it_is_refused_and_says_why()
    {
        var battle = new Battle(Plans.Empty(), new[] { QuietTests.Ours(0, 0, 90), QuietTests.Guard(20, 0, 90) }, 1);
        var me = battle.Everyone[0];
        for (var i = 0; me.Ap > 9; i++) if (!battle.Commit(new StanceOrder(me.Stance == Stance.Standing ? Stance.Crouching : Stance.Standing)).Allowed) break;
        Assert.InRange(me.Ap, 1, 9);
        Assert.Equal($"10 points needed to take it in hand and wait, {me.Ap} left", battle.Plan(new OverwatchOrder(90, 60, true)).Refusal);
        Assert.Null(Record.Exception(() => battle.Commit(new OverwatchOrder(90, 60, true))));
        Assert.Same(me.Main, me.Weapon);

        var none = new Battle(Plans.Empty(), new[] { Rosters.Ours(new Point(0, 0), 90), QuietTests.Guard(20, 0, 90) }, 1);
        Assert.Equal("He has no second weapon", none.Plan(new OverwatchOrder(90, 60, true)).Refusal);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Out_of_the_watch_an_aimed_round_puts_down_one_who_suspects_nothing(bool ambush)
    {
        var (hits, asked) = (0, 0);
        for (var seed = 1; seed <= 30; seed++)
        {
            // He goes past with his back to him.
            if (Watch(seed, new(8, -2), 90, new(10, -1), ambush: ambush) is not var (battle, offer)) continue;
            asked++;
            var aimed = offer.Options.Single(o => o.Shot is { Mode.Name: "Aimed" });
            Assert.True(aimed.Shot!.Unsuspecting);
            Assert.All(offer.Options.Where(o => o.Shot is { Mode.Name: "Snap" }), o => Assert.False(o.Shot!.Unsuspecting && o.Shot.Range > 8));
            Assert.Equal(aimed.Shot.Chance, aimed.Shot.DownChance, 3);
            battle.Answer(0, aimed);
            QuietTests.Settle(battle);
            if (battle.Log.OfType<Hurt>().FirstOrDefault(h => h.Soldier == 1) is not { } hurt) continue;
            hits++;
            Assert.True(battle.Everyone[1].Down, $"{hurt.Damage}");
        }

        _out.WriteLine($"asked {asked}, hit {hits}");
        Assert.True(hits >= 8, $"{hits} of {asked}");
    }

    [Fact]
    public void One_who_is_awake_is_only_hurt_and_it_is_said_so()
    {
        var hits = 0;
        for (var seed = 1; seed <= 30; seed++)
        {
            if (Watch(seed, new(9, -2), 90, new(11, -1), Alertness.Alert) is not var (battle, offer)) continue;
            var aimed = offer.Options.Single(o => o.Shot is { Mode.Name: "Aimed" });
            Assert.False(aimed.Shot!.Unsuspecting);
            Assert.True(aimed.Shot.DownChance < 0.01);
            battle.Answer(0, aimed);
            QuietTests.Settle(battle);
            if (battle.Log.OfType<Hurt>().FirstOrDefault(h => h.Soldier == 1) is null) continue;
            hits++;
            Assert.False(battle.Everyone[1].Down);
        }

        Assert.True(hits >= 8, $"{hits}");
    }

    /// <summary>
    /// Every way past him and up to him, from 5 to 14 metres: whether one round is enough was settled when the question came up, and by the time it lands he may
    /// have seen too much. A hit is worth three times as much to somebody who suspects nothing, so it can be told from the wound.
    /// </summary>
    [Fact]
    public void Whether_it_puts_him_down_is_said_as_it_will_be_when_the_shot_lands()
    {
        var (said, right, wrong) = (new int[2], 0, new List<string>());
        foreach (var awake in new[] { Alertness.Relaxed, Alertness.Wary })
            for (var far = 5; far <= 14; far += 3)
                for (var round = 0; round < 360; round += 45)
                    for (var seed = 1; seed <= 4; seed++)
                    {
                        var way = round * Math.PI / 180;
                        var goes = new Point(far + 5 * Math.Sin(way), -5 * Math.Cos(way));
                        if (Watch(seed, new(far, 0), round, goes, awake) is not var (battle, offer) || offer.Options.FirstOrDefault(o => o.Shot is { Mode.Name: "Aimed" }) is not { } aimed) continue;
                        battle.Answer(0, aimed);
                        QuietTests.Settle(battle);
                        if (battle.Log.OfType<Hurt>().FirstOrDefault(h => h.Soldier == 1) is not { } hurt) continue;
                        said[aimed.Shot!.Unsuspecting ? 1 : 0]++;
                        if (aimed.Shot.Unsuspecting == hurt.Damage > 18) right++;
                        else wrong.Add($"{awake} at {far} m going {round}: said {aimed.Shot.Unsuspecting} at {aimed.Shot.Range:0.0} m, {hurt.Damage} damage");
                    }

        _out.WriteLine($"said that it would {said[1]} times and that it would not {said[0]} times: {right} right, {wrong.Count} wrong\n{string.Join("\n", wrong)}");
        Assert.True(said[0] > 5 && said[1] > 20, $"{said[0]} {said[1]}");
        Assert.True(wrong.Count == 0, $"{right} right, {wrong.Count} wrong: {string.Join("; ", wrong.Take(12))}");
    }
}

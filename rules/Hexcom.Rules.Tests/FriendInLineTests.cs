using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Tests;

/// <summary>Somebody stands between the shooter and his man: the shot is allowed, says what it risks, and what it says is what comes of it.</summary>
public class FriendInLineTests
{
    /// <summary>The shooter at the origin, his man 12 m north of him, and others in between. North and south the places are a metre apart exactly.</summary>
    private static Battle Range(int seed, Firearm? weapon, params RosterEntry[] between)
    {
        var battle = new Battle(Plans.Empty(40), new[] { Rosters.Ours(new(0, 0), 0, weapon, initiative: 40), Rosters.Theirs(new(0, -12), Away) }.Concat(between).ToArray(), seed);

        // Until he has made out everybody there is.
        for (var i = 0; i < 30 && (battle.Active!.Id != 0 || battle.Everyone.Any(o => o.Side == Side.Hostile && !battle.View(Side.Player).ContactsOf(0).Any(c => c.Subject == o.Id && c.InView))); i++)
        {
            battle.Commit(new EndTurnOrder());
            battle.AnswerSuggested();
        }

        return battle;
    }

    private const double Away = 0;

    /// <summary>So far on, and so far to the side.</summary>
    private static RosterEntry Mate(double on, double side = 0, bool low = false)
        => Rosters.Ours(new(side, -on), 0, initiative: 2, name: "Reyes") with { Stance = low ? Stance.Crouching : Stance.Standing };

    private static ShotPlan Plan(Battle battle, string mode = "Standard")
    {
        var plan = battle.Plan(new FireOrder(1, mode));
        Assert.True(plan.Allowed, plan.Refusal);
        return plan.Shot!;
    }

    [Fact]
    public void A_friend_squarely_between_covers_nearly_all_of_him_and_the_shot_is_still_allowed()
    {
        var clear = Plan(Range(1, null));
        Assert.Equal(0, clear.Covered);
        Assert.Empty(clear.Risks);
        foreach (var x in new[] { 1.0, 2, 6, 11 })
        {
            var battle = Range(1, null, Mate(x));
            var shot = Plan(battle);
            Assert.True(shot.Covered > 0.8, $"{x} m: {shot.Covered:P0}");
            Assert.Equal(clear.Chance * (1 - shot.Covered), shot.Chance, 6);
            Assert.Equal("Reyes", Assert.Single(shot.Risks).Name);
            Assert.True(shot.Risk >= 0.8 * clear.Chance, $"{x} m: {shot.Risk:P0}");
            Assert.StartsWith("May hit Reyes ", battle.Plan(new FireOrder(1, "Standard")).Warning);
        }
    }

    [Fact]
    public void Over_a_crouched_friend_he_shoots_at_nearly_no_cost()
    {
        foreach (var x in new[] { 1.0, 2, 4 })
        {
            var shot = Plan(Range(1, null, Mate(x, low: true)));
            Assert.True(shot.Covered < 0.35, $"{x} m: {shot.Covered:P0}");
        }
    }

    [Fact]
    public void One_at_his_elbow_or_behind_him_is_in_no_danger()
    {
        foreach (var (x, z) in new[] { (0.5, 0.87), (0.5, -0.87), (-0.5, 0.87), (-1.0, 0.0), (-3.0, 0.0) })
            Assert.Empty(Plan(Range(1, null, Mate(x, z))).Risks);
    }

    [Fact]
    public void An_enemy_between_is_told_of_only_if_he_is_seen_and_stops_the_round_either_way()
    {
        var other = Rosters.Theirs(new(0, -6), Away, name: "Second");
        var battle = Range(1, null, other);
        Assert.Contains(battle.View(Side.Player).ContactsOf(0), c => c.Subject == 2 && c.InView);
        var shot = Plan(battle);
        Assert.True(shot.Covered > 0.8);
        Assert.Empty(shot.Risks);
        Assert.True(Hits(40, seed => Range(seed, null, other), "Standard").GetValueOrDefault(2) > 0);
    }

    [Theory]
    [InlineData(1.0, 0, false, "Standard")]
    [InlineData(6.0, 0, false, "Standard")]
    [InlineData(6.0, 0, false, "Snap")]
    [InlineData(6.5, 0.87, false, "Standard")]
    [InlineData(3.0, 0, true, "Standard")]
    public void What_the_plan_says_of_friend_and_target_is_what_comes_of_it(double x, double z, bool low, string mode)
    {
        const int shots = 600;
        var plan = Plan(Range(1, null, Mate(x, z, low)), mode);
        var hits = Hits(shots, seed => Range(seed, null, Mate(x, z, low)), mode);
        double his = hits.GetValueOrDefault(2) / (double)shots, target = hits.GetValueOrDefault(1) / (double)shots;
        var any = 1 - plan.Rounds.Aggregate(1.0, (none, c) => none * (1 - c));
        Assert.True(Math.Abs(his - plan.Risk) < 0.06, $"Reyes: said {plan.Risk:P0}, hit in {his:P0}");
        Assert.True(Math.Abs(target - any) < 0.06, $"target: said {any:P0}, hit in {target:P0}");
    }

    [Fact]
    public void On_overwatch_he_does_not_fire_by_himself_past_a_friend_but_the_player_may_tell_him_to()
    {
        foreach (var inTheWay in new[] { false, true })
        {
            // He watches north; a guard walks across there, with a friend right before the watcher or well out of it.
            var battle = new Battle(Plans.Empty(40), new[]
            {
                Rosters.Ours(new(0, 0), 0, initiative: 40), Rosters.Theirs(new(1.73, -12), Away, initiative: 5),
                Rosters.Ours(inTheWay ? new(0, -1) : new(0, 6), 0, initiative: 1, name: "Reyes"),
            }, 3);

            // It is no secret any more that they are here.
            Assert.True(battle.Commit(new ThrowOrder(battle.Field.Nearest(new(-12, 14))!.Value)).Allowed);
            Assert.True(battle.Commit(new OverwatchOrder(0, 60)).Allowed);
            while (battle.Active!.Id != 1)
            {
                battle.Commit(new EndTurnOrder());
                battle.AnswerSuggested();
            }

            battle.Commit(new MoveOrder(new Point(-1.73, -12).Hex()));
            var asked = battle.Window!.Open.Single(o => o.Reactor == 0);
            var shots = asked.Options.Where(o => o.Action == ReactionAction.Fire).ToList();
            Assert.NotEmpty(shots);
            if (!inTheWay)
            {
                Assert.All(shots, o => Assert.Equal(0, o.Shot!.Risk));
                Assert.Equal(ReactionAction.Fire, asked.Suggested.Action);
                continue;
            }

            Assert.Contains(shots, o => o.Shot!.Risk > battle.Rules.Reactions.FriendRisk && o.Words.Contains("may hit Reyes"));
            Assert.False(asked.Suggested.Action == ReactionAction.Fire && asked.Suggested.Shot!.Risk > battle.Rules.Reactions.FriendRisk);
            battle.Answer(0, shots.MaxBy(o => o.Shot!.Risk)!);
            Assert.Contains(battle.Log.OfType<ShotFired>(), s => s.Shooter == 0);
        }
    }

    [Fact]
    public void The_silenced_pistol_and_a_beam_do_the_same()
    {
        foreach (var weapon in new[] { Armoury.QuietPistol, Armoury.GuardBeam })
        {
            var clear = Plan(Range(1, weapon), weapon.Modes[0].Name);
            var shot = Plan(Range(1, weapon, Mate(5)), weapon.Modes[0].Name);
            Assert.True(shot.Covered > 0.8, weapon.Name);
            Assert.True(shot.Chance < 0.3 * clear.Chance, weapon.Name);
            Assert.True(Hits(60, seed => Range(seed, weapon, Mate(5)), weapon.Modes[0].Name).GetValueOrDefault(2) > 0, weapon.Name);
        }
    }

    /// <summary>In how many of so many single orders each was hit at least once.</summary>
    private static Dictionary<int, int> Hits(int shots, Func<int, Battle> set, string mode)
    {
        var hits = new Dictionary<int, int>();
        for (var seed = 1; seed <= shots; seed++)
        {
            var battle = set(seed);
            Assert.True(battle.Commit(new FireOrder(1, mode)).Allowed);
            foreach (var who in battle.Log.OfType<ShotFired>().Where(s => s.Shooter == 0 && s.StruckSoldier is not null).Select(s => s.StruckSoldier!.Value).Distinct())
                hits[who] = hits.GetValueOrDefault(who) + 1;
        }

        return hits;
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;
using Xunit;

namespace Hexcom.Rules.Tests;

/// <summary>What a side goes on believing about somebody who has died where none of it could see.</summary>
public sealed class BeliefTests
{
    /// <summary>
    /// One of ours has seen a guard past the end of a wall, gone behind the wall and thrown a grenade over it. The guard has as many hit points as
    /// is asked, and that is all that tells one such battle from another.
    /// </summary>
    private static Battle ThrownAt(Role role, int hitPoints, bool everybody = false)
    {
        var battle = new Battle(Plans.Empty(60, new Wall("w", new(6, -25), new(6, 5), 2.5)), new[]
        {
            Rosters.Ours(new(0, 14), 135) with { Grenades = 2 },
            Rosters.Theirs(new(12, 0), 90) with { Role = role, Stats = new SoldierStats { Initiative = 1, HitPoints = hitPoints } },
        }, 3, RuleBook.Default with { Turns = new TurnRules { EveryEnemyInOrder = everybody } });
        CombatTests.Until(battle, 0);
        Assert.True(battle.View(Side.Player).ContactOn(1) is { InView: true });
        Assert.True(battle.Commit(new MoveOrder(new Point(0, 4).Hex())).Allowed);
        CombatTests.Until(battle, 0);
        Assert.True(battle.View(Side.Player).ContactOn(1) is { InView: false });
        Assert.True(battle.Commit(new ThrowOrder(new Point(12, 0).Hex())).Allowed);
        return battle;
    }

    /// <summary>Everything ours could read off the screen about him.</summary>
    private static string Told(Battle battle)
    {
        var view = battle.View(Side.Player);
        var blast = view.Plan(new ThrowOrder(new Point(12, 0).Hex())).Blast?.Victims.Select(v => $"{v.Soldier} {v.Chance:0.00} {v.ExpectedDamage:0.0} {v.StillThere:0.00}") ?? Array.Empty<string>();
        return string.Join("; ", view.Strip.Select(e => $"{e.Soldier} {e.Name} {e.Acted}").Concat(blast).Concat(view.Contacts.Concat(view.Remembered).Select(c => c.ToString()))
            .Append(view.Mission.Statistics.HostilesDown.ToString()).Append(view.Report(new Point(0, 12).Hex(), Stance.Standing).Danger.ToString("0.000")));
    }

    [Theory]
    [InlineData(Role.Sentry)]
    [InlineData(Role.Trooper)]
    public void Nothing_ours_are_told_says_whether_a_grenade_over_a_wall_killed_him_or_hurt_him(Role role)
    {
        Battle dead = ThrownAt(role, 15), hurt = ThrownAt(role, 60);
        Assert.True(dead.Everyone[1].Down && !hurt.Everyone[1].Down && hurt.Everyone[1].HitPoints < 60);
        for (var round = 0; round < 8; round++)
        {
            Assert.Equal(Told(hurt), Told(dead));
            Assert.Contains(dead.View(Side.Player).Strip, e => e.Side == Side.Hostile || round > 2);
            Assert.Equal(hurt.View(Side.Player).EventsFrom(0).Select(e => e.GetType().Name), dead.View(Side.Player).EventsFrom(0).Select(e => e.GetType().Name));
            CombatTests.Until(hurt, 0);
            CombatTests.Until(dead, 0);
        }
    }

    /// <summary>Jeff: a kill shows in the turn order at once, even if nobody saw it. It is the one thing told that the squad cannot know.</summary>
    [Fact]
    public void Only_the_turn_order_says_that_he_fell_unseen()
    {
        Battle dead = ThrownAt(Role.Sentry, 15, everybody: true), hurt = ThrownAt(Role.Sentry, 60, everybody: true);
        SideView of = dead.View(Side.Player), other = hurt.View(Side.Player);
        Assert.True(of.StripComplete && !dead.View(Side.Hostile).StripComplete);
        var place = Assert.Single(other.Strip, e => e.Side == Side.Hostile);
        Assert.Equal((1, "Theirs", false), (place.Soldier, place.Name, place.Unfound));
        Assert.DoesNotContain(of.Strip, e => e.Side == Side.Hostile);
        Assert.Equal(place.Key, Assert.Single(of.EventsFrom(0).OfType<LeftTheOrder>()).Key);
        Assert.Equal(other.EventsFrom(0).Select(e => e.GetType().Name), of.EventsFrom(0).Where(e => e is not LeftTheOrder).Select(e => e.GetType().Name));
        Assert.Equal(other.Contacts.Select(c => c.ToString()), of.Contacts.Select(c => c.ToString()));
        Assert.Equal(0, of.Mission.Statistics.HostilesDown);
    }

    [Fact]
    public void A_stranger_has_his_place_in_the_order_and_keeps_its_number_when_he_is_found()
    {
        var battle = new Battle(Plans.Empty(60, new Wall("w", new(6, -5), new(6, 3), 3)), new[] { Rosters.Ours(new(0, 0), 90), Rosters.Theirs(new(12, 0), 90), Rosters.Theirs(new(-50, -30), 90) }, 1);
        CombatTests.Until(battle, 0);
        var view = battle.View(Side.Player);
        var strangers = view.Strip.Where(e => e.Side == Side.Hostile).ToList();
        Assert.Equal(2, strangers.Count);
        Assert.All(strangers, e => Assert.True(e is { Unfound: true, Name: null, Role: null } && e.Soldier < 0));

        Assert.True(battle.Commit(new MoveOrder(battle.Field.Nearest(new(1, 9))!.Value)).Allowed);
        battle.AnswerSuggested();
        battle.Commit(new TurnOrder(50));
        var found = Assert.Single(view.Strip, e => e.Side == Side.Hostile && !e.Unfound);
        Assert.Equal((1, "Theirs"), (found.Soldier, found.Name));
        Assert.Contains(strangers, e => e.Key == found.Key);
    }

    [Theory]
    [InlineData(15)]
    [InlineData(60)]
    public void A_cry_moves_the_mark_of_the_man_who_gave_it(int hitPoints)
    {
        // Somebody else of ours is within earshot of him, and has heard nothing of him so far. The guard has gone nine metres since he was last seen.
        var battle = new Battle(Plans.Empty(60, new Wall("w", new(6, -25), new(6, 5), 2.5)), new[]
        {
            Rosters.Ours(new(0, 14), 135, initiative: 40) with { Grenades = 2 }, Rosters.Ours(new(3, -10), 270, name: "Other"),
            Rosters.Theirs(new(12, 0), 0) with { Stats = new SoldierStats { Initiative = 1, HitPoints = hitPoints } },
        }, 3);
        var view = battle.View(Side.Player);
        CombatTests.Until(battle, 0);
        Assert.True(view.ContactOn(2) is { InView: true });
        battle.Commit(new MoveOrder(new Point(0, 4).Hex()));
        CombatTests.Until(battle, 2);
        Assert.True(battle.Commit(new MoveOrder(new Point(12, -9).Hex(), Gait.Crouched)).Allowed);
        CombatTests.Until(battle, 0);
        Assert.True(view.ContactOn(2)!.Place.DistanceTo(battle.Everyone[2].Hex) > 6);

        var before = battle.Log.Count;
        Assert.True(battle.Commit(new ThrowOrder(battle.Everyone[2].Hex)).Allowed);
        var cry = view.EventsFrom(before).OfType<NoiseHeard>().Single(n => n.Noise == NoiseKind.Cry);
        var now = view.ContactOn(2)!;
        Assert.Equal((cry.Place, cry.Blur, 0, LearnedBy.Sound), (now.Place, now.Blur, now.RoundsOld, now.How));
        Assert.Equal(hitPoints < 22, battle.Everyone[2].Down);
        Assert.DoesNotContain(view.EventsFrom(before), e => e is WentDown or Hurt);
    }

    [Fact]
    public void A_voice_overheard_moves_the_mark_too_though_another_of_ours_was_the_one_who_knew_him()
    {
        var battle = new Battle(Plans.Empty(60, new Wall("w", new(6, -25), new(6, 5), 2.5)), new[]
        {
            Rosters.Ours(new(0, 14), 135, initiative: 40), Rosters.Ours(new(3, -19), 270, name: "Other"),
            Rosters.Theirs(new(12, 0), 0), Rosters.Theirs(new(12, -28), 0, initiative: -20, name: "Mate"),
        }, 3);
        var view = battle.View(Side.Player);
        CombatTests.Until(battle, 0);
        Assert.True(view.ContactOn(2) is { InView: true });
        battle.Commit(new MoveOrder(new Point(0, 4).Hex()));
        CombatTests.Until(battle, 2);
        Assert.True(battle.Commit(new MoveOrder(new Point(12, -9).Hex(), Gait.Crouched)).Allowed);
        Assert.True(view.ContactOn(2)!.Place.DistanceTo(battle.Everyone[2].Hex) > 6);
        Assert.True(battle.Commit(new CallOrder(Channel.Shout, Topic: Topic.Orders)).Allowed);
        var now = view.ContactOn(2)!;
        Assert.True(now is { How: LearnedBy.Sound, RoundsOld: 0 } && battle.Field.Stand(now.Place).Plan.DistanceTo(battle.Field.Stand(battle.Everyone[2].Hex).Plan) < now.Blur + 1, now.ToString());
    }

    [Fact]
    public void How_hurt_he_is_is_known_as_he_was_last_seen_whoever_did_it_and_no_later()
    {
        var battle = ThrownAt(Role.Sentry, 60);
        var view = battle.View(Side.Player);
        var left = battle.Everyone[1].HitPoints;
        Assert.InRange(left, 1, 59);
        Assert.Equal(60, view.HealthSeen(1));
        Assert.Equal(0, view.Plan(new ThrowOrder(new Point(12, 0).Hex())).Blast!.Victims.Single().DownChance);

        // Nobody saw it happen, but whoever sees him now sees that.
        CombatTests.Until(battle, 0);
        Assert.True(battle.Commit(new MoveOrder(new Point(0, 14).Hex())).Allowed);
        battle.AnswerSuggested();
        CombatTests.Until(battle, 0);
        battle.Commit(new TurnOrder(135));
        Assert.True(view.ContactOn(1) is { InView: true });
        Assert.Equal(left, view.HealthSeen(1));
    }

    [Fact]
    public void Once_he_is_found_lying_there_he_is_reckoned_with_no_more()
    {
        var battle = ThrownAt(Role.Sentry, 15);
        CombatTests.Until(battle, 0);
        var view = battle.View(Side.Player);
        Assert.Contains(view.Strip, e => e.Soldier == 1);
        Assert.Single(view.Plan(new ThrowOrder(new Point(12, 0).Hex())).Blast!.Victims);

        Assert.True(battle.Commit(new MoveOrder(new Point(0, 14).Hex())).Allowed);
        Assert.True(battle.Commit(new TurnOrder(135)).Allowed);
        Assert.Contains(view.EventsFrom(0), e => e is WentDown { Soldier: 1, FoundSo: true });
        Assert.DoesNotContain(view.Strip, e => e.Soldier == 1);
        Assert.Empty(view.Contacts.Concat(view.Remembered));
        Assert.Equal(1, view.Mission.Statistics.HostilesDown);
    }
}

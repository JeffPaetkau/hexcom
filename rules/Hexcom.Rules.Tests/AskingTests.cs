using System;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;
using Xunit;

namespace Hexcom.Rules.Tests;

/// <summary>When the player is stopped in the middle of somebody else's move, and when his soldiers use their own heads.</summary>
public class AskingTests
{
    private static readonly Wall[] Corner = { new("side", new Point(10, 1), new Point(10, 30), 3), new("end", new Point(10, 1), new Point(14.2, 1), 3) };

    /// <summary>One of ours spends his turn until he has so many points left; then a guard comes out from behind a wall and walks by, looking ahead of him.</summary>
    private static Battle Passing(Point from, double facing, int left, params RosterEntry[] friends)
    {
        var battle = new Battle(Plans.Empty(60, Corner), friends.Prepend(Rosters.Ours(from, facing)).Append(Rosters.Theirs(new(15, 8), 0)).ToArray(), 5);
        while (battle.Active!.Side == Side.Player)
        {
            var me = battle.Active;
            for (var swing = 20; me == battle.Active && me.Id == 0 && me.Ap > left; swing = -swing) battle.Commit(new TurnOrder(facing + swing));
            if (me.Id == 0) battle.Commit(new TurnOrder(facing));
            battle.Commit(new EndTurnOrder());
        }

        WalkOut(battle, -5);
        return battle;
    }

    private static void WalkOut(Battle battle, double to) => Assert.True(battle.Commit(new MoveOrder(battle.Field.Nearest(new(15, to))!.Value, Gait.Run)).Allowed);

    [Fact]
    public void A_passer_by_who_has_noticed_nobody_is_not_worth_stopping_for_and_he_turns_to_watch_by_himself()
    {
        var battle = Passing(new(-15, 0), 140, 20);
        Assert.Equal(Phase.Order, battle.Phase);
        Assert.DoesNotContain(battle.Log, e => e is WindowOpened);
        Assert.Contains(battle.Log, e => e is Reacted { Soldier: 0, Action: ReactionAction.Turn });
        Assert.True(Bearing.Apart(battle.Everyone[0].Facing, 90) < 20);
        Assert.True(battle.View(Side.Player).ContactOn(1) is { InView: true });
    }

    [Fact]
    public void With_nothing_banked_to_turn_with_he_stays_as_he_is_and_nobody_is_asked()
    {
        var battle = Passing(new(-15, 0), 140, 14);
        Assert.Equal(Phase.Order, battle.Phase);
        Assert.Equal(140, battle.Everyone[0].Facing);
    }

    [Fact]
    public void A_fair_shot_at_him_is_worth_asking_about_and_watching_is_still_the_advice()
    {
        var battle = Passing(new(-5, 0), 140, 100);
        var offer = Assert.Single(battle.Window!.Offers);
        Assert.Contains(offer.Options, o => o.Shot?.Chance >= 0.15);
        Assert.Equal(ReactionAction.Turn, offer.Suggested.Action);
    }

    [Fact]
    public void Somebody_about_to_be_seen_is_asked_whether_to_get_down()
    {
        var battle = Passing(new(10, -14), 100, 26);
        var offer = Assert.Single(battle.Window!.Offers);
        Assert.DoesNotContain(offer.Options, o => o.Action == ReactionAction.Fire);
        Assert.Equal(ReactionAction.Crouch, offer.Suggested.Action);
    }

    [Fact]
    public void The_first_man_he_meets_is_worth_a_call_if_nobody_else_knows_and_not_if_they_do()
    {
        var alone = Passing(new(-15, 0), 140, 28, Rosters.Ours(new(20, -40), 0, name: "Away"));
        Assert.Contains(Assert.Single(alone.Window!.Offers).Options, o => o.Action == ReactionAction.Call);

        var beside = Passing(new(-15, 0), 140, 28, Rosters.Ours(new(-15, 3), 90, name: "Beside"));
        Assert.DoesNotContain(beside.Window?.Offers ?? Array.Empty<ReactionOffer>(), o => o.Reactor == 0);
    }

    [Fact]
    public void A_shot_let_go_is_not_offered_again_in_the_same_turn_unless_it_gets_much_better()
    {
        var battle = new Battle(Plans.Empty(60, Corner), new[] { Rosters.Ours(new(-15, 0), 90), Rosters.Theirs(new(15, 8), 0) }, 5);
        Assert.True(battle.Commit(new OverwatchOrder(90, 60)).Allowed);
        WalkOut(battle, -3);
        var offer = Assert.Single(battle.Window!.Offers);
        battle.Answer(0, offer.Options.First(o => o.Action == ReactionAction.Hold));

        WalkOut(battle, -5);
        WalkOut(battle, -7);
        Assert.Equal(Phase.Order, battle.Phase);
        Assert.Single(battle.Log.OfType<WindowOpened>());
    }

    [Fact]
    public void The_squad_can_be_put_down_at_any_way_in_the_site_has()
    {
        var site = Plans.Empty(40) with
        {
            Places = new[] { new Place("start", PlaceKind.Start, new Point(-20, 0), 4, 90, "gap"), new Place("start-rear", PlaceKind.Start, new Point(0, -20), 4, 180, "rear") },
        };
        var roster = new[] { Rosters.Ours(new(-20, 0), 90), Rosters.Ours(new(-20, 3), 90), Rosters.Theirs(new(20, 0)) };

        var rear = new Battle(site, roster, 1, start: "rear").Everyone;
        Assert.True(rear[0].Hex.Point().DistanceTo(new(0, -20)) < 1);
        Assert.True(rear[1].Hex.Point().DistanceTo(new(0, -17)) < 1);
        Assert.Equal(180, rear[0].Facing);
        Assert.True(rear[2].Hex.Point().DistanceTo(new(20, 0)) < 1);

        // A spot for each, where the site has picked them.
        var spots = new[] { new Place("pad-1", PlaceKind.Start, new Point(9, 9), 1, 10, "pad"), new Place("pad-2", PlaceKind.Start, new Point(14, 5), 1, 20, "pad") };
        var pad = new Battle(site with { Places = site.Places.Concat(spots).ToArray() }, roster, 1, start: "pad").Everyone;
        Assert.True(pad[0].Hex.Point().DistanceTo(new(9, 9)) < 1 && pad[1].Hex.Point().DistanceTo(new(14, 5)) < 1);
        Assert.Equal(20, pad[1].Facing);

        Assert.True(new Battle(site, roster, 1).Everyone[0].Hex.Point().DistanceTo(new(-20, 0)) < 1);
        Assert.Throws<ArgumentException>(() => new Battle(site, roster, 1, start: "roof"));
    }

    [Fact]
    public void In_a_quiet_raid_the_advice_is_never_to_shoot_at_somebody_who_has_noticed_nothing()
    {
        // The long rifle is so good a shot that by the damage alone it would always be the advice.
        Battle Watching(bool loud, bool overwatch)
        {
            var ours = Rosters.Ours(new(-15, 0), overwatch ? 90 : 140, Armoury.LongRifle);
            var battle = new Battle(Plans.Empty(60, Corner), new[] { ours, Rosters.Theirs(new(15, 8), 0), Rosters.Theirs(new(-22, 0), 270, name: "Other") with { Stats = new SoldierStats { Initiative = 0 } } }, 5);
            if (loud) battle.Commit(new ThrowOrder(battle.Field.Nearest(new(-15, 20))!.Value));
            battle.Commit(overwatch ? new OverwatchOrder(90, 60) : new EndTurnOrder());
            while (battle.Active!.Id != 1) battle.Commit(new EndTurnOrder());
            WalkOut(battle, -5);
            return battle;
        }

        foreach (var overwatch in new[] { false, true })
        {
            var offer = Assert.Single(Watching(false, overwatch).Window!.Offers);
            Assert.Equal(overwatch ? ReactionKind.Overwatch : ReactionKind.Surprise, offer.Kind);
            Assert.Contains(offer.Options, o => o.Shot?.Chance >= 0.15);
            Assert.NotEqual(ReactionAction.Fire, offer.Suggested.Action);
        }

        Assert.Equal(ReactionAction.Fire, Assert.Single(Watching(true, true).Window!.Offers).Suggested.Action);
    }
}

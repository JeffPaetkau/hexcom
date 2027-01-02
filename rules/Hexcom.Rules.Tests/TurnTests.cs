using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Tests;

/// <summary>Our turn and then theirs.</summary>
public class TurnTests
{
    /// <summary>Three of ours in the west, two of theirs far in the east, and nobody sees anybody.</summary>
    private static Battle Pitch(int seed = 1)
        => new(Plans.Empty(60, new Wall("w", new(0, -50), new(0, 50), 3)), new[]
        {
            Rosters.Ours(new(-20, 0), name: "A"), Rosters.Ours(new(-20, 3), name: "B"), Rosters.Ours(new(-20, 6), name: "C"),
            Rosters.Theirs(new(40, 0), name: "Far"), Rosters.Theirs(new(20, 0), name: "Near"),
        }, seed);

    private static void Do(Battle battle, Order order) => Assert.True(battle.Commit(order) is { Allowed: true }, battle.Plan(order).Refusal);

    [Fact]
    public void In_our_turn_any_of_ours_may_be_given_orders_in_any_order_a_part_now_and_a_part_later()
    {
        var battle = Pitch();
        Assert.Equal((Side.Player, 1, 0), (battle.Turn, battle.Round, battle.Active!.Id));
        Assert.All(battle.Everyone.Where(s => s.Side == Side.Player), s => Assert.Equal(100, s.Ap));
        Do(battle, new MoveOrder(new Point(-18, 0).Hex()));
        var left = battle.Everyone[0].Ap;
        Assert.InRange(left, 1, 99);

        Assert.True(battle.Choose(2));
        Assert.Equal(2, battle.View(Side.Player).Active!.Id);
        Do(battle, new StanceOrder(Stance.Crouching));
        Assert.True(battle.Choose(0));
        Assert.Equal(left, battle.Active!.Ap);
        Do(battle, new MoveOrder(new Point(-20, 0).Hex()));
        Assert.Equal((100, 1), (battle.Everyone[1].Ap, battle.Round));

        Assert.False(battle.Choose(3));
        Assert.False(battle.View(Side.Hostile).Choose(3));
        Assert.Equal(0, battle.Active!.Id);
    }

    [Fact]
    public void The_turn_ends_for_all_of_ours_at_once_and_each_keeps_his_share()
    {
        var battle = Pitch();
        Do(battle, new MoveOrder(new Point(-18, 0).Hex()));
        var left = battle.Active!.Ap;
        Do(battle, new EndTurnOrder());
        Assert.Equal(Side.Hostile, battle.Turn);
        Assert.Equal(battle.Rules.Turns.Banked(left), battle.Everyone[0].Bank);
        Assert.Equal((70, 70), (battle.Everyone[1].Bank, battle.Everyone[2].Bank));
        Assert.False(battle.Choose(1));
        Assert.Null(battle.View(Side.Player).Active);
        Assert.False(battle.View(Side.Player).Plan(new EndTurnOrder()).Allowed);
    }

    [Fact]
    public void The_guards_act_one_after_another_the_fighting_first_and_then_it_is_ours_again()
    {
        var battle = Pitch();
        var order = new List<string>();
        Do(battle, new EndTurnOrder());
        while (battle.Turn == Side.Hostile)
        {
            order.Add(battle.Active!.Name);
            Do(battle, new EndTurnOrder());
        }

        // Who knows of nobody does not go first for being near one of ours: that would give him away, or us.
        Assert.Equal(battle.Everyone.Where(s => s.Side == Side.Hostile).Select(s => s.Name), order);
        Assert.Equal((Side.Player, 2), (battle.Turn, battle.Round));
        Assert.All(battle.Everyone.Where(s => s.Side == Side.Player), s => Assert.Equal((100, 0, false), (s.Ap, s.Bank, s.Acted)));

        var turns = battle.Log.Where(e => e is SideTurnBegan or SideTurnEnded).Select(e => e is SideTurnBegan b ? $"{b.Side} {b.Round}" : $"{((SideTurnEnded)e).Side} ends");
        Assert.Equal(new[] { "Player 1", "Player ends", "Hostile 1", "Hostile ends", "Player 2" }, turns);
        Assert.All(battle.Log.Where(e => e is SideTurnBegan or SideTurnEnded), e => Assert.Equal(Sides.Both, e.KnownTo));
        Assert.DoesNotContain(battle.View(Side.Player).EventsFrom(0), e => e is TurnBegan or TurnEnded);

        // One who is in the fight goes before one who is nearer.
        var fight = new Battle(Plans.Empty(60, new Wall("w", new(0, -50), new(0, 50), 3)), new[] { Rosters.Ours(new(-20, 0)), Rosters.Theirs(new(20, 0)), Rosters.Theirs(new(40, 0), alertness: Alertness.Combat) }, 1);
        Do(fight, new EndTurnOrder());
        Assert.Equal(2, fight.Active!.Id);
    }

    [Fact]
    public void Who_has_done_waits_and_may_still_be_told_something_else()
    {
        var battle = Pitch();
        Do(battle, new PassOrder());
        Assert.Equal(1, battle.Active!.Id);
        Do(battle, new OverwatchOrder(90, 60));
        Assert.Equal((2, 100), (battle.Active!.Id, battle.Everyone[0].Ap));
        Assert.NotNull(battle.Everyone[1].Held);
        Do(battle, new PassOrder());
        Assert.True(battle.AllThrough && battle.Turn == Side.Player);
        Assert.Equal("He is waiting already", battle.Plan(new PassOrder()).Refusal);

        // The one who watches goes somewhere after all, and watches no more.
        Assert.True(battle.Choose(1));
        Do(battle, new StanceOrder(Stance.Crouching));
        Assert.Null(battle.Everyone[1].Held);
        Assert.False(battle.AllThrough);
        Do(battle, new EndTurnOrder());
        Assert.Equal(0, battle.Everyone.Count(s => s.Held is not null));
    }

    [Fact]
    public void Whoever_watched_goes_on_with_it_in_the_next_turn_if_he_is_told_nothing_else()
    {
        var battle = Pitch();
        Do(battle, new OverwatchOrder(90, 60));
        Do(battle, new EndTurnOrder());
        while (battle.Turn == Side.Hostile) Do(battle, new EndTurnOrder());
        Assert.Null(battle.Everyone[0].Held);
        Assert.True(battle.Choose(1));
        Assert.NotNull(battle.Everyone[0].Watches);
        Do(battle, new EndTurnOrder());
        Assert.NotNull(battle.Everyone[0].Held);
        Assert.Null(battle.Everyone[1].Held);
        Assert.True(battle.Everyone[0].Bank < battle.Everyone[1].Bank);
    }

    [Fact]
    public void A_mind_that_ends_a_mans_turn_ends_it_for_him_alone()
    {
        var battle = Pitch();
        var asked = new List<int>();
        while (battle.Turn == Side.Player)
        {
            if (!battle.AllThrough) asked.Add(battle.Active!.Id);
            Do(battle, MatchRunner.Next(battle, new Idle()));
        }

        Assert.Equal(new[] { 0, 1, 2 }, asked);
    }

    private sealed class Idle : IMind
    {
        public Order Decide(SideView view, Soldier soldier) => new EndTurnOrder();
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;
using Xunit.Abstractions;

namespace Hexcom.Rules.Tests;

/// <summary>Somebody walked by hand and his own people: he goes round them, or they make room, and nobody is ever in another.</summary>
public class GetByTests
{
    private readonly ITestOutputHelper _out;

    public GetByTests(ITestOutputHelper output) => _out = output;

    /// <summary>A passage of a width from west to east. The walker is at its west end and his friends in the middle of it.</summary>
    private static Battle Passage(double width, params Point[] friends) => new(
        Plans.Empty(30, new Wall("n", new(-12, -width / 2), new(12, -width / 2), 3, Thickness: 0.02), new Wall("s", new(-12, width / 2), new(12, width / 2), 3, Thickness: 0.02)),
        friends.Select((f, i) => Rosters.Ours(f, 180, initiative: 20 - i, name: $"Friend {i}")).Prepend(Rosters.Ours(new(-3, 0), 90, initiative: 60)).Append(Rosters.Theirs(new(28, 28), 90)).ToList(), 1);

    private static Spot Feet(Battle battle, int who) => battle.Field.Stand(battle.Everyone[who].Where);

    /// <summary>He is walked toward a bearing by short pieces until he is so far along it, or until nothing more comes of it. The refusal, if it ended by one.</summary>
    private static string? Walk(Battle battle, double bearing, double metres, Gait gait = Gait.Walk)
    {
        var from = Feet(battle, battle.Active!.Id).Plan;
        var (x, z) = Bearing.Vector(bearing);
        for (var i = 0; i < 200; i++)
        {
            var at = Feet(battle, battle.Active.Id).Plan;
            if ((at.X - from.X) * x + (at.Z - from.Z) * z >= metres) return null;
            var plan = battle.Commit(new StrideOrder(bearing, 0.125, gait));
            while (battle.Phase == Phase.Reaction)
                foreach (var o in battle.Window!.Open.ToList()) battle.Answer(o.Reactor, o.Options.First(x => x.Action == ReactionAction.Hold));
            Apart(battle);
            if (!plan.Allowed) return plan.Refusal;
        }

        return "gets nowhere";
    }

    /// <summary>At every half tick of the last order nobody was in a wall or in another. And now all have room.</summary>
    private static void Apart(Battle battle)
    {
        var steps = battle.Log.OfType<Stepped>().Where(s => s.Free).ToList();
        if (steps.Count == 0) return;
        var walker = steps[^1].Soldier;
        var began = steps[^1].At;
        for (var i = steps.Count - 1; i >= 0 && steps[i].Squeezes is not null; i--) began = steps[i].At;
        var rules = RuleBook.Default.Moving;
        foreach (var step in steps.Where(s => s.At >= began))
            for (var t = 0; t <= 2 * step.Ticks; t++)
            {
                var part = step.Ticks == 0 ? 1 : t / 2.0 / step.Ticks;
                var at = step.FromSpot.Towards(step.ToSpot, part);
                Assert.True(battle.Field.Cramped(at) < 0.125, $"he is {battle.Field.Cramped(at):0.00} too near a wall at {at}");
                foreach (var friend in battle.Everyone.Where(f => f.InPlay && f.Side == Side.Player && f.Id != walker))
                {
                    var him = Where(friend, step.At + t / 2.0);
                    Assert.True(battle.Field.Cramped(him) < 0.125, $"{friend.Name} makes room into a wall at {him}");
                    var near = friend.Stance == Stance.Crouching && step.Stance == Stance.Standing ? rules.NearLow : rules.Near;
                    Assert.True(him.DistanceTo(at) >= near - 0.03, $"{him.DistanceTo(at):0.00} m from {friend.Name} at tick {step.At + t / 2.0 - began}");
                }
            }

        foreach (var friend in battle.Everyone.Where(f => f.InPlay && f.Side == Side.Player && f.Id != walker))
            Assert.True(Feet(battle, friend.Id).DistanceTo(Feet(battle, walker)) > 0.53, $"he is left standing in {friend.Name}");

        Spot Where(Soldier friend, double now)
        {
            if (battle.Log.OfType<MadeRoom>().LastOrDefault(m => m.Soldier == friend.Id && m.At <= now) is not { } made) return battle.Field.Stand(friend.Where);
            var since = now - made.At;
            var aside = made.There == 0 ? 0 : Math.Clamp(Math.Min(since / made.There, (made.Back - since) / (made.Back - made.Returns)), 0, 1);
            return made.Home.Towards(made.Aside, aside);
        }
    }

    [Theory]
    [InlineData(0.9, true)]
    [InlineData(1.0, true)]
    [InlineData(1.2, true)]
    [InlineData(1.4, true)]
    [InlineData(3.0, false)]
    [InlineData(8.0, false)]
    public void Down_a_passage_with_a_friend_in_the_middle_he_gets_by_either_way(double width, bool narrow)
    {
        foreach (var crouched in new[] { false, true })
        {
            var battle = Passage(width, new Point(0, 0));
            if (crouched) battle.Everyone[1].Stance = Stance.Crouching;
            var (friend, facing) = (battle.Everyone[1].Where, battle.Everyone[1].Facing);
            foreach (var bearing in new[] { 90.0, 270 })
            {
                var (points, walked) = (battle.Active!.Ap, battle.Active.Record.MetresMoved);
                Assert.Null(Walk(battle, bearing, bearing == 90 ? 5.5 : 5));
                var metres = battle.Active.Record.MetresMoved - walked;
                Assert.InRange(points - battle.Active.Ap, metres * 6.5 + (narrow ? 4 : 0) - 1, metres * 6.5 + (narrow ? 4 : 0) + 1);
                Assert.InRange(metres, 5, 6.5);
            }

            Assert.Equal((friend, facing), (battle.Everyone[1].Where, battle.Everyone[1].Facing));
            Assert.Equal(narrow ? 2 : 0, battle.Log.OfType<MadeRoom>().Count());
            Assert.All(battle.Log.OfType<MadeRoom>(), m => Assert.Equal(crouched ? Passing.LeaningOver : Passing.SideOn, m.Passing));
        }
    }

    [Fact]
    public void Past_one_who_stands_in_a_door_he_gets_and_that_one_steps_out_of_it()
    {
        foreach (var wide in new[] { 0.9, 1.0, 1.2, 1.4 })
        foreach (var bearing in new[] { 90.0, 270 })
        {
            var walls = new[] { new Wall("a", new(0, -12), new(0, -wide / 2), 3, Thickness: 0.2), new Wall("b", new(0, wide / 2), new(0, 12), 3, Thickness: 0.2) };
            var site = Plans.Empty(30, walls) with { Doors = new[] { new Door("d", new(0, -wide / 2), new(0, wide / 2), Open: true) } };
            var west = bearing == 90 ? -1 : 1;
            var battle = new Battle(site, new[] { Rosters.Ours(new(3 * west, 0), bearing, initiative: 40), Rosters.Ours(new(-1 * west, 0), 90, initiative: 60), Rosters.Theirs(new(28, 28), 90) }, 1);
            Assert.Equal(1, battle.Active!.Id);
            var way = Feet(battle, 1).Plan;
            battle.Commit(new StrideOrder(Bearing.Of(way, new Point(0, 0))!.Value, way.DistanceTo(new Point(0, 0))));
            Assert.InRange(Feet(battle, 1).Plan.DistanceTo(new Point(0, 0)), 0, 0.02);
            battle.Commit(new EndTurnOrder());
            Assert.Equal(0, battle.Active!.Id);
            var refused = Walk(battle, bearing, 5);
            Assert.True(refused is null, $"door {wide}, {bearing}: {refused} at {Feet(battle, 0)}");
            Assert.InRange(Feet(battle, 1).Plan.DistanceTo(new Point(0, 0)), 0, 0.02);
        }
    }

    [Fact]
    public void Two_in_a_row_make_room_one_after_the_other_and_each_has_his_price()
    {
        // In a wider one the second stands off the middle, and he walks past him with room to spare.
        var battle = Passage(1.0, new Point(0, 0), new Point(1, 0));
        var walked = battle.Active!.Record.MetresMoved;
        Assert.Null(Walk(battle, 90, 6));
        Assert.Equal(new[] { 1, 2 }, battle.Log.OfType<MadeRoom>().Select(m => m.Soldier).Order());
        Assert.InRange(100 - battle.Active.Ap, (battle.Active.Record.MetresMoved - walked) * 6.5 + 8 - 1, (battle.Active.Record.MetresMoved - walked) * 6.5 + 8 + 1);
    }

    [Fact]
    public void One_who_stands_by_the_wall_leaves_room_enough_and_need_not_move()
    {
        var battle = Passage(1.6, new Point(-1, 0));
        // The friend goes to the wall first, on his own turn.
        battle.Commit(new EndTurnOrder());
        Assert.Equal(1, battle.Active!.Id);
        for (var i = 0; i < 6; i++) battle.Commit(new StrideOrder(180, 0.125));
        battle.Commit(new EndTurnOrder());
        while (battle.Active!.Id != 0) battle.Commit(new EndTurnOrder());
        Assert.Null(Walk(battle, 90, 5));
        Assert.Empty(battle.Log.OfType<MadeRoom>());
    }

    [Fact]
    public void One_who_aims_goes_on_aiming_and_is_seen_where_he_stands()
    {
        var battle = new Battle(Plans.Empty(30, new Wall("n", new(-12, -0.6), new(12, -0.6), 3, Thickness: 0.02), new Wall("s", new(-12, 0.6), new(12, 0.6), 3, Thickness: 0.02)),
            new[] { Rosters.Ours(new(-3, 0), 90, initiative: 40), Rosters.Ours(new(0, 0), 90, initiative: 60), Rosters.Theirs(new(20, 0), 270, alertness: Alertness.Alert) }, 1);
        Assert.True(battle.Commit(new OverwatchOrder(90, 60)).Allowed);
        var (held, bank, where) = (battle.Everyone[1].Held, battle.Everyone[1].Bank, battle.Everyone[1].Where);
        Assert.NotNull(held);
        while (battle.Active!.Id != 0) battle.Commit(new EndTurnOrder());
        Walk(battle, 90, 4);
        Assert.Single(battle.Log.OfType<MadeRoom>());
        Assert.Equal((held, bank, where), (battle.Everyone[1].Held, battle.Everyone[1].Bank, battle.Everyone[1].Where));
        Assert.DoesNotContain(battle.Log.OfType<MadeRoom>(), m => m.KnownTo.Includes(Side.Hostile));
    }

    [Fact]
    public void Without_the_points_for_all_of_it_he_does_not_begin()
    {
        var battle = Passage(1.2, new Point(0, 0));
        Walk(battle, 90, 1.5);
        while (battle.Active!.Ap > 11)
        {
            battle.Commit(new StrideOrder(270, 0.125));
            battle.Commit(new StrideOrder(90, 0.125));
        }

        Assert.Equal("Not enough points to get by", Walk(battle, 90, 4));
        Assert.Empty(battle.Log.OfType<MadeRoom>());
        Assert.True(battle.Active!.Ap > 4);
    }

    [Fact]
    public void In_the_open_he_goes_round_in_a_curve_without_being_steered()
    {
        var battle = Passage(12, new Point(0, 0));
        Assert.Null(Walk(battle, 90, 6));
        var steps = battle.Log.OfType<Stepped>().ToList();
        Assert.Empty(battle.Log.OfType<MadeRoom>());
        for (var i = 2; i < steps.Count; i++)
        {
            // Never a sharp corner from one piece to the next, once he has begun to go round.
            var turn = Bearing.Apart(Bearing.Of(steps[i - 1].FromSpot.Plan, steps[i - 1].ToSpot.Plan)!.Value, Bearing.Of(steps[i].FromSpot.Plan, steps[i].ToSpot.Plan)!.Value);
            Assert.True(turn < 40, $"a turn of {turn:0} at {steps[i].FromSpot}");
        }

        Assert.InRange(battle.Active!.Record.MetresMoved, 6, 6.8);
    }

    [Fact]
    public void At_the_head_of_a_stair_somebody_can_be_passed_too()
    {
        var site = Plans.Empty(20) with
        {
            Decks = new[] { new Deck("deck", new(4, 0), 6, 3, 2) }, Climbs = new[] { new Climb("stair", new(0, 0), new(1.6, 0), Ladder: false) },
        };
        var field = new Field(site);
        var head = field.Nearest(new Point(1.6, 0))!.Value;
        var battle = new Battle(site, new[] { Rosters.Ours(new(-2, 0), 90, initiative: 40), Rosters.Ours(head.Point(), 90, initiative: 20), Rosters.Theirs(new(18, 18), 90) }, 1);
        Assert.Equal(head, battle.Everyone[1].Hex);
        var beyond = battle.Field.Nearest(new Point(4, 0))!.Value;
        var plan = battle.Commit(new MoveOrder(beyond, ByHand: true));
        Assert.True(plan.Allowed, plan.Refusal);
        Assert.Contains(plan.Move!.Steps, s => s.Squeezes == 1);
    }

    [Fact]
    public void Nowhere_on_the_outpost_is_one_of_ours_a_dead_end()
    {
        var site = Rosters.Station;
        var dice = new Random(7);
        var hexes = site.Buildings.SelectMany(b => Enumerable.Range(0, 60).Select(_ => new Point(b.Outline.Average(o => o.X) + dice.NextDouble() * 12 - 6, b.Outline.Average(o => o.Z) + dice.NextDouble() * 12 - 6))).ToList();
        int tried = 0;
        var stuck = new List<string>();
        var field = new Field(site);
        foreach (var door in site.Doors) field.SetOpening(door.Id, true);
        foreach (var p in hexes)
        {
            if (field.Nearest(p) is not { } friend) continue;
            var ways = Enumerable.Range(0, 6).Where(d => field.CanStand(friend.Neighbour(d)) && field.CanStand(friend.Neighbour((d + 3) % 6))
                && field.Open(field.Stand(friend.Neighbour(d)), field.Stand(friend), 0.25) && field.Open(field.Stand(friend), field.Stand(friend.Neighbour((d + 3) % 6)), 0.25)).ToList();
            if (ways.Count == 0) continue;
            var way = ways[dice.Next(ways.Count)];
            var battle = new Battle(site, new[] { Rosters.Ours(friend.Neighbour(way).Point(), initiative: 40), Rosters.Ours(friend.Point(), initiative: 20), Rosters.Theirs(site.Places.First(x => x.Kind == PlaceKind.Relief).At) }, 1);
            foreach (var door in site.Doors) if (!battle.Field.IsOpen(door.Id)) { battle.Field.SetOpening(door.Id, true); battle.FieldOf(Side.Player).SetOpening(door.Id, true); }
            if (battle.Everyone[0].Hex != friend.Neighbour(way) || battle.Everyone[1].Hex != friend || battle.Active!.Id != 0) continue;
            tried++;
            var bearing = Bearing.Of(Feet(battle, 0).Plan, field.Stand(friend.Neighbour((way + 3) % 6)).Plan)!.Value;
            if (Walk(battle, bearing, 1.3) is { } refused) stuck.Add($"{friend} toward {bearing:0}: {refused}");
        }

        _out.WriteLine($"{stuck.Count} of {tried} stuck\n" + string.Join("\n", stuck.Take(20)));
        Assert.True(tried > 100, $"only {tried} tried");
        Assert.True(stuck.Count <= tried * 0.02, $"{stuck.Count} of {tried} stuck\n" + string.Join("\n", stuck.Take(12)));
    }
}

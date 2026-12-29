using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Tests;

/// <summary>One of ours walked by hand: to any spot, at any angle, a piece at a time.</summary>
public class ByHandTests
{
    private static Battle Alone(params Wall[] walls)
        => new(Plans.Empty(30, walls), new[] { Rosters.Ours(new(0, 0), 0, initiative: 40), Rosters.Theirs(new(28, 28), 90) }, 1);

    private static Spot Feet(Battle battle, int who = 0) => battle.Field.Stand(battle.Everyone[who].Where);

    /// <summary>Walk so far in pieces of a length. What it cost.</summary>
    private static int Walk(Battle battle, double bearing, double metres, double piece, Gait gait = Gait.Walk)
    {
        var points = battle.Active!.Ap;
        for (var i = 0; i < Math.Round(metres / piece); i++)
        {
            var plan = battle.Commit(new StrideOrder(bearing, piece, gait));
            Assert.True(plan.Allowed, plan.Refusal);
        }

        return points - battle.Active.Ap;
    }

    [Fact]
    public void At_any_angle_he_pays_for_the_metres_he_goes_however_many_orders_it_takes()
    {
        foreach (var gait in new[] { Gait.Walk, Gait.Run })
        foreach (var bearing in new[] { 0.0, 17, 30, 95, 201.5 })
        {
            var costs = new[] { 1, 0.5, 0.25, 0.1 }.Select(piece =>
            {
                var battle = Alone();
                var from = Feet(battle).Plan;
                var cost = Walk(battle, bearing, 9, piece, gait);
                Assert.InRange(from.DistanceTo(Feet(battle).Plan), 8.99, 9.01);
                Assert.InRange(Bearing.Apart(Bearing.Of(from, Feet(battle).Plan)!.Value, bearing), 0, 0.1);
                return cost;
            }).ToList();
            Assert.All(costs, c => Assert.InRange(c, 9 * 5 * battleRate(gait) - 1, 9 * 5 * battleRate(gait) + 1));
        }

        static double battleRate(Gait gait) => RuleBook.Default.Moving.At(gait);
    }

    [Fact]
    public void Order_after_order_is_one_walk_which_a_halt_or_anything_else_ends()
    {
        var battle = Alone();
        Assert.Equal("He is not walking", battle.Plan(new HaltOrder()).Refusal);
        Walk(battle, 40, 2, 0.25);
        Assert.Empty(battle.Log.OfType<MoveEnded>());
        var steps = battle.Log.OfType<Stepped>().ToList();
        Assert.Equal(8, steps.Count);
        Assert.All(steps, s => Assert.True(s.Free));
        for (var i = 1; i < steps.Count; i++) Assert.Equal(steps[i - 1].ToSpot, steps[i].FromSpot);

        var points = battle.Active!.Ap;
        Assert.True(battle.Commit(new HaltOrder()).Allowed);
        Assert.Equal(points, battle.Active.Ap);
        Assert.Single(battle.Log.OfType<MoveEnded>());
        Walk(battle, 40, 0.5, 0.25);
        battle.Commit(new TurnOrder(100));
        Assert.Equal(2, battle.Log.OfType<MoveEnded>().Count());
    }

    [Fact]
    public void Along_a_wall_he_slides_and_pays_for_what_he_slides()
    {
        // A wall across his way, met at forty degrees off square.
        var battle = Alone(new Wall("w", new(-20, -2), new(20, -2), 3));
        var from = Feet(battle);
        var cost = Walk(battle, 40, 6, 0.25);
        var to = Feet(battle);
        Assert.InRange(to.Z, -1.65, -1.5);
        Assert.InRange(to.X - from.X, 3.5, 5);
        Assert.InRange(cost, 5 * 1.3 * 4, 5 * 1.3 * 5.2);
        Assert.Equal("Something is in the way", battle.Plan(new StrideOrder(0)).Refusal);
    }

    [Fact]
    public void Wherever_he_is_walked_on_the_outpost_nobody_is_in_a_wall_or_in_another()
    {
        var site = Rosters.Station;
        double pieces = 0, stopped = 0;
        for (var seed = 1; seed <= 6; seed++)
        {
            var dice = new Random(seed);
            var battle = new Battle(site, Rosters.Outpost(site).Where(e => e.Side == Side.Player || e.Name.StartsWith("post")).ToList(), seed);
            var bearing = 60.0;
            for (var n = 0; n < 1500 && battle.Phase != Phase.Over; n++)
            {
                if (battle.Phase == Phase.Reaction)
                {
                    foreach (var o in battle.Window!.Open.ToList()) battle.Answer(o.Reactor, o.Options.First(x => x.Action == ReactionAction.Hold));
                    continue;
                }

                var me = battle.Active!;
                if (me.Side == Side.Hostile || me.Ap < 5)
                {
                    battle.Commit(new EndTurnOrder());
                    continue;
                }

                // Doors in the way are opened, as his player would.
                var plan = battle.Commit(new StrideOrder(bearing, dice.Next(3) == 0 ? 0.25 : 1, dice.Next(4) == 0 ? Gait.Run : Gait.Walk));
                if (plan.Refusal == "The door is shut" && site.Doors.FirstOrDefault(d => battle.Plan(new DoorOrder(d.Id)).Allowed && !battle.Field.IsOpen(d.Id)) is { } door) battle.Commit(new DoorOrder(door.Id));
                else if (!plan.Allowed || plan.Move!.Stops is not null || dice.Next(12) == 0) bearing = dice.NextDouble() * 360;
                pieces++;
                if (!plan.Allowed) stopped++;

                var feet = Feet(battle, me.Id);
                // By a tenth he may come nearer where a wall on a slope goes over from low to high beside him.
                Assert.True(battle.Field.Cramped(feet) < 0.11, $"{seed}: {me.Name} {battle.Field.Cramped(feet):0.00} too near at {me.Where}");
                Assert.True(battle.Field.CanStand(me.Hex) && battle.Field.Open(feet, battle.Field.Stand(me.Hex), 0), $"{seed}: {me.Where} counts as in a hex he is not in");
                foreach (var other in battle.Everyone.Where(o => o != me && o.InPlay))
                {
                    Assert.True(Feet(battle, other.Id).DistanceTo(feet) > 0.45, $"{seed}: {me.Name} in {other.Name} at {me.Where}");
                    Assert.NotEqual(other.Hex, me.Hex);
                }
            }
        }

        Assert.InRange(stopped / pieces, 0, 0.4);
    }

    [Theory]
    [InlineData(Gait.Walk)]
    [InlineData(Gait.Crouched)]
    public void He_is_noticed_as_often_in_small_pieces_as_in_metres_and_as_from_hex_to_hex(Gait gait)
    {
        // Past a guard at all distances, for a turn: how sure the man gets of him.
        var sure = new Dictionary<string, List<double>> { ["hexes"] = new(), ["1"] = new(), ["0.25"] = new(), ["0.125"] = new() };
        for (var seed = 1; seed <= 60; seed++)
        foreach (var how in sure.Keys)
        {
            var away = 6 + seed % 20;
            var battle = new Battle(Plans.Empty(40), new[] { Rosters.Ours(new(0, 0), 0, initiative: 40), Rosters.Theirs(new(-away, -3 + seed % 5), 90 + seed % 7 * 20) }, seed);
            for (var metre = 0; metre < 7 && battle.Phase == Phase.Order && battle.Active!.Side == Side.Player; metre++)
                if (how == "hexes") battle.Commit(new MoveOrder(battle.Active.Hex.Neighbour(4), gait));
                else
                    for (var piece = 0; piece < (how == "1" ? 1 : how == "0.25" ? 4 : 8) && battle.Phase == Phase.Order; piece++) battle.Commit(new StrideOrder(0, how == "1" ? 1 : how == "0.25" ? 0.25 : 0.125, gait));
            if (battle.Phase == Phase.Order) battle.Commit(new HaltOrder());
            sure[how].Add(battle.ContactsOf(battle.Everyone[1]).Where(c => c.Subject == 0).Select(c => c.Certainty).FirstOrDefault());
        }

        double Mean(string how) => sure[how].Average();
        double Known(string how) => sure[how].Count(s => s >= RuleBook.Default.Noticing.Alerted);
        var told = string.Join("; ", sure.Keys.Select(k => $"{k}: {Mean(k):0.0} sure, {Known(k)} of {sure[k].Count} know of him"));
        Assert.True(Mean("hexes") > 5, told);
        foreach (var how in new[] { "1", "0.25", "0.125" })
        {
            Assert.True(Math.Abs(Mean(how) - Mean("hexes")) < 0.05 * Mean("hexes") + 0.5, told);
            Assert.True(Math.Abs(Known(how) - Known("hexes")) <= 2, told);
        }
    }

    [Fact]
    public void From_a_spot_of_his_own_he_goes_on_by_hexes_and_ends_in_the_middle_of_one()
    {
        var battle = Alone();
        Walk(battle, 25, 1.4, 0.2);
        var from = Feet(battle);
        var to = battle.Active!.Hex.Neighbour(1).Neighbour(1).Neighbour(1);
        var plan = battle.Commit(new MoveOrder(to));
        Assert.True(plan.Allowed, plan.Refusal);
        Assert.Equal(from, battle.Log.OfType<Stepped>().Last(s => !s.Free && s.FromSpot == from).FromSpot);
        Assert.Null(battle.Everyone[0].Free);
        Assert.Equal(battle.Field.Stand(to), Feet(battle));

        // And back into the middle of his own.
        battle.Commit(new StrideOrder(200, 0.25));
        Assert.True(battle.Commit(new MoveOrder(to)).Allowed);
        Assert.Equal(battle.Field.Stand(to), Feet(battle));
    }

    [Fact]
    public void Somebody_nobody_had_seen_stops_him_and_he_has_back_what_he_did_not_spend()
    {
        // Right behind him, and he walks backwards into the man.
        var battle = new Battle(Plans.Empty(20), new[] { Rosters.Ours(new(0, 0), 0, initiative: 40), Rosters.Theirs(new(0, 1), 180) }, 1, Rosters.FeetOnly);
        var points = battle.Active!.Ap;
        var from = Feet(battle);
        var plan = battle.Commit(new StrideOrder(180, 1, KeepFacing: true));
        Assert.Null(plan.Move!.Stops);
        Assert.InRange(Feet(battle).DistanceTo(Feet(battle, 1)), 0.49, 0.8);
        Assert.InRange(points - battle.Everyone[0].Ap, from.DistanceTo(Feet(battle)) * 6.5 - 1, from.DistanceTo(Feet(battle)) * 6.5 + 1);
        Assert.Contains(battle.Log.OfType<ContactChanged>(), c => c.Contact is { Observer: 0, Rung: >= Rung.Alerted });
    }

    [Fact]
    public void Through_an_open_door_he_walks_by_hand_and_nobody_can_shut_it_on_him()
    {
        var wall = new[] { new Wall("l", new(-10, -2), new(-0.5, -2), 3), new Wall("r", new(0.5, -2), new(10, -2), 3) };
        var site = Plans.Empty(20, wall) with { Doors = new[] { new Door("d", new(-0.5, -2), new(0.5, -2)) } };
        var battle = new Battle(site, new[] { Rosters.Ours(new(0, 0), 0, initiative: 40), Rosters.Theirs(new(18, 18), 90) }, 1);
        var plan = battle.Commit(new StrideOrder(0, 1));
        for (var i = 0; i < 3 && plan.Allowed; i++) plan = battle.Commit(new StrideOrder(0, 1));
        Assert.Equal("The door is shut", plan.Refusal);
        Assert.True(battle.Commit(new DoorOrder("d")).Allowed);

        while (Feet(battle).Z > -1.95) Assert.True(battle.Commit(new StrideOrder(Bearing.Of(Feet(battle).Plan, new Point(0, -3))!.Value)).Allowed);
        Assert.Equal("Somebody stands in the doorway", battle.Plan(new DoorOrder("d")).Refusal);
        Assert.True(battle.Commit(new StrideOrder(0, 1)).Allowed);
        Assert.InRange(Feet(battle).Z, -3.2, -2.7);
        Assert.True(battle.Plan(new DoorOrder("d")).Allowed);
    }

    [Fact]
    public void At_a_corner_every_piece_shows_him_a_little_more_and_a_little_more_of_him()
    {
        var battle = new Battle(Plans.Empty(20, new Wall("w", new(-10, -2), new(0, -2), 3)), new[] { Rosters.Ours(new(-2, -1), 0, initiative: 40), Rosters.Theirs(new(-4, -12), 90) }, 1);
        var shown = new List<double>();
        for (var i = 0; i < 16; i++)
        {
            battle.Commit(new StrideOrder(90, 0.25, KeepFacing: true));
            shown.Add(battle.Field.Exposure(battle.Everyone[1].Where, Stance.Standing, battle.Everyone[0].Where, Stance.Standing));
        }

        Assert.Equal(0, shown[0]);
        Assert.True(shown[^1] > 0.9);
        Assert.Contains(shown, s => s is > 0.05 and < 0.9);
        for (var i = 1; i < shown.Count; i++) Assert.True(shown[i] >= shown[i - 1] - 1e-6);
    }

    /// <summary>An order, and nobody does anything about it.</summary>
    private static void Do(Battle battle, Order order)
    {
        Assert.True(battle.Commit(order).Allowed);
        while (battle.Phase == Phase.Reaction)
            foreach (var o in battle.Window!.Open.ToList()) battle.Answer(o.Reactor, o.Options.First(x => x.Action == ReactionAction.Hold));
    }

    [Fact]
    public void Their_ways_lead_round_him_wherever_he_stands()
    {
        for (var seed = 0; seed < 20; seed++)
        {
            var battle = new Battle(Plans.Empty(20), new[] { Rosters.Ours(new(0, 0), 0, initiative: 40), Rosters.Theirs(new(6, 0), 270, alertness: Alertness.Alert, initiative: 30) }, seed);
            for (var i = 0; i < 2; i++) Do(battle, new StrideOrder(seed * 18));
            Do(battle, new EndTurnOrder());
            var him = battle.Active!;
            Assert.Equal(Side.Hostile, him.Side);
            Do(battle, new MoveOrder(new Point(-6, 0).Hex(), Gait.Run));
            var steps = battle.Log.OfType<Stepped>().Where(s => s.Soldier == him.Id).ToList();
            Assert.True(steps.Count > 5);
            Assert.All(steps, s => Assert.True(Sites.Plan.DistanceTo(s.FromSpot.Plan, s.ToSpot.Plan, Feet(battle).Plan) > 0.5));
        }
    }

    [Fact]
    public void He_walks_one_way_and_looks_another_and_only_turning_faster_than_he_walks_costs_him()
    {
        // Forward and aside, while he is turned a little with every piece.
        var battle = Alone();
        var plain = Alone();
        for (var i = 0; i < 24; i++)
        {
            Assert.True(battle.Commit(new StrideOrder(45, 0.125, Facing: i * 15)).Allowed);
            Assert.Equal(i * 15, battle.Everyone[0].Facing, 6);
        }

        Walk(plain, 45, 3, 0.125);
        Assert.Equal(plain.Active!.Ap, battle.Active!.Ap);
        Assert.Equal("He cannot run backwards", battle.Plan(new StrideOrder(45, 0.25, Gait.Run, Facing: 200)).Refusal);

        // Looking all round on the spot by steps of a hand's breadth is no way to turn for nothing: half round once, and then it has its price.
        var spun = Alone();
        for (var i = 1; i <= 12; i++) Assert.True(spun.Commit(new StrideOrder(0, 0.01, Facing: i * 90)).Allowed);
        var turn = Alone();
        var one = turn.Plan(new TurnOrder(180)).Cost;
        Assert.InRange(100 - spun.Active!.Ap, one * 5 - 5, one * 5 + 2);
    }

    [Fact]
    public void About_a_whole_walk_by_hand_each_of_them_is_asked_once_as_about_one_long_way()
    {
        var clicked = AskedAbout("whole");
        // Each at most once about each of the two ways, and somebody about both: a halt, however short, ends the walk, and nothing is won by it.
        Assert.All(clicked, part => Assert.Equal(part.Distinct(), part));
        Assert.NotEmpty(clicked[0].Intersect(clicked[1]));
        Assert.Equal(2, clicked.SelectMany(p => p).Distinct().Count());
        foreach (var how in new[] { "hexes", "strides", "both" }) Assert.Equal(clicked, AskedAbout(how));
    }

    /// <summary>Who is asked about each of two walks of six metres, one straight after the other.</summary>
    private static List<List<int>> AskedAbout(string how)
    {
        // Two hold the lane he crosses; a wall keeps the second from seeing him until he has gone some way.
        var battle = new Battle(Plans.Empty(40, new Wall("w", new(8, -16), new(8, 1), 3)), new[]
        {
            Rosters.Ours(new(0, 6), 0, initiative: 1), Rosters.Theirs(new(20, 2), 270, alertness: Alertness.Combat, initiative: 30), Rosters.Theirs(new(-20, -5), 90, alertness: Alertness.Combat, initiative: 25),
        }, 2);
        for (var i = 0; i < 2; i++) Assert.True(battle.Commit(new OverwatchOrder(battle.Active!.Id == 1 ? 270 : 90, 60)).Allowed);
        Assert.Equal(0, battle.Active!.Id);
        var parts = new List<List<int>>();
        for (var part = 1; part <= 2; part++)
        {
            parts.Add(new());
            Go(6);
            if (how != "whole") Commit(new HaltOrder());
        }

        return parts;

        void Go(int metres)
        {
            if (how == "whole") Commit(new MoveOrder(To(metres)));
            else
                for (var i = 0; i < metres; i++)
                    if (how == "hexes" || how == "both" && i == 2) Commit(new MoveOrder(To(1), ByHand: true));
                    else
                        for (var k = 0; k < 4; k++) Commit(new StrideOrder(0));
        }

        Hex To(int metres)
        {
            var hex = battle.Active!.Hex;
            for (var i = 0; i < metres; i++) hex = Enumerable.Range(0, 6).Select(hex.Neighbour).MinBy(h => h.Point().Z + Math.Abs(h.Point().X) * 0.01);
            return hex;
        }

        void Commit(Order order)
        {
            var plan = battle.Commit(order);
            Assert.True(plan.Allowed, $"{order}: {plan.Refusal}");
            while (battle.Phase == Phase.Reaction)
                foreach (var o in battle.Window!.Open.ToList())
                {
                    parts[^1].Add(o.Reactor);
                    battle.Answer(o.Reactor, o.Options.First(x => x.Action == ReactionAction.Hold));
                }
        }
    }

    /// <summary>Somebody crosses a gap between two walls, two metres behind each, before a guard who holds it and always takes the best shot he is offered.</summary>
    private static Battle Gap(int metres, int seed) => new(
        Plans.Empty(40, new Wall("a", new(3, 0.4), new(3, 20), 3), new Wall("b", new(3, -metres - 0.4), new(3, -20), 3)),
        new[] { Rosters.Ours(new(0, 2), 0, initiative: 1), Rosters.Theirs(new(20, -metres / 2.0), 270, alertness: Alertness.Combat, initiative: 30) }, seed);

    /// <summary>He goes so far, clicked or by hand, and halts. What was fired at him, at what chance, and what hit him.</summary>
    private static (int Shots, double Chance, int Hits) Cross(int gap, double metres, string how, int seeds, Order? instead = null)
    {
        int shots = 0, hits = 0;
        double chance = 0;
        for (var seed = 1; seed <= seeds; seed++)
        {
            var battle = Gap(gap, seed);
            battle.Commit(new OverwatchOrder(270, 60));
            Assert.Equal(0, battle.Active!.Id);
            var north = Enumerable.Range(0, 6).MinBy(d => battle.Active.Hex.Neighbour(d).Point().Z);
            Hex To(int steps) => Enumerable.Range(0, steps).Aggregate(battle.Active!.Hex, (h, _) => h.Neighbour(north));
            if (how == "whole") Do(new MoveOrder(To((int)metres)));
            else if (how == "hexes")
                for (var i = 0; i < (int)metres; i++) Do(new MoveOrder(To(1), ByHand: true));
            else
                for (var i = 0; i < metres * 4; i++) Do(new StrideOrder(0));
            if (how != "whole") Do(instead ?? new HaltOrder());
            shots += battle.Log.OfType<ShotFired>().Count();
            hits += battle.Log.OfType<Hurt>().Count(h => h.KnownTo.Includes(Side.Player));

            void Do(Order order)
            {
                if (battle.Phase != Phase.Order || battle.Active!.Id != 0) return;
                Assert.True(battle.Commit(order).Allowed);
                while (battle.Phase == Phase.Reaction)
                    foreach (var o in battle.Window!.Open.ToList())
                    {
                        var best = o.Options.Where(x => x.Shot is not null).MaxBy(x => x.Shot!.ExpectedDamage);
                        chance += best?.Shot!.Chance ?? 0;
                        battle.Answer(o.Reactor, best ?? o.Options.First(x => x.Action == ReactionAction.Hold));
                    }
            }
        }

        return (shots, shots == 0 ? 0 : chance / shots, hits);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(8)]
    public void A_dash_across_a_guarded_gap_is_as_dangerous_by_hand_as_clicked(int gap)
    {
        const int seeds = 60;
        var clicked = Cross(gap, gap + 4, "whole", seeds);
        foreach (var how in new[] { "hexes", "strides" })
        {
            var walked = Cross(gap, gap + 4, how, seeds);
            Assert.Equal(clicked.Shots, walked.Shots);
            Assert.Equal(clicked.Chance, walked.Chance, 0.1);
            Assert.InRange(walked.Hits, clicked.Hits - 0.1 * seeds, clicked.Hits + 0.1 * seeds);
        }

        if (gap == 2) Assert.Equal(0, clicked.Shots);
    }

    [Fact]
    public void Halting_in_the_gap_is_what_being_sent_there_is_neither_a_way_out_of_a_shot_nor_worse()
    {
        const int seeds = 60;
        foreach (var metres in new[] { 3, 4, 5 })
        {
            // Of a gap of four metres he is always as good as gone: only as he halts is there a good shot at him, and it is taken.
            var clicked = Cross(4, metres, "whole", seeds);
            foreach (var instead in new Order[] { new HaltOrder(), new TurnOrder(180), new EndTurnOrder() })
            {
                var walked = Cross(4, metres, "strides", seeds, instead);
                Assert.Equal(seeds, walked.Shots);
                Assert.InRange(walked.Hits, 0.4 * seeds, clicked.Hits + 0.1 * seeds);
            }
        }
    }

    [Fact]
    public void A_shot_begun_in_one_piece_lands_in_a_later_one_where_he_is_by_then()
    {
        var battle = Gap(8, 1);
        battle.Commit(new OverwatchOrder(270, 60));
        ShotFired? fired = null;
        int began = -1, landed = -1;
        for (var piece = 0; piece < 48 && fired is null; piece++)
        {
            battle.Commit(new StrideOrder(0));
            while (battle.Phase == Phase.Reaction)
            {
                (began, var o) = (piece, battle.Window!.Open.First());
                battle.Answer(o.Reactor, o.Options.Where(x => x.Shot is not null).MaxBy(x => x.Shot!.ExpectedDamage)!);
            }

            if (battle.Log.OfType<ShotFired>().FirstOrDefault() is { } shot) (fired, landed) = (shot, piece);
        }

        Assert.True(landed > began + 4, $"began {began}, landed {landed}");
        var before = battle.Log.OfType<Stepped>().Last(s => s.At + s.Ticks <= fired!.At);
        Assert.True(before.FromSpot.DistanceTo(battle.Log.OfType<Stepped>().First().FromSpot) > 1);
    }

    [Fact]
    public void A_guard_who_let_a_poor_shot_go_is_asked_once_more_when_it_is_twice_as_good()
    {
        // Behind something that leaves only his head to be seen he goes along before a guard who always holds his fire, and then out from behind it.
        List<double> Offered(double twice)
        {
            var rules = RuleBook.Default with { Reactions = new ReactionRules { SecondThought = twice } };
            var battle = new Battle(Plans.Empty(60, new Wall("low", new(-40, 0), new(3, 0), 1.5)),
                new[] { Rosters.Ours(new(0, 1), 0, initiative: 1), Rosters.Theirs(new(0, -30), 180, alertness: Alertness.Combat, initiative: 40) }, 3, rules);
            battle.Commit(new OverwatchOrder(180, 60));
            Assert.Equal(0, battle.Active!.Id);
            var chances = new List<double>();
            foreach (var bearing in new[] { 270.0, 90 })
                for (var i = 0; i < (bearing > 180 ? 8 : 32); i++)
                {
                    battle.Commit(new StrideOrder(bearing, 0.25));
                    while (battle.Phase == Phase.Reaction)
                    {
                        var o = battle.Window!.Open.First();
                        chances.Add(o.Options.Max(x => x.Shot?.Chance ?? 0));
                        battle.Answer(o.Reactor, o.Options.First(x => x.Action == ReactionAction.Hold));
                    }
                }

            return chances;
        }

        Assert.Single(Offered(0));
        var chances = Offered(2);
        Assert.True(chances.Count == 2, string.Join(" ", chances));
        Assert.True(chances[1] >= chances[0] * 2, string.Join(" ", chances));
    }
}

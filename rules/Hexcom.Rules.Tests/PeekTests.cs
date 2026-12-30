using System;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Tests;

/// <summary>Leaning out by order: what he sees by it, what shows of him, what it costs and what ends it.</summary>
public class PeekTests
{
    /// <summary>He stands close behind a wall that ends a little to his right, looking along it to the north; the other is beyond, where only a look past the corner finds him.</summary>
    private static Battle Corner(double facing = 0, Alertness theirs = Alertness.Relaxed, double theyFace = 0)
        => new(Plans.Empty(30, new Wall("w", new(-12, -0.6), new(0.45, -0.6), 3)),
            new[] { Rosters.Ours(new(0, 0), facing, initiative: 40), Rosters.Theirs(new(-2, -12), theyFace, alertness: theirs) }, 1);

    private static double Seen(Battle battle, int by, int whom)
        => battle.Field.Exposure(battle.Everyone[by].Where, battle.Everyone[by].Stance, battle.Everyone[whom].Where, battle.Everyone[whom].Stance);

    /// <summary>He takes his time over it, and nobody does anything about it.</summary>
    private static void LooksAbout(Battle battle)
    {
        for (var i = 0; i < 8; i++)
        {
            battle.Commit(new TurnOrder(i % 2 == 0 ? 325 : 15));
            while (battle.Phase == Phase.Reaction)
                foreach (var o in battle.Window!.Open.ToList()) battle.Answer(o.Reactor, o.Options.First(x => x.Action == ReactionAction.Hold));
        }
    }

    [Fact]
    public void Leaning_out_past_a_corner_he_sees_who_is_behind_it_and_shows_no_more_than_his_head()
    {
        var battle = Corner();
        Assert.Equal(0, Seen(battle, 0, 1));
        Assert.Equal(0, Seen(battle, 1, 0));
        var plan = battle.Commit(new LeanOrder(Hand.Right));
        Assert.True(plan.Allowed, plan.Refusal);
        Assert.Equal(3, plan.Cost);
        Assert.Equal(plan.Peek!.Eyes, battle.Everyone[0].Lean);
        Assert.InRange(battle.Everyone[0].Lean!.Value.Y, 1.6, 1.7);
        Assert.True(Seen(battle, 0, 1) > 0.9);
        Assert.Equal(Leaning.Shows, Seen(battle, 1, 0), 3);
        Assert.Equal(battle.Field.Stand(battle.Everyone[0].Hex), battle.Field.Stand(battle.Everyone[0].Where));

        Assert.Equal(0, battle.Commit(new LeanOrder(Hand.Right, 0)).Cost);
        Assert.Null(battle.Everyone[0].Lean);
        Assert.Equal(0, Seen(battle, 0, 1));
        Assert.Equal(0, Seen(battle, 1, 0));
    }

    [Fact]
    public void What_he_sees_leaning_does_not_hang_on_the_way_he_looked_as_he_leaned_out()
    {
        // Out to the right as he looks north, and then he turns his eyes about.
        var battle = Corner();
        battle.Commit(new LeanOrder(Hand.Right));
        LooksAbout(battle);
        Assert.NotNull(battle.Everyone[0].Lean);
        Assert.Contains(battle.View(Side.Player).ContactsOf(0), c => c.Subject == 1 && c.InView);
    }

    [Fact]
    public void It_costs_each_time_he_goes_out_and_nothing_to_stay_to_go_further_or_to_go_back()
    {
        var battle = Corner();
        int Cost(Order order)
        {
            var before = battle.Active!.Ap;
            var plan = battle.Commit(order);
            Assert.True(plan.Allowed, plan.Refusal);
            Assert.Equal(before - plan.Cost, battle.Active!.Ap);
            return plan.Cost;
        }

        Assert.Equal("He is not leaning", battle.Plan(new LeanOrder(Hand.Right, 0)).Refusal);
        Assert.Equal(3, Cost(new LeanOrder(Hand.Right, 0.25)));
        var quarter = battle.Everyone[0].Lean!.Value;
        Assert.Equal("He is there already", battle.Plan(new LeanOrder(Hand.Right, 0.3)).Refusal);
        Assert.Equal(0, Cost(new LeanOrder(Hand.Right, 1)));
        var feet = Body.Eye(battle.Field.Stand(battle.Everyone[0].Hex), Stance.Standing);
        Assert.Equal(4, feet.DistanceTo(battle.Everyone[0].Lean!.Value) / feet.DistanceTo(quarter), 2);
        Assert.Equal(0, Cost(new LeanOrder(Hand.Right, 0)));
        Assert.Equal(3, Cost(new LeanOrder(Hand.Right)));
        Assert.Equal(3, Cost(new LeanOrder(Hand.Left)));
    }

    [Fact]
    public void Walking_crouching_and_the_end_of_his_turn_take_him_back_first()
    {
        foreach (var order in new Order[] { new StrideOrder(180), new MoveOrder(new Point(0, 3).Hex()), new StanceOrder(Stance.Crouching), new EndTurnOrder(), new OverwatchOrder(180, 60) })
        {
            var battle = Corner();
            battle.Commit(new LeanOrder(Hand.Right));
            Assert.True(battle.Commit(order).Allowed);
            Assert.Null(battle.Everyone[0].Lean);
            var back = battle.Log.OfType<Leaned>().Single(l => l.Eyes is null);
            Assert.All(battle.Log.Where(e => e is Stepped or StanceChanged or TurnEnded), e => Assert.True(e.Index > back.Index));
        }
    }

    [Fact]
    public void Without_a_corner_he_leans_a_little_aside_as_far_as_there_is_room()
    {
        var open = new Battle(Plans.Empty(20), new[] { Rosters.Ours(new(0, 0), 0, initiative: 40), Rosters.Theirs(new(15, 15), 90) }, 1);
        open.Commit(new LeanOrder(Hand.Left));
        Assert.Equal(-0.3, open.Everyone[0].Lean!.Value.X, 3);
        Assert.Equal(0, open.Everyone[0].Lean!.Value.Z, 3);

        // A long wall close by his left shoulder.
        var close = new Battle(Plans.Empty(20, new Wall("w", new(-0.36, -9), new(-0.36, 9), 3, Thickness: 0.1)), new[] { Rosters.Ours(new(0, 0), 0, initiative: 40), Rosters.Theirs(new(15, 15), 90) }, 1);
        close.Commit(new LeanOrder(Hand.Left));
        Assert.InRange(close.Everyone[0].Lean!.Value.X, -0.25, -0.05);
    }

    [Fact]
    public void Leaning_out_he_can_be_noticed_and_be_shot_at_and_he_can_shoot()
    {
        double sure = 0;
        for (var seed = 1; seed <= 10; seed++)
        {
            var battle = Corner(theirs: Alertness.Alert, theyFace: 170);
            var before = battle.ContactsOf(battle.Everyone[1]).Sum(c => c.Certainty);
            battle.Commit(new LeanOrder(Hand.Right));
            LooksAbout(battle);
            sure += battle.ContactsOf(battle.Everyone[1]).Sum(c => c.Certainty) - before;
        }

        Assert.True(sure > 0);
        var him = Corner(facing: 0);
        him.Commit(new LeanOrder(Hand.Right));
        LooksAbout(him);
        var shot = him.Plan(new FireOrder(1, him.Everyone[0].Weapon.Modes[0].Name));
        Assert.True(shot.Allowed, shot.Refusal);
        him.Commit(new FireOrder(1, him.Everyone[0].Weapon.Modes[0].Name));
        Assert.NotNull(him.Everyone[0].Lean);
        Assert.All(him.Log.OfType<ShotFired>().Where(s => s.Shooter == 0), s => Assert.True(s.Leaning));
    }

    // ---- through a door ----

    /// <summary>He stands before a shut door in the south wall of a room and looks north at it; whoever is given is in there, or anywhere.</summary>
    private static Battle Room(Door? door = null, params RosterEntry[] others)
    {
        var walls = new[]
        {
            new Wall("s1", new(-10, -0.7), new(-0.7, -0.7), 3), new Wall("s2", new(0.7, -0.7), new(10, -0.7), 3), new Wall("n", new(-10, -14), new(10, -14), 3),
            new Wall("w", new(-10, -14), new(-10, -0.7), 3), new Wall("e", new(10, -14), new(10, -0.7), 3),
        };
        var site = Plans.Empty(30, walls) with
        {
            Doors = new[] { door ?? new Door("d", new(-0.7, -0.7), new(0.7, -0.7), Building: "b") },
            Buildings = new[] { new Building("b", "Hut", new Point[] { new(-10, -14), new(10, -14), new(10, -0.7), new(-10, -0.7) }, 3) },
        };
        return new(site, new[] { Rosters.Ours(new(0, 0), 0, initiative: 40) }.Concat(others.Length > 0 ? others : new[] { Rosters.Theirs(new(0, -7), 0) }).ToArray(), 1);
    }

    private static readonly DoorOrder Crack = new("d", DoorState.Crack);

    private static OrderPlan Do(Battle battle, Order order)
    {
        var plan = battle.Commit(order);
        Assert.True(plan.Allowed, plan.Refusal);
        while (battle.Phase == Phase.Reaction)
            foreach (var o in battle.Window!.Open.ToList()) battle.Answer(o.Reactor, o.Options.First(x => x.Action == ReactionAction.Hold));
        return plan;
    }

    [Fact]
    public void Through_a_crack_he_sees_a_narrow_slice_of_the_room_and_moves_it_with_his_head()
    {
        // One straight in, and one as deep but well to the left.
        var battle = Room(null, Rosters.Theirs(new(0, -7), 0), Rosters.Theirs(new(-5.2, -5), 0, name: "Left"));
        Assert.Equal((0, 0), (Seen(battle, 0, 1), Seen(battle, 0, 2)));
        var before = battle.Plan(Crack);
        Assert.Equal((6, 3, "d", true), (before.Cost, before.Heard, before.Peek!.DoorId, before.Peek.Round));
        Assert.False(battle.Field.IsCracked("d"));

        Do(battle, Crack);
        Assert.Equal(DoorState.Crack, battle.Field.StateOf("d"));
        Assert.False(battle.Field.IsOpen("d"));
        Assert.True(Seen(battle, 0, 1) > 0.9);
        Assert.Equal(0, Seen(battle, 0, 2));
        Assert.Equal(Leaning.Shows, Seen(battle, 1, 0), 3);
        Assert.Equal(0, Seen(battle, 2, 0));
        Assert.Contains(battle.View(Side.Player).ContactsOf(0), c => c.Subject == 1 && c.InView);
        Assert.Equal("He is looking through it already", battle.Plan(Crack).Refusal);

        // With his head to the right of the gap he looks to the left.
        Assert.Equal(0, Do(battle, new LeanOrder(Hand.Right)).Cost);
        Assert.Equal(0, Seen(battle, 0, 1));
        Assert.True(Seen(battle, 0, 2) > 0.5, $"{Seen(battle, 0, 2)}");
        Assert.Equal(0, Do(battle, Crack).Cost);
        Assert.True(Seen(battle, 0, 1) > 0.9);
    }

    [Fact]
    public void A_crack_stays_as_he_leaves_it_and_looking_again_costs_no_more_than_a_lean()
    {
        var battle = Room();
        Do(battle, Crack);
        Do(battle, new LeanOrder(Hand.Right, 0));
        Assert.Null(battle.Everyone[0].Lean);

        // As he still stands before it, a strip of him shows in there.
        Assert.InRange(Seen(battle, 1, 0), 0.05, 0.35);
        var again = battle.Plan(Crack);
        Assert.Equal((3, 0), (again.Cost, again.Heard));

        // Nobody gets through it, and he goes away.
        Do(battle, new StrideOrder(0));
        Assert.True(battle.Everyone[0].Where.Plan.Z > -0.7);
        Do(battle, new MoveOrder(new Point(3.46, 3).Hex()));
        Assert.True(battle.Field.IsCracked("d"));
        Assert.Equal(0, Seen(battle, 0, 1));
    }

    [Fact]
    public void From_a_crack_he_shuts_it_quietly_or_opens_it_for_the_rest_of_the_price()
    {
        var battle = Room();
        Do(battle, Crack);
        var shut = battle.Plan(new DoorOrder("d", DoorState.Shut));
        Assert.Equal((2, 3), (shut.Cost, shut.Heard));
        var open = battle.Plan(new DoorOrder("d"));
        Assert.Equal((2, 8, "d"), (open.Cost, open.Heard, open.Door!.DoorId));

        Do(battle, shut.Order);
        Assert.Equal(DoorState.Shut, battle.Field.StateOf("d"));
        Assert.Null(battle.Everyone[0].Lean);
        Assert.Equal("It is shut", battle.Plan(shut.Order).Refusal);
        Do(battle, Crack);
        Do(battle, open.Order);
        Assert.Equal(DoorState.Open, battle.Field.StateOf("d"));
        Assert.Equal("It stands open", battle.Plan(Crack).Refusal);
    }

    [Fact]
    public void From_a_crack_he_can_throw_something_in_and_shut_it()
    {
        var battle = Room();
        Do(battle, Crack);
        var toss = battle.View(Side.Player).BestThrowIn("d", GrenadeKind.Frag);
        Assert.True(toss.Allowed, toss.Refusal);
        Assert.Equal((true, 2), (toss.In!.Opens, toss.In.OpenAt));
        Do(battle, toss.Order);
        Assert.Equal(DoorState.Shut, battle.Field.StateOf("d"));
        Assert.Contains(battle.Log, e => e is Hurt { Soldier: 1 });
    }

    [Theory]
    [InlineData(-5, 180, true)]
    [InlineData(-5, 0, false)]
    [InlineData(-10, 180, false)]
    [InlineData(-3, 0, true)]
    public void Those_inside_notice_the_door_if_they_look_at_it_from_near_or_are_close_enough_to_hear_it(double z, double faces, bool notices)
    {
        var battle = Room(null, Rosters.Theirs(new(0, z), faces));
        Do(battle, Crack);
        Do(battle, new LeanOrder(Hand.Right, 0));
        Assert.Equal(notices, battle.View(Side.Hostile).Field.IsCracked("d"));
        Assert.Equal(notices, battle.Log.Any(e => e.KnownTo.Includes(Side.Hostile) && e is DoorMoved { Crack: true, Open: false }));
        Assert.True(battle.View(Side.Player).Field.IsCracked("d"));
    }

    [Fact]
    public void The_plan_says_beforehand_why_not_and_the_one_key_finds_what_there_is_to_look_round()
    {
        OrderPlan Peek(Battle b, Hand side = Hand.Right) => b.View(Side.Player).Peek(side);
        Door Hung(bool open = false, bool locked = false) => new("d", new(-0.7, -0.7), new(0.7, -0.7), Open: open, Locked: locked, Building: "b");

        Assert.Equal("Locked", Room(Hung(locked: true)).Plan(Crack).Refusal);
        Assert.Equal("Locked", Peek(Room(Hung(locked: true))).Refusal);
        Assert.Equal("Too big to open a crack", Room(new Door("d", new(-2, -0.7), new(2, -0.7))).Plan(Crack).Refusal);

        var shut = Room();
        Assert.Equal(Crack, Peek(shut).Order);
        Do(shut, Crack);
        Assert.IsType<LeanOrder>(Peek(shut).Order);

        // Before an open door it is a lean, and beside its frame one with something to look round.
        Assert.IsType<LeanOrder>(Peek(Room(Hung(open: true))).Order);
        var beside = Room(Hung(open: true), Rosters.Theirs(new(-3.46, -5), 0));
        Do(beside, new StrideOrder(90, 1, KeepFacing: true));
        var round = Peek(beside, Hand.Left);
        Assert.True(round is { Allowed: true, Peek.Round: true, Cost: 3 }, round.Refusal);
        Do(beside, round.Order);

        // In the open he leans a little, and is told that there is nothing to look round.
        var open = new Battle(Plans.Empty(20), new[] { Rosters.Ours(new(0, 0), 0, initiative: 40), Rosters.Theirs(new(15, 15), 90) }, 1);
        Assert.True(Peek(open) is { Allowed: true, Peek.Round: false });
        Do(shut, new MoveOrder(new Point(0, 1).Hex()));
        Do(shut, new TurnOrder(0));
        Assert.Equal("He has to stand closer, before the middle of it", shut.Plan(Crack).Refusal);
    }
}

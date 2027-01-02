using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;
using Xunit;
using static Hexcom.Rules.Tests.QuietTests;

namespace Hexcom.Rules.Tests;

/// <summary>Something thrown in at a door in one movement: open, throw, pull it shut.</summary>
public class ThrowInTests
{
    private static RosterEntry Thrower(double x = 3.4, double z = 0) => Ours(x, z, 90) with { Stance = Stance.Standing, Grenades = 1, Smokes = 1 };

    /// <summary>He begins with a full turn and everybody has had one.</summary>
    private static Battle AtTheDoor(Site site, params RosterEntry[] others)
    {
        var battle = On(site, null, others.Prepend(Thrower()).ToArray());
        do
        {
            battle.Commit(new EndTurnOrder());
            Settle(battle);
        } while (battle.Active!.Id != 0 && !battle.Choose(0));
        return battle;
    }

    private static Site Thin(Site hut) => hut with { Doors = hut.Doors.Select(d => d with { Matter = Matter.Light }).ToArray() };

    [Fact]
    public void Gas_goes_in_and_the_door_is_shut_on_it_so_that_it_stays_in_there_and_nobody_outside_breathes_it()
    {
        var battle = AtTheDoor(Hut(open: false), Guard(6.5, 0, 90));
        var plan = battle.Plan(new ThrowInOrder("d", At(battle, 6.5, 0)));
        Assert.True(plan.Allowed, plan.Refusal);
        Assert.True(plan is { Cost: 42, Warning: null, Gas: { Thin: false, Closed: true }, In: { Opens: true, OpenAt: 8, ThrownAt: 38, ShutAt: 42, StandsOpen: 34, DoorHeard: 8, Heard: 8 } });
        Assert.DoesNotContain(plan.Gas!.Inside, v => v.Soldier == 0);
        battle.Commit(plan.Order);
        Settle(battle);

        Assert.False(battle.Field.IsOpen("d"));
        Assert.Equal(new[] { true, false }, battle.View(Side.Player).EventsFrom(0).OfType<DoorMoved>().Select(d => d.Open));
        Assert.True(battle.Everyone[0] is { Coughs: false, Gases: 0, Ap: 58 });
        Assert.True(battle.Everyone[1].Coughs);
        var gas = Assert.Single(battle.View(Side.Player).Gas);
        Assert.Equal((plan.Gas.GoneRound, battle.Round + 3), (gas.GoneRound, gas.GoneRound));
        battle.Commit(new EndTurnOrder());
        Settle(battle);
        Assert.True(battle.Everyone[1].OutCold);
        Assert.DoesNotContain(battle.Log, e => e is AlarmRaised);
    }

    [Fact]
    public void Whoever_opens_the_door_afterwards_lets_the_gas_out()
    {
        var battle = AtTheDoor(Hut(open: false), Guard(-20, 20, 180));
        battle.Commit(new ThrowInOrder("d", At(battle, 6.5, 0)));
        Assert.False(battle.Everyone[0].Coughs);
        battle.Commit(new DoorOrder("d"));
        Assert.True(battle.Everyone[0].Coughs);
    }

    [Fact]
    public void A_shut_door_of_steel_keeps_the_blast_in_and_a_thin_one_lets_half_of_it_through()
    {
        int Hurt(Site site, bool pulledShut)
        {
            var battle = AtTheDoor(site, Guard(-20, 20, 180));
            var at = At(battle, 5.4, 0);
            var order = pulledShut ? new ThrowInOrder("d", at, GrenadeKind.Frag) : (Order)new ThrowOrder(at);
            var plan = battle.Plan(order);
            Assert.True(plan.Allowed, plan.Refusal);
            var expected = plan.Blast!.Victims.FirstOrDefault(v => v.Soldier == 0);
            Assert.Equal(expected is null ? null : expected.Chance >= 0.5 ? "One of ours is too close" : "One of ours could be caught", plan.Warning);
            var before = battle.Everyone[0].HitPoints;
            battle.Commit(order);
            var lost = before - battle.Everyone[0].HitPoints;
            Assert.InRange(lost, expected?.Least ?? 0, expected?.Most ?? 0);
            return lost;
        }

        var open = Hurt(Hut(open: true), pulledShut: false);
        Assert.Equal(0, Hurt(Hut(open: false), pulledShut: true));
        Assert.Equal(0, Hurt(Hut(open: true), pulledShut: true));
        Assert.InRange(Hurt(Thin(Hut(open: false)), pulledShut: true), open * 0.4, open * 0.6);
        Assert.True(AtTheDoor(Thin(Hut(open: false)), Guard(-20, 20, 180)) is var thin && thin.Plan(new ThrowInOrder("d", At(thin, 6, 0))).In!.Thin);
    }

    [Fact]
    public void After_a_throw_he_faces_where_he_aimed_and_not_where_it_came_down()
    {
        var astray = 0;
        for (var far = 8; far <= 18; far++)
        {
            var battle = new Battle(Hut(open: false), new[] { Thrower(), Guard(-20, 20, 180) }, far);
            var aimed = At(battle, 2.7, -far);
            battle.Commit(new ThrowOrder(aimed, GrenadeKind.Smoke));
            Settle(battle);
            var landed = battle.View(Side.Player).EventsFrom(0).OfType<GrenadeThrown>().Single().To.Plan;
            if (landed.DistanceTo(aimed.Point()) > 0.5) astray++;
            Assert.Equal(Bearing.Of(battle.Everyone[0].Hex, aimed)!.Value, battle.Everyone[0].Facing, 3);
        }

        Assert.True(astray > 0, "every one came down where it was aimed: this tests nothing");
    }

    [Fact]
    public void Smoke_thrown_in_stays_in()
    {
        var battle = AtTheDoor(Hut(open: false), Guard(-20, 20, 180));
        var plan = battle.Plan(new ThrowInOrder("d", At(battle, 6, 0), GrenadeKind.Smoke));
        Assert.True(plan is { Allowed: true, Smoke: not null, Cost: 42 });
        Assert.All(plan.Smoke!.Cloud.Covers, h => Assert.InRange(h.Point().X, 3.8, 8.2));
        battle.Commit(plan.Order);
        Assert.All(Assert.Single(battle.Field.Clouds).Covers, h => Assert.InRange(h.Point().X, 3.8, 8.2));
    }

    [Fact]
    public void At_a_door_that_stands_open_he_only_throws_and_pulls_it_shut()
    {
        var battle = AtTheDoor(Hut(open: true), Guard(-20, 20, 180));
        var plan = battle.Plan(new ThrowInOrder("d", At(battle, 6.5, 0)));
        Assert.True(plan is { Allowed: true, Cost: 34, Gas.Closed: true, In: { Opens: false, OpenAt: 0, ThrownAt: 30, ShutAt: 34 } });
        Assert.True(battle.Field.IsOpen("d"));
        battle.Commit(plan.Order);
        Assert.False(battle.Field.IsOpen("d"));
        Assert.False(battle.Everyone[0].Coughs);
    }

    [Fact]
    public void It_is_refused_with_the_reason()
    {
        var hut = Hut(open: false);
        var battle = AtTheDoor(hut, Guard(-20, 20, 180));
        string? Why(Battle b, double x = 6.5, GrenadeKind kind = GrenadeKind.Gas, string door = "d") => b.Plan(new ThrowInOrder(door, At(b, x, 0), kind)).Refusal;
        Assert.Null(Why(battle));
        Assert.Equal("No such door", Why(battle, door: "x"));
        Assert.Equal("That is not behind the door", Why(battle, x: 0));
        Assert.Equal("Locked", Why(AtTheDoor(hut with { Doors = hut.Doors.Select(d => d with { Locked = true }).ToArray() }, Guard(-20, 20, 180))));
        Assert.Equal("Too far away", Why(On(hut, null, Thrower(x: 0), Guard(-20, 20, 180))));
        var crowded = AtTheDoor(Hut(open: true), Guard(-20, 20, 180), Ours(0, 0, 90, "Mate"));
        crowded.Everyone[2].Hex = Hex.At(4.3, 0.5);
        Assert.Equal("Mate stands in the doorway: it cannot be shut", Why(crowded));

        battle.Commit(new ThrowInOrder("d", At(battle, 6.5, 0)));
        Assert.Equal("No gas", Why(battle));
        battle.Everyone[0].Ap = 20;
        Assert.Equal("Not enough points", Why(battle, kind: GrenadeKind.Frag));
    }

    [Theory]
    [InlineData(GrenadeKind.Gas, true)]
    [InlineData(GrenadeKind.Frag, false)]
    public void Somebody_awake_who_faces_the_door_may_shoot_before_it_is_shut_and_what_has_left_the_hand_goes_off_all_the_same(GrenadeKind kind, bool thrown)
    {
        // The shot comes at 38: the canister has just gone, the grenade takes longer.
        var battle = AtTheDoor(Hut(open: false), Guard(7.5, 0, 270, Alertness.Alert), Ours(-10, 0, 90, "Mate"));
        battle.Everyone[0].HitPoints = 1;
        battle.Commit(new ThrowInOrder("d", At(battle, 6.5, 0), kind));
        Assert.Equal(Side.Hostile, battle.Window?.Asked);
        Settle(battle, guards: ReactionAction.Fire);
        Assert.True(battle.Everyone[0].Down);
        Assert.True(battle.Field.IsOpen("d"));
        Assert.Equal(thrown, battle.Log.Any(e => e is GrenadeThrown));
        Assert.Equal(thrown, battle.Everyone[1].Coughs);
        Assert.Equal((thrown ? 0 : 1, 1), (battle.Everyone[0].Gases, battle.Everyone[0].Grenades));
    }

    [Fact]
    public void Nobody_behind_it_fires_through_the_door_when_it_is_shut_again()
    {
        var battle = AtTheDoor(Hut(open: true), Guard(6.5, 0, 270));
        battle.Commit(new ThrowInOrder("d", At(battle, 6.5, 0)));
        while (battle.Window is { } window)
        {
            Assert.All(window.Offers.SelectMany(o => o.Options).Where(o => o.Action == ReactionAction.Fire), o => Assert.True(o.Lands < 34));
            Settle(battle, guards: ReactionAction.Fire);
        }

        Assert.DoesNotContain(battle.Log, e => e is ShotFired);
    }

    [Fact]
    public void The_plan_names_whoever_is_known_to_be_in_there_and_the_best_place_is_picked_for_him()
    {
        var battle = AtTheDoor(Hut(open: false), Guard(6.5, 1, 90));
        var view = battle.View(Side.Player);
        var blind = view.BestThrowIn("d");
        Assert.True(blind.Allowed, blind.Refusal);
        Assert.Empty(blind.In!.Inside);
        Assert.True(blind.Door!.Unseen);

        battle.Commit(new DoorOrder("d"));
        Settle(battle);
        battle.Commit(new DoorOrder("d"));
        Settle(battle);
        var known = battle.View(Side.Player).BestThrowIn("d");
        Assert.True(known.Allowed, known.Refusal);
        Assert.True(Assert.Single(known.In!.Inside) is { Soldier: 1, InView: false, StillThere: > 0.5 });
        Assert.False(known.Door!.Unseen);
        Assert.Contains(known.Gas!.Inside, v => v.Soldier == 1 && v.OutCold > 0.5);
    }

    [Fact]
    public void Whoever_stands_at_the_door_may_face_anywhere_and_point_at_any_place_behind_it()
    {
        foreach (var facing in new[] { 0.0, 90, 180, 270 })
        {
            var battle = On(Hut(open: false), null, Thrower() with { Facing = facing }, Guard(6, -14, 180));
            Study(battle);
            while (battle.Active!.Id != 0 && !battle.Choose(0)) battle.Commit(new EndTurnOrder());
            var (view, inside) = (battle.View(Side.Player), At(battle, 6.5, 0));
            Assert.True(view.Behind("d", inside));
            Assert.False(view.Behind("d", At(battle, 1, 0)));
            var plan = battle.Plan(new ThrowInOrder("d", inside, GrenadeKind.Smoke));
            Assert.True(plan.Allowed, plan.Refusal);
            battle.Commit(plan.Order);
            Assert.InRange(battle.Everyone[0].Facing, 60, 120);
        }
    }

    [Fact]
    public void Past_the_corner_of_the_house_is_not_behind_its_door()
    {
        // He stands at the door and to one side of it, somebody is looking at him from there, and smoke outside would hide him best.
        var battle = On(Hut(open: false), null, Ours(3.6, -1.3, 90) with { Smokes = 1 }, Guard(6, -14, 180));
        Study(battle);
        while (battle.Active!.Id != 0 && !battle.Choose(0)) battle.Commit(new EndTurnOrder());
        var outside = At(battle, 5, -3.2);
        Assert.Equal("That is not behind the door", battle.Plan(new ThrowInOrder("d", outside, GrenadeKind.Smoke)).Refusal);
        foreach (var kind in new[] { GrenadeKind.Smoke, GrenadeKind.Gas })
        {
            var best = battle.View(Side.Player).BestThrowIn("d", kind);
            Assert.True(best.Allowed, best.Refusal);
            Assert.Equal("hut", battle.Field.BuildingAt(((ThrowInOrder)best.Order).At)?.Id);
        }
    }

    [Fact]
    public void A_guard_may_do_it_as_well()
    {
        var battle = On(Hut(open: false), null, Ours(6.5, 0, 90), Guard(3.4, 0, 90) with { Grenades = 1, Stance = Stance.Standing });
        while (battle.Active!.Id != 1 && !battle.Choose(1)) battle.Commit(new EndTurnOrder());
        var plan = battle.Plan(new ThrowInOrder("d", At(battle, 6.5, 0), GrenadeKind.Frag));
        Assert.True(plan.Allowed, plan.Refusal);
        battle.Commit(plan.Order);
        Settle(battle);
        Assert.False(battle.Field.IsOpen("d"));
        Assert.True(battle.Everyone[0].HitPoints < battle.Everyone[0].Stats.HitPoints);
        Assert.Equal(battle.Everyone[1].Stats.HitPoints, battle.Everyone[1].HitPoints);
    }
}

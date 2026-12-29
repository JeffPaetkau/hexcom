using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Minds;
using Hexcom.Rules.Sites;
using Xunit;

namespace Hexcom.Rules.Tests;

/// <summary>The knife, the silenced pistol, gas, and the moment in which a guard who has seen somebody can still be stopped.</summary>
public class QuietTests
{
    internal static Hex At(Battle battle, double x, double z) => battle.Field.Nearest(new Point(x, z))!.Value;

    internal static void Settle(Battle battle, ReactionAction guards = ReactionAction.Hold)
    {
        while (battle.Window is { } window)
        {
            var offer = window.Open.First();
            var wanted = window.Asked == Side.Hostile ? guards : ReactionAction.Hold;
            battle.Answer(offer.Reactor, offer.Options.FirstOrDefault(o => o.Action == wanted) ?? offer.Options.First(o => o.Action == ReactionAction.Hold));
        }
    }

    internal static RosterEntry Ours(double x, double z, double facing, string name = "Ours", int initiative = 20)
        => Rosters.Ours(new Point(x, z), facing, Armoury.ServiceRifle, name: name, initiative: initiative) with { Sidearm = Armoury.QuietPistol, SidearmMagazines = 1, Gases = 1, Stance = Stance.Crouching };

    internal static RosterEntry Guard(double x, double z, double facing, Alertness alertness = Alertness.Relaxed, string name = "Theirs", int initiative = 1)
        => Rosters.Theirs(new Point(x, z), facing, Armoury.ServiceRifle, alertness, initiative, name) with { Stats = new SoldierStats { Initiative = initiative, HitPoints = 26 } };

    internal static Battle On(Site site, RuleBook? rules, params RosterEntry[] who) => new(site, who, 1, rules);

    /// <summary>Has him looked at long enough to be read: the squad knows what he is and how awake.</summary>
    internal static void Study(Battle battle, int him = 1)
    {
        for (var i = 0; i < 6 && battle.View(Side.Player).ContactOn(him) is not { InView: true, Mind.Alertness: not null }; i++)
        {
            var toward = Bearing.Of(battle.Active!.Hex, battle.Everyone[him].Hex)!.Value;
            battle.Commit(new TurnOrder(toward + (i % 2 == 0 ? 50 : -50)));
            Settle(battle);
        }

        Assert.NotNull(battle.View(Side.Player).ContactOn(him)!.Mind.Alertness);
    }

    // ---- the knife ----

    [Fact]
    public void A_man_who_suspects_nothing_goes_down_to_the_knife_without_a_sound_that_carries()
    {
        var battle = On(Plans.Empty(), null, Ours(0, 0, 90), Guard(1, 0, 90), Guard(9, 0, 90, name: "Mate"));
        Study(battle);
        var ap = battle.Active!.Ap;
        var plan = battle.Plan(new KnifeOrder(1));

        Assert.True(plan.Allowed, plan.Refusal);
        Assert.True(plan.Knife!.Sure);
        Assert.Equal(KnifeFrom.Unawares, plan.Knife.From);
        Assert.Equal(25, plan.Cost);
        battle.Commit(plan.Order);

        Assert.True(battle.Everyone[1].Down);
        Assert.Equal(ap - 25, battle.Everyone[0].Ap);
        Assert.Contains(battle.Log, e => e is WentDown { Soldier: 1, Quietly: true });
        Assert.DoesNotContain(battle.Log, e => e is NoiseHeard { Noise: NoiseKind.Cry });
        Assert.Equal(Alertness.Relaxed, battle.Everyone[2].Alertness);
        Assert.Null(battle.Mission.Statistics.FirstShotRound);
    }

    [Fact]
    public void His_mate_four_metres_off_hears_him_fall_and_grows_wary_but_does_not_know_who_did_it()
    {
        var battle = On(Plans.Empty(), null, Ours(0, 0, 90), Guard(1, 0, 90), Guard(5.6, 0, 90, name: "Mate"));
        Study(battle);
        battle.Commit(new KnifeOrder(1));

        Assert.Equal(Alertness.Wary, battle.Everyone[2].Alertness);
        Assert.Contains(battle.Log, e => e is NoiseHeard { Noise: NoiseKind.Fall } n && n.Listeners.Contains(2));
        var idea = Assert.Single(battle.View(Side.Hostile).ContactsOf(2));
        Assert.Equal((Rung.Suspicious, LearnedBy.Sign), (idea.Rung, idea.How));
    }

    [Fact]
    public void Somebody_awake_is_a_struggle_and_somebody_who_looks_at_him_is_refused()
    {
        // How far round from his front the attacker stands.
        double? Chance(double off) => On(Plans.Empty(), null, Ours(0, 0, 90), Guard(1, 0, Bearing.Of(Hex.At(1, 0), Hex.At(0, 0))!.Value + off, Alertness.Alert)) is var b && Looked(b).Plan(new KnifeOrder(1)) is { Allowed: true } plan ? plan.Knife!.Chance : null;

        Assert.Equal(0.75, Chance(180));
        Assert.Equal(0.55, Chance(80));
        Assert.Null(Chance(0));

        static Battle Looked(Battle battle)
        {
            Study(battle);
            return battle;
        }
    }

    [Fact]
    public void When_the_knife_fails_he_cries_out_and_his_mates_know()
    {
        for (var seed = 1; seed < 40; seed++)
        {
            var battle = new Battle(Plans.Empty(), new[] { Ours(0, 0, 90), Guard(1, 0, 90, Alertness.Alert), Guard(15, 0, 90, name: "Mate") }, seed);
            Study(battle);
            battle.Commit(new KnifeOrder(1));
            if (battle.Everyone[1].Down) continue;

            Assert.Equal(Alertness.Combat, battle.Everyone[1].Alertness);
            Assert.True(battle.View(Side.Hostile).ContactsOf(2).Single().Rung >= Rung.Searching);
            Assert.Contains(battle.Log, e => e is Knifed { Struggled: true, Down: false });
            return;
        }

        Assert.Fail("It never failed.");
    }

    [Fact]
    public void A_guard_may_do_it_to_one_of_ours_who_has_not_noticed_him()
    {
        var battle = On(Plans.Empty(), null, Ours(0, 0, 90, initiative: 1), Guard(-1, 0, 90, Alertness.Alert, initiative: 30));
        Assert.Equal(1, battle.Active!.Id);
        for (var i = 0; i < 3 && battle.View(Side.Hostile).ContactOn(0) is not { InView: true }; i++)
        {
            battle.Commit(new TurnOrder(90 + (i % 2 == 0 ? 40 : -40)));
            Settle(battle);
        }

        var plan = battle.Plan(new KnifeOrder(0));
        Assert.True(plan.Allowed, plan.Refusal);
        battle.Commit(plan.Order);
        Settle(battle);
        Assert.Contains(battle.Log, e => e is Knifed { By: 1, Soldier: 0 });
    }

    [Fact]
    public void From_two_hexes_off_he_steps_in_and_strikes_in_one_before_the_man_hears_him()
    {
        var battle = On(Plans.Empty(), null, Ours(-3.5, 0, 90), Guard(3.46, 0, 90));
        Study(battle);
        battle.Commit(new MoveOrder(At(battle, 1.7, 0), Gait.Crouched));
        Settle(battle);
        var from = battle.Everyone[0].Hex;
        Assert.InRange(from.Point().DistanceTo(battle.Everyone[1].Hex.Point()), 1.5, 2.1);
        var ap = battle.Active!.Ap;
        var plan = battle.Plan(new KnifeOrder(1));
        Assert.True(plan.Allowed, plan.Refusal);
        Assert.True(plan.Knife is { Sure: true, StepsTo: not null });
        Assert.InRange(plan.Cost, 28, 38);

        battle.Commit(plan.Order);
        Settle(battle);
        Assert.Equal(ap - plan.Cost, battle.Active!.Ap);
        Assert.Equal(plan.Knife!.StepsTo, battle.Everyone[0].Hex);
        Assert.True(battle.Everyone[1].Down);
        var step = battle.Log.Last(e => e is Stepped { Soldier: 0 });
        Assert.True(step.Index < battle.Log.Single(e => e is Knifed).Index);
    }

    [Fact]
    public void Nobody_is_reached_through_a_wall_nor_three_hexes_off()
    {
        var walled = On(Plans.Empty(30, new Wall("w", new(0.5, -3), new(0.5, 3), 2.5, Matter.Solid)), null, Ours(0, 0, 90), Guard(1, 0, 90));
        Assert.False(walled.Plan(new KnifeOrder(1)).Allowed);

        var far = On(Plans.Empty(), null, Ours(0, 0, 90), Guard(3, 0, 90));
        Study(far);
        Assert.Equal("He has to be right beside him", far.Plan(new KnifeOrder(1)).Refusal);
    }

    // ---- the silenced pistol ----

    [Fact]
    public void An_aimed_shot_puts_down_a_man_who_suspects_nothing_and_does_a_third_of_that_to_one_who_does()
    {
        ShotPlan Shot(Alertness how)
        {
            var battle = On(Plans.Empty(), null, Ours(0, 0, 90), Guard(8, 0, 90, how));
            Study(battle);
            var plan = battle.Plan(new FireOrder(1, "Aimed", true));
            Assert.True(plan.Allowed, plan.Refusal);
            Assert.Equal(50, plan.Cost);
            return plan.Shot!;
        }

        var unawares = Shot(Alertness.Relaxed);
        Assert.True(unawares.Unsuspecting);
        Assert.InRange(unawares.Chance, 0.7, 0.95);
        Assert.Equal(unawares.Chance, unawares.DownChance, 2);

        var awake = Shot(Alertness.Alert);
        Assert.False(awake.Unsuspecting);
        Assert.Equal(0, awake.DownChance, 2);
    }

    [Fact]
    public void Nobody_twenty_metres_off_hears_it_and_somebody_ten_metres_off_does()
    {
        var battle = On(Plans.Empty(), null, Ours(0, 0, 90), Guard(8, 0, 90), Guard(0, 10, 0, name: "Near"), Guard(-20, 0, 270, name: "Far"));
        Study(battle);
        battle.Commit(new FireOrder(1, "Aimed", true));

        Assert.True(battle.Everyone[2].Alertness >= Alertness.Alert);
        Assert.Equal(Alertness.Relaxed, battle.Everyone[3].Alertness);
        Assert.Null(battle.Mission.Statistics.FirstShotRound);
        Assert.Contains(battle.Log, e => e is NoiseHeard { Noise: NoiseKind.Muffled });
    }

    [Fact]
    public void Drawing_it_is_in_the_first_shot_only_and_it_has_one_magazine_more()
    {
        var battle = On(Plans.Empty(), null, Ours(0, 0, 90), Guard(8, 0, 90, Alertness.Alert));
        Study(battle);
        Assert.Equal(23, battle.Plan(new FireOrder(1, "Snap", true)).Cost);
        Assert.Equal(25, battle.Plan(new FireOrder(1, "Snap")).Cost);
        battle.Commit(new FireOrder(1, "Snap", true));
        Settle(battle);

        var me = battle.Everyone[0];
        Assert.Equal("Silenced pistol", me.Weapon.Name);
        Assert.Equal((7, 12), (me.Loaded, me.LoadedIn(me.Main)));
        Assert.Equal(18, battle.Plan(new FireOrder(1, "Snap")).Cost);
        Assert.Equal(30, battle.Plan(new FireOrder(1, "Snap", false)).Cost);

        battle.Commit(new ReadyWeaponOrder());
        Settle(battle);
        Assert.Equal((8, 0), (me.Loaded, me.SidearmMagazines));
    }

    // ---- gas ----

    /// <summary>A hut four metres square with a door in its west wall, and somebody of ours outside it.</summary>
    internal static Site Hut(bool open) => Plans.Empty(30,
        new Wall("n", new(4, -2), new(8, -2), 2.6, Matter.Solid, Building: "hut"), new Wall("s", new(4, 2), new(8, 2), 2.6, Matter.Solid, Building: "hut"), new Wall("e", new(8, -2), new(8, 2), 2.6, Matter.Solid, Building: "hut"),
        new Wall("w1", new(4, -2), new(4, -0.7), 2.6, Matter.Solid, Building: "hut"), new Wall("w2", new(4, 0.7), new(4, 2), 2.6, Matter.Solid, Building: "hut")) with
    {
        Doors = new[] { new Door("d", new(4, -0.7), new(4, 0.7), 2.1, Matter.Solid, Open: open, Building: "hut") },
        Buildings = new[] { new Building("hut", "Hut", new Point[] { new(4, -2), new(8, -2), new(8, 2), new(4, 2) }, 2.6) },
    };

    [Fact]
    public void A_canister_through_the_door_fills_the_room_and_whoever_is_in_it_is_out_cold_at_his_next_turn()
    {
        var battle = On(Hut(open: true), null, Ours(-3, 0, 90), Guard(6, 0, 90), Guard(6, 1.5, 90, name: "Mate"), Guard(-3, 20, 180, name: "Outside", initiative: 0));
        Study(battle);
        var plan = battle.Plan(new ThrowOrder(At(battle, 6, 0), GrenadeKind.Gas));
        Assert.True(plan.Allowed, plan.Refusal);
        Assert.False(plan.Gas!.Thin);
        Assert.False(plan.Gas.Closed);
        Assert.True(plan.Gas.Inside.Single(v => v.Soldier == 1).OutCold > 0.9);

        battle.Commit(plan.Order);
        Settle(battle);
        Assert.Contains(battle.Everyone[1].Hex, battle.View(Side.Player).Gas.Single().Cloud.Covers);
        Assert.True(battle.Everyone[1].Coughs);
        Assert.True(battle.Everyone[2].Coughs);
        while (battle.Round == 1)
        {
            battle.Commit(new EndTurnOrder());
            Settle(battle);
        }

        Assert.True(battle.Everyone[1] is { Down: true, OutCold: true, HitPoints: 26 });
        Assert.True(battle.Everyone[2].OutCold);
        Assert.Equal((2, 2), (battle.Mission.Statistics.HostilesDown, battle.Mission.Statistics.HostilesCold));
        Assert.Equal(Alertness.Relaxed, battle.Everyone[3].Alertness);
        Assert.Contains(battle.Log, e => e is WentDown { Soldier: 1, OutCold: true });
        Assert.False(battle.Mission.AlarmRaised);
    }

    [Fact]
    public void In_the_open_it_makes_a_man_cough_and_no_more()
    {
        var battle = On(Plans.Empty(), null, Ours(0, 0, 90), Guard(10, 0, 90));
        Study(battle);
        var plan = battle.Plan(new ThrowOrder(At(battle, 10, 0), GrenadeKind.Gas));
        Assert.True(plan.Gas!.Thin);
        Assert.Equal(0, plan.Gas.Inside.Single(v => v.Soldier == 1).OutCold);
        battle.Commit(plan.Order);
        Settle(battle);
        battle.Commit(new EndTurnOrder());
        Settle(battle);

        var him = battle.Active!;
        Assert.Equal(1, him.Id);
        Assert.True(him is { Coughs: true, Down: false, Ap: 50 });
        Assert.Equal("He can do nothing but cough", battle.Plan(new OverwatchOrder(0)).Refusal);
        battle.Commit(new EndTurnOrder());
        Settle(battle);
        Assert.Empty(battle.View(Side.Player).Gas);
        battle.Commit(new EndTurnOrder());
        Settle(battle);
        battle.Commit(new EndTurnOrder());
        Assert.False(him.Coughs);
    }

    [Theory]
    [InlineData(1.5, true, true)]
    [InlineData(-3, true, false)]
    [InlineData(1.5, false, false)]
    public void The_squad_hears_a_man_it_cannot_see_go_down_within_six_metres(double x, bool told, bool hears)
    {
        // He stands in the corner beside the door.
        var rules = RuleBook.Default with { Quiet = new QuietRules { TellsOfFalls = told } };
        var battle = On(Hut(open: true), rules, Ours(-3, 0, 90), Guard(5, -1.4, 90));
        battle.Commit(new ThrowOrder(At(battle, 7, 0), GrenadeKind.Gas));
        Settle(battle);
        var spot = battle.View(Side.Player).Reach(battle.Active!).All.Where(r => r.Hex.Point().X < 2).OrderBy(r => r.Hex.Point().DistanceTo(new Point(x, x < 0 ? 0 : -2.4))).First().Hex;
        if (spot != battle.Active!.Hex) battle.Commit(new MoveOrder(spot));
        Settle(battle);
        while (!battle.Everyone[1].Down) { battle.Commit(new EndTurnOrder()); Settle(battle); }

        Assert.False(battle.Everyone[0].Coughs);
        var ours = battle.View(Side.Player).EventsFrom(0);
        Assert.DoesNotContain(ours, e => e is WentDown);
        var falls = ours.OfType<NoiseHeard>().Where(n => n.Noise == NoiseKind.Fall).ToList();
        Assert.Equal(hears ? 1 : 0, falls.Count);
    }

    [Fact]
    public void Gas_in_a_closed_room_stands_three_rounds_and_comes_out_to_whoever_opens_the_door()
    {
        var battle = On(Hut(open: true), null, Ours(2.6, 0, 90) with { Stance = Stance.Standing }, Guard(-20, 20, 180));
        battle.Commit(new ThrowOrder(At(battle, 7.5, 0), GrenadeKind.Gas));
        Settle(battle);
        var open = Assert.Single(battle.View(Side.Player).Gas);
        Assert.Equal(battle.Round + 2, open.GoneRound);

        var shut = On(Hut(open: false), null, Ours(2.6, 0, 90) with { Stance = Stance.Standing }, Guard(-20, 20, 180));
        shut.Commit(new DoorOrder("d"));
        shut.Commit(new ThrowOrder(At(shut, 7.5, 0), GrenadeKind.Gas));
        Assert.True(shut.Everyone[0].Coughs, "It comes out through the door he stands in.");
    }

    [Fact]
    public void Gas_that_comes_out_at_a_door_is_breathed_by_whoever_stands_outside_it()
    {
        var battle = On(Hut(open: false), null, Ours(6.5, 0, 90, initiative: 30), Guard(-20, 20, 180), Ours(2.6, 0, 90, "Mate"));
        battle.Commit(new ThrowOrder(At(battle, 7.5, 0), GrenadeKind.Gas));
        battle.Commit(new EndTurnOrder());
        Settle(battle);
        Assert.Equal(2, battle.Active!.Id);
        Assert.False(battle.Everyone[2].Coughs);
        battle.Commit(new DoorOrder("d"));
        Assert.True(battle.Everyone[2].Coughs);
        Assert.Contains(battle.View(Side.Player).Gas.Single().Cloud.Covers, h => h == battle.Everyone[2].Hex);
    }

    [Fact]
    public void Nobody_walks_into_gas_he_knows_of_unless_he_is_sent_there()
    {
        var battle = On(Hut(open: true), null, Ours(-3, 0, 90), Guard(-20, 20, 180));
        var inside = At(battle, 7, 1);
        battle.Commit(new ThrowOrder(At(battle, 6, 0), GrenadeKind.Gas));
        Settle(battle);

        Assert.DoesNotContain(battle.View(Side.Player).Reach(battle.Active!).All, r => r.Hex == inside);
        battle.Commit(new EndTurnOrder());
        Settle(battle);
        battle.Commit(new EndTurnOrder());
        Settle(battle);
        var plan = battle.Plan(new MoveOrder(inside));
        Assert.True(plan.Allowed, plan.Refusal);
        Assert.Contains("gas", plan.Warning);
        battle.Commit(plan.Order);
        Assert.True(battle.Everyone[0].Coughs);
    }

    // ---- the moment of being seen ----

    /// <summary>Ours beside a shut door with a guard behind it who faces it, and one of ours further back with a line through it. Long enough has passed for all to have something in the bank.</summary>
    private static Battle Behind(RuleBook? rules = null, bool mate = false)
    {
        var who = new List<RosterEntry> { Ours(3, 0, 90) with { Stance = Stance.Standing }, Guard(6, 0, 270) };
        if (mate) who.Add(Ours(1.6, 0.3, 90, "Mate", 15) with { Stance = Stance.Standing });
        var battle = On(Hut(open: false), rules, who.ToArray());
        for (var i = 0; i < who.Count; i++)
        {
            battle.Commit(new EndTurnOrder());
            Settle(battle);
        }

        Assert.Equal(0, battle.Active!.Id);
        return battle;
    }

    [Fact]
    public void A_guard_who_finds_somebody_in_the_door_stares_and_then_fumbles_for_his_radio_and_can_be_stopped_meanwhile()
    {
        var battle = Behind();
        battle.Commit(new DoorOrder("d"));
        var opened = battle.Clock;
        Settle(battle, guards: ReactionAction.Fire);
        Assert.Contains(battle.Log, e => e is Stared { Soldier: 1, Ticks: 20 });
        var pressing = Assert.Single(battle.View(Side.Player).Pressing);
        Assert.Equal((PressingKind.Staring, 20), (pressing.Kind, pressing.Ticks));
        Assert.Equal(opened, battle.Clock);
        Assert.DoesNotContain(battle.Log, e => e is ShotFired);

        // Forty-five ticks: the pistol is in time, and so is one aimed shot of the rifle not.
        Assert.True(battle.Plan(new FireOrder(1, "Standard", true)).InTime);
        Assert.False(battle.Plan(new FireOrder(1, "Aimed", false)).InTime);
        // Three metres from him and still at a loss, he goes down if he is hit at all; the rifle is no better than ever.
        Assert.True(battle.Plan(new FireOrder(1, "Snap", true)).Shot is { Unsuspecting: true } quick && quick.DownChance == quick.Chance);
        Assert.True(battle.Plan(new FireOrder(1, "Snap", false)).Shot is { Unsuspecting: false, DownChance: 0 });
        battle.Commit(new FireOrder(1, "Standard", true));
        Settle(battle);
        Assert.Contains(battle.Log, e => e is ShotFired { Shooter: 0, StruckSoldier: 1 });
        Assert.Contains(battle.Log, e => e is WentDown { Soldier: 1, Quietly: true });
        Assert.DoesNotContain(battle.Log, e => e is ShotFired { Shooter: 1 });
        Assert.Empty(battle.View(Side.Player).Pressing);
    }

    [Fact]
    public void Opening_a_door_with_too_little_left_to_fire_says_so_before_it_is_done()
    {
        var battle = On(Hut(open: false), null, Ours(3, 0, 90) with { Stance = Stance.Standing }, Guard(-20, 20, 180));
        Assert.Null(battle.Plan(new DoorOrder("d")).Warning);
        while (battle.Active!.Ap > 24) battle.Commit(new TurnOrder(battle.Active.Facing + 120));
        var plan = battle.Plan(new DoorOrder("d"));
        Assert.True(plan.Allowed, plan.Refusal);
        Assert.Equal($"{plan.ApAfter} left: nothing to answer with", plan.Warning);

        var off = On(Hut(open: false), RuleBook.Default with { Quiet = new QuietRules { WarnsAtDoors = false } }, Ours(3, 0, 90) with { Stance = Stance.Standing }, Guard(-20, 20, 180));
        while (off.Active!.Ap > 24) off.Commit(new TurnOrder(off.Active.Facing + 120));
        Assert.Null(off.Plan(new DoorOrder("d")).Warning);
    }

    [Fact]
    public void Walking_in_through_a_door_with_too_little_left_says_so_as_well()
    {
        var battle = On(Hut(open: false), null, Ours(-7, 0, 90) with { Stance = Stance.Standing }, Guard(-20, 20, 180));
        var into = battle.View(Side.Player).Reach(battle.Active!).All.Where(r => battle.Field.BuildingAt(r.Hex) is not null).OrderByDescending(r => r.Cost).First();
        var plan = battle.Plan(new MoveOrder(into.Hex));
        Assert.True(plan.ApAfter < 20, $"{plan.ApAfter}");
        Assert.Equal($"{plan.ApAfter} left: nothing to answer with", plan.Warning);
    }

    [Fact]
    public void Whoever_chokes_on_gas_in_the_middle_of_a_call_does_not_get_it_out()
    {
        var battle = On(Hut(open: false), null, Ours(3, 0, 90) with { Stance = Stance.Standing }, Guard(6, 0, 270), Guard(-10, 20, 0, name: "Outside"));
        for (var i = 0; i < 3; i++)
        {
            battle.Commit(new EndTurnOrder());
            Settle(battle);
        }

        Assert.Equal(0, battle.Active!.Id);
        battle.Commit(new DoorOrder("d"));
        Settle(battle, guards: ReactionAction.Call);
        Assert.Contains(battle.Log, e => e is Stared { Soldier: 1 });
        battle.Commit(new ThrowOrder(At(battle, 6.5, 0), GrenadeKind.Gas));
        Settle(battle);
        Assert.Contains(battle.Log, e => e is SeenCalling { Caller: 1, Takes: 25 });
        Assert.Contains(battle.Log, e => e is CallCutShort { Caller: 1, Channel: Channel.Radio });
        battle.Commit(new EndTurnOrder());
        Settle(battle);
        Assert.DoesNotContain(battle.Log, e => e is WordPassed { Caller: 1, Channel: Channel.Radio });
    }

    [Fact]
    public void While_he_stares_he_does_not_point_and_his_mate_beside_him_learns_nothing()
    {
        // The mate looks away from the door, at him.
        var who = new[] { Ours(3, 0, 90) with { Stance = Stance.Standing }, Guard(6, 0, 270), Guard(6.9, 1.7, 0, name: "Mate") };
        var battle = On(Hut(open: false), null, who);
        for (var i = 0; i < 3; i++)
        {
            battle.Commit(new EndTurnOrder());
            Settle(battle);
        }

        Assert.Equal(0, battle.Active!.Id);
        battle.Commit(new DoorOrder("d"));
        Settle(battle, guards: ReactionAction.Fire);
        Assert.Contains(battle.Log, e => e is Stared { Soldier: 1 });
        Assert.DoesNotContain(battle.Log, e => e is WordPassed { Caller: 1 });
        battle.Commit(new EndTurnOrder());
        Settle(battle);
        Assert.Contains(battle.Log, e => e is WordPassed { Caller: 1 } || e is ContactChanged { Observer: 2, Contact.Rung: >= Rung.Alerted });
    }

    [Fact]
    public void When_the_door_of_the_core_room_is_opened_on_the_officer_there_is_a_quiet_answer_before_the_alarm()
    {
        var silenced = 0;
        for (var seed = 1; seed <= 12; seed++)
        {
            var (battle, _, answers, officer, _) = CoreRoom(seed, sentry: false);
            var view = battle.View(Side.Player);
            battle.Commit(new DoorOrder("main-core"));
            answers();
            Assert.Equal(PressingKind.Staring, Assert.Single(view.Pressing).Kind);
            Assert.False(battle.Mission.AlarmRaised);

            var shot = battle.Plan(new FireOrder(officer, "Standard", true));
            Assert.True(shot is { Allowed: true, InTime: true, Shot: { Unsuspecting: true, DownChance: > 0.6 } }, $"night {seed}: {shot.Refusal} {shot.InTime} {shot.Shot?.DownChance}");
            battle.Commit(shot.Order);
            answers();
            if (!battle.Everyone[officer].Down) continue;
            silenced++;
            Assert.False(battle.Mission.AlarmRaised);
            Assert.DoesNotContain(battle.Log, e => e is WordPassed { Channel: not Channel.Hand } w && w.Caller == officer || e is ShotFired f && f.Shooter == officer);
        }

        Assert.InRange(silenced, 6, 12);
    }

    [Fact]
    public void With_the_sentry_in_there_as_well_it_takes_gas()
    {
        for (var seed = 1; seed <= 6; seed++)
        {
            var (battle, mind, answers, officer, sentry) = CoreRoom(seed, sentry: true);
            battle.Commit(new DoorOrder("main-core"));
            answers();
            var plan = battle.Plan(new ThrowOrder(battle.Everyone[officer].Hex, GrenadeKind.Gas));
            Assert.True(plan.Allowed, plan.Refusal);
            Assert.All(new[] { officer, sentry }, id => Assert.True(plan.Gas!.Inside.Single(v => v.Soldier == id).OutCold > 0.6));
            battle.Commit(plan.Order);
            answers();
            Assert.All(new[] { officer, sentry }, id => Assert.True(battle.Everyone[id].Coughs));
            battle.Commit(new DoorOrder("main-core"));
            answers();
            var given = 0;
            while (battle.Round == 1)
            {
                var order = battle.Active!.Side == Side.Player ? new EndTurnOrder() : mind.Decide(battle.View(Side.Hostile), battle.Active);
                var done = battle.Commit(order);
                Assert.True(done.Allowed, $"{battle.Active?.Name}: {order}: {done.Refusal}");
                Assert.True(++given < 200, $"{battle.Active?.Name}: {order}");
                answers();
            }

            Assert.All(new[] { officer, sentry }, id => Assert.True(battle.Everyone[id].OutCold));

            // The door is shut again: all the squad has of it is what it hears.
            Assert.Contains(battle.View(Side.Player).EventsFrom(0), e => e is NoiseHeard { Noise: NoiseKind.Fall, Behind: "main-core" });
            Assert.DoesNotContain(battle.View(Side.Player).EventsFrom(0), e => e is WentDown d && battle.Everyone[d.Soldier].Side == Side.Hostile);
            Assert.False(battle.Mission.AlarmRaised);
        }
    }

    /// <summary>
    /// What the owner met in a raid of their own on Easy, with the garrison's real mind: "Alarm went when I opened a door in the core room and enemy saw me."
    /// The officer stands three metres behind the door and looks at it.
    /// </summary>
    private static (Battle Battle, HostileMind Mind, Action Answers, int Officer, int Sentry) CoreRoom(int seed, bool sentry)
    {
        var site = Rosters.Station;
        var field = new Field(site, MovePrices.Default);
        var roster = OutpostRoster.Build(site, seed, "rear", MindModel.Easy).ToList();
        if (!sentry) roster.RemoveAll(r => r.Name == "Hale");
        var door = field.MiddleOf("main-core");
        var outside = field.Nearest(new Point(door.X, door.Z + 1))!.Value.Point();
        var inside = field.Nearest(new Point(door.X, door.Z - 3.5))!.Value.Point();
        roster[0] = roster[0] with { At = outside, Facing = Bearing.Of(outside, inside)!.Value, Stance = Stance.Standing, Stats = roster[0].Stats with { Initiative = 40 } };
        var officer = roster.FindIndex(r => r.Name == "Lt. Brandt");
        roster[officer] = roster[officer] with { At = inside, Facing = Bearing.Of(inside, outside)!.Value };
        var battle = new Battle(site, roster, seed, MindModel.Easy.Rules(RuleBook.Default, "rear"));
        var mind = new HostileMind(seed, MindModel.Easy);
        mind.Prepare(battle.View(Side.Hostile));
        Assert.Equal(0, battle.Active!.Id);
        return (battle, mind, Answers, officer, roster.FindIndex(r => r.Name == "Hale"));

        void Answers()
        {
            while (battle.Window is { } window)
                foreach (var o in window.Open.ToList())
                    battle.Answer(o.Reactor, window.Asked == Side.Hostile ? mind.React(battle.View(Side.Hostile), o) : o.Options.First(x => x.Action == ReactionAction.Hold));
        }
    }

    [Fact]
    public void If_nobody_stops_him_he_does_what_he_meant_to_when_his_time_is_up()
    {
        var battle = Behind();
        battle.Commit(new DoorOrder("d"));
        Settle(battle, guards: ReactionAction.Fire);
        battle.Commit(new TurnOrder(battle.Active!.Facing + 180));
        Settle(battle);
        battle.Commit(new TurnOrder(battle.Active!.Facing + 180));
        Settle(battle);
        Assert.DoesNotContain(battle.Log, e => e is ShotFired);
        battle.Commit(new ReadyWeaponOrder());
        battle.Commit(new TurnOrder(battle.Active!.Facing + 180));
        Settle(battle);
        battle.Commit(new TurnOrder(battle.Active?.Facing + 180 ?? 0));
        Settle(battle);
        battle.Commit(new EndTurnOrder());
        Settle(battle);
        Assert.Contains(battle.Log, e => e is ShotFired { Shooter: 1 });
    }

    [Fact]
    public void One_of_ours_with_points_saved_is_asked_and_a_hit_stops_the_call()
    {
        for (var tries = 0; tries < 2; tries++)
        {
            var battle = Behind(mate: true);
            battle.Commit(new DoorOrder("d"));
            while (battle.Window is { Asked: Side.Hostile } theirs) battle.Answer(1, theirs.Open.First().Options.FirstOrDefault(o => o.Action == ReactionAction.Fire) ?? theirs.Open.First().Options[0]);
            var window = battle.Window;
            Assert.NotNull(window);
            Assert.Equal((Side.Player, 1), (window!.Asked, window.Subject));
            var offer = Assert.Single(window.Open);
            Assert.Equal((2, ReactionKind.Interrupt), (offer.Reactor, offer.Kind));
            var shot = offer.Options.First(o => o.Shot?.Weapon == Armoury.QuietPistol);
            Assert.True(shot.Lands <= window.Ends);
            battle.Answer(2, shot);
            Settle(battle);
            Assert.Contains(battle.Log, e => e is ShotFired { Shooter: 2 });
            return;
        }
    }

    [Fact]
    public void With_the_switches_off_it_is_as_it_was()
    {
        var off = RuleBook.Default with { Quiet = new QuietRules { Knife = false, Pistol = false, Gas = false, Moment = false, RollCall = false, TellsOfFalls = false, WarnsAtDoors = false } };
        var battle = Behind(off);
        Assert.Null(battle.Active!.Sidearm);
        Assert.Equal(0, battle.Active.Gases);
        battle.Commit(new DoorOrder("d"));
        Settle(battle, guards: ReactionAction.Fire);
        Assert.Contains(battle.Log, e => e is ShotFired { Shooter: 1 });
        Assert.DoesNotContain(battle.Log, e => e is Stared);
    }
}

using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;
using Xunit;

namespace Hexcom.Rules.Tests;

/// <summary>
/// What somebody does at a distance, or has left behind him, says nothing about where he is. Each test is played from both sides: neither may learn a
/// man's place from it, nor lose the one it had.
/// </summary>
public sealed class WhereaboutsTests
{
    private static readonly Wall[] Screen = { new("screen", new(12, -30), new(12, 5), 2.5), new("pane", new(22, -30), new(22, 30), 3, Matter.Glass) };

    /// <summary>
    /// A watcher in the west, a doer in the east. Where the watcher is to know of him, he has seen him cross the gap south of the screen and go behind it.
    /// </summary>
    internal static Battle Behind(Side doer, bool known, Site? site = null, params RosterEntry[] more)
    {
        var from = new Point(17, known ? 10 : 1);
        var watcher = new Point(0, 0);
        var pair = doer == Side.Hostile
            ? new[] { Rosters.Ours(watcher, 90), Rosters.Theirs(from, 90, alertness: Alertness.Combat) with { Grenades = 1 } }
            : new[] { Rosters.Theirs(watcher, 90, alertness: known ? Alertness.Combat : Alertness.Alert), Rosters.Ours(from, 90, alertness: Alertness.Combat) };
        var battle = new Battle(site ?? Plans.Empty(60, Screen), pair.Concat(more).ToList(), 1);
        CombatTests.Until(battle, 1);
        if (known)
        {
            battle.Commit(new MoveOrder(battle.Field.Nearest(new(17, 1))!.Value, Gait.Run));
            Answered(battle);
        }

        Assert.Equal(1, battle.Active!.Id);
        var held = battle.View(doer.Other()).ContactOn(1);
        Assert.Equal(known, held is { InView: false, Rung: >= Rung.Searching });
        if (!known) Assert.Null(held);
        return battle;
    }

    private static void Answered(Battle battle)
    {
        for (var i = 0; i < 20 && battle.Phase == Phase.Reaction; i++) battle.AnswerSuggested();
    }

    private static void Do(Battle battle, Order order)
    {
        var plan = battle.Commit(order);
        Assert.True(plan.Allowed, plan.Refusal);
        Answered(battle);
    }

    private static double Off(Battle battle, Hex a, Hex b) => battle.Field.Stand(a).Plan.DistanceTo(battle.Field.Stand(b).Plan);

    private static void Same(Contact before, Contact? after)
        => Assert.Equal((before.Place, before.How, before.Certainty, before.RoundsOld), (after!.Place, after.How, after.Certainty, after.RoundsOld));

    [Theory]
    [InlineData(Side.Hostile, GrenadeKind.Frag)]
    [InlineData(Side.Hostile, GrenadeKind.Smoke)]
    [InlineData(Side.Player, GrenadeKind.Frag)]
    [InlineData(Side.Player, GrenadeKind.Smoke)]
    public void A_grenade_of_either_kind_leaves_the_throwers_last_known_place_alone(Side doer, GrenadeKind kind)
    {
        var battle = Behind(doer, known: true);
        var before = battle.View(doer.Other()).ContactOn(1)!;
        Do(battle, new ThrowOrder(battle.Field.Nearest(new(2, -14))!.Value, kind));
        Same(before, battle.View(doer.Other()).ContactOn(1));

        // The noise is told all the same, and where it was.
        var noise = Assert.Single(battle.View(doer.Other()).EventsFrom(0).OfType<NoiseHeard>(), e => e.Noise == (kind == GrenadeKind.Frag ? NoiseKind.Blast : NoiseKind.Pop) && !e.Friendly);
        Assert.InRange(battle.Field.Stand(noise.Place).Plan.DistanceTo(new(2, -14)), 0, 7);
    }

    [Theory]
    [InlineData(Side.Hostile, GrenadeKind.Frag)]
    [InlineData(Side.Hostile, GrenadeKind.Smoke)]
    [InlineData(Side.Player, GrenadeKind.Frag)]
    [InlineData(Side.Player, GrenadeKind.Smoke)]
    public void A_grenade_out_of_nowhere_tells_the_squad_of_nobody_and_makes_a_guard_suspicious_of_where_it_burst(Side doer, GrenadeKind kind)
    {
        var battle = Behind(doer, known: false);
        Do(battle, new ThrowOrder(battle.Field.Nearest(new(2, -14))!.Value, kind));
        var contact = battle.View(doer.Other()).ContactOn(1);
        if (doer == Side.Hostile || kind == GrenadeKind.Smoke)
        {
            Assert.Null(contact);
            return;
        }

        Assert.Equal((LearnedBy.Sign, Rung.Suspicious, false), (contact!.How, contact.Rung, contact.Identified));
        Assert.InRange(battle.Field.Stand(contact.Place).Plan.DistanceTo(new(2, -14)), 0, 4);
        Assert.True(Off(battle, contact.Place, battle.Everyone[1].Hex) > 12);
    }

    [Theory]
    [InlineData(Side.Player)]
    public void A_shot_tells_where_it_was_fired_from_and_not_where_it_struck_or_what_glass_it_broke(Side doer)
    {
        // He fires away from the watcher, through the pane, at somebody far beyond it.
        var mate = doer == Side.Hostile ? Rosters.Ours(new(45, 1), 90, name: "Mate") : Rosters.Theirs(new(45, 1), 90, name: "Mate");
        var battle = Behind(doer, known: false, more: mate);
        for (var i = 0; i < 12 && !battle.Plan(new FireOrder(2, "Snap")).Allowed; i++) Do(battle, new TurnOrder(i % 2 == 0 ? 70 : 90));
        Do(battle, new FireOrder(2, "Snap"));
        Assert.Contains(battle.Log, e => e is GlassBroken { WallId: "pane" });

        foreach (var contact in battle.View(doer.Other()).ContactsOf(0).Concat(battle.View(doer.Other()).ContactsOf(2)))
            Assert.InRange(Off(battle, contact.Place, battle.Everyone[1].Hex), 0, contact.Blur + 1);
    }

    [Fact]
    public void A_door_found_open_does_not_move_somebody_whom_another_guard_has_seen_since()
    {
        // One of ours opens a door in the screen from behind it. A second guard, looking the other way, finds it so later.
        var site = Plans.Empty(60, new Wall("n", new(12, -30), new(12, -0.7), 2.5), new Wall("s", new(12, 0.7), new(12, 5), 2.5), new Wall("far", new(3, -30), new(3, -2.5), 2.5)) with
        {
            Doors = new[] { new Door("d", new(12, -0.7), new(12, 0.7)) },
        };
        var battle = Behind(Side.Player, known: true, site, Rosters.Theirs(new(-20, 0), 270, alertness: Alertness.Alert, name: "Second"));
        Do(battle, new MoveOrder(battle.Field.Nearest(new(13, 0))!.Value));
        Do(battle, new DoorOrder("d"));
        var seen = battle.View(Side.Hostile).ContactOn(1)!;
        CombatTests.Until(battle, 2);
        var before = battle.View(Side.Hostile).ContactOn(1)!;
        Do(battle, new TurnOrder(90));
        Assert.True(battle.View(Side.Hostile).Field.IsOpen("d"));
        var after = battle.View(Side.Hostile).ContactOn(1)!;
        Assert.NotEqual(LearnedBy.Sign, after.How);
        if (!after.InView) Same(before, after);
        Assert.NotNull(seen);
    }

    [Fact]
    public void The_switch_tells_the_nearest_guard_where_the_hand_was_and_the_siren_tells_the_squad_nothing_of_who_raised_it()
    {
        Site With(Place place) => Plans.Empty(60, Screen) with { Places = new[] { place } };
        var battle = Behind(Side.Player, known: false, With(new Place("switch", PlaceKind.Power, new(17, 1))));
        Do(battle, new UseOrder("switch"));
        var contact = battle.View(Side.Hostile).ContactOn(1)!;
        Assert.InRange(Off(battle, contact.Place, battle.Everyone[1].Hex), 0, battle.Rules.Mission.Reach + 1);

        battle = Behind(Side.Hostile, known: true, With(new Place("panel", PlaceKind.Alarm, new(17, 1))));
        var before = battle.View(Side.Player).ContactOn(1)!;
        Do(battle, new UseOrder("panel"));
        Same(before, battle.View(Side.Player).ContactOn(1));
        var alarm = battle.View(Side.Player).EventsFrom(0).OfType<AlarmRaised>().Single();
        Assert.Equal((null, null), (alarm.PanelId, alarm.By));
    }

    [Fact]
    public void A_body_come_upon_says_nothing_of_a_killer_who_was_seen_going_away_after_it()
    {
        // The finder stands behind a screen. A mate sees the guard put the third man down and go behind a second screen, and then that he is not at its corner any more.
        var site = Plans.Empty(60, new Wall("near", new(3, -12), new(3, 12), 2.5), new Wall("far", new(30, -6), new(30, 8), 2.5), new Wall("last", new(36, -2), new(36, 20), 2.5));
        var battle = new Battle(site, new[]
        {
            Rosters.Ours(new(0, 0), 90, name: "Finder"), Rosters.Ours(new(20, 15), 180, name: "Mate"), Rosters.Ours(new(20, 0), 90, name: "Victim") with { Stats = new SoldierStats { HitPoints = 1 } },
            Rosters.Theirs(new(23, 0), 270, alertness: Alertness.Combat),
        }, 1);
        for (var turn = 0; turn < 6 && battle.Everyone[2].InPlay; turn++)
        {
            CombatTests.Turn(battle, 3);
            while (battle.Everyone[2].InPlay && battle.Active?.Id == 3 && battle.Plan(new FireOrder(2, "Snap")).Allowed) Do(battle, new FireOrder(2, "Snap"));
        }

        Assert.True(battle.Everyone[2].Down && battle.Everyone[3].InPlay);
        CombatTests.Turn(battle, 3);
        Do(battle, new MoveOrder(battle.Field.Nearest(new(33, -1))!.Value, Gait.Run));
        CombatTests.Until(battle, 3);
        Do(battle, new MoveOrder(battle.Field.Nearest(new(38, 2))!.Value, Gait.Run));
        CombatTests.Until(battle, 0);
        var last = battle.View(Side.Player).ContactOn(3)!;
        Assert.False(last.InView);

        // The mate goes to where he sees that place, and not the guard: there is nobody.
        CombatTests.Turn(battle, 1);
        var (guard, field) = (battle.Everyone[3].Hex, battle.Field);
        var look = battle.View(Side.Player).Reach(battle.Everyone[1], Gait.Run).All.Select(r => r.Hex)
            .First(h => field.Exposure(h, Stance.Standing, last.Place, Stance.Standing, true) > 0.9 && field.Exposure(h, Stance.Standing, guard, Stance.Standing, true, true) < 0.01);
        Do(battle, new MoveOrder(look, Gait.Run));
        Assert.Null(battle.View(Side.Player).ContactOn(3));
        CombatTests.Turn(battle, 0);

        Do(battle, new MoveOrder(battle.Field.Nearest(new(2, -13))!.Value, Gait.Run));
        CombatTests.Until(battle, 0);
        Do(battle, new MoveOrder(battle.Field.Nearest(new(6, -11))!.Value, Gait.Run));
        Assert.True(battle.SawFall(0, 2), "he never came upon him");
        Assert.DoesNotContain(battle.Log, e => e is ContactChanged { Contact.How: LearnedBy.Body });
    }

    [Fact]
    public void Where_a_watched_guard_will_look_next_is_where_he_looks()
    {
        var (told, turned) = (0, 0);
        for (var seed = 1; seed <= 4; seed++)
        {
            // Two of ours lie far off and watch a sentry, who has nothing to do all night.
            var roster = new[] { Rosters.Ours(new(-30, 0), 90, name: "One") with { Stance = Stance.Crouching }, Rosters.Ours(new(0, 30), 0, name: "Two") with { Stance = Stance.Crouching }, Rosters.Theirs(new(0, 0), 45, alertness: Alertness.Relaxed) with { Role = Role.Sentry } };
            var battle = new Battle(Plans.Empty(36), roster, seed);
            var mind = new Hexcom.Rules.Minds.HostileMind(seed);
            Assert.Null(battle.View(Side.Player).LooksNext(2));
            double? next = null;
            for (var round = 0; round < 12; round++)
            {
                var before = battle.Everyone[2].Facing;
                battle.Commit(new EndTurnOrder());
                for (var orders = 0; battle.Turn == Side.Hostile; orders++)
                {
                    Assert.True(orders < 30);
                    if (battle.Window is not null) QuietTests.Settle(battle);
                    else battle.Commit(mind.Decide(battle.View(Side.Hostile), battle.Active!));
                }

                Assert.True(battle.Everyone[2].Alertness == Alertness.Relaxed);
                if (next is { } said)
                {
                    told++;
                    if (Bearing.Apart(before, said) > 20) turned++;
                    Assert.InRange(Bearing.Apart(said, battle.Everyone[2].Facing), 0, 10.1);
                }

                next = battle.View(Side.Player).LooksNext(2);
                Assert.True(next is null == battle.View(Side.Player).MayTurnRound(2), $"{seed} {round} {next} {battle.View(Side.Player).ContactOn(2)}");
                Assert.Null(battle.View(Side.Hostile).LooksNext(2));
            }
        }

        Assert.True(told > 30 && turned > 10, $"{told} {turned}");
    }
}

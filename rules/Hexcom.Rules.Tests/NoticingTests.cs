using System;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;
using Xunit.Abstractions;

namespace Hexcom.Rules.Tests;

/// <summary>The feel to aim for: how long somebody has before he is noticed.</summary>
public class NoticingTests
{
    private readonly ITestOutputHelper _out;

    public NoticingTests(ITestOutputHelper output) => _out = output;

    /// <summary>Metres walked before the watcher's idea of the walker reaches a rung, or null if it never does.</summary>
    private double? WalksBefore(Rung rung, Point from, Point to, Point watcher, double facing, Alertness alertness, Gait gait = Gait.Walk)
    {
        var battle = new Battle(Plans.Empty(60), new[] { Rosters.Ours(from), Rosters.Theirs(watcher, facing, alertness: alertness) }, 1);
        battle.Commit(new MoveOrder(battle.Field.Nearest(to)!.Value, gait));
        while (battle.Phase == Phase.Reaction)
            foreach (var o in battle.Window!.Open.ToList()) battle.Answer(o.Reactor, o.Options.First(x => x.Action == ReactionAction.Hold));

        var walked = 0.0;
        foreach (var e in battle.Log)
        {
            if (e is Stepped { Soldier: 0 } s) walked += s.FromSpot.DistanceTo(s.ToSpot);
            if (e is ContactChanged c && c.Observer == 1 && c.Contact.Rung >= rung)
            {
                _out.WriteLine($"{rung} after {walked:F1} m, by {c.Contact.How}");
                return walked;
            }
        }

        _out.WriteLine($"never {rung} in {walked:F1} m");
        return null;
    }

    [Fact]
    public void A_relaxed_guard_lets_a_man_cross_ten_to_fifteen_metres_in_front_of_him_at_thirty_metres()
        => Assert.InRange(WalksBefore(Rung.Suspicious, new(0, -7), new(0, 7), new(30, 0), 270, Alertness.Relaxed)!.Value, 10, 15);

    [Fact]
    public void Crouching_he_may_cross_the_whole_of_it()
        => Assert.Null(WalksBefore(Rung.Suspicious, new(0, -5), new(0, 5), new(30, 0), 270, Alertness.Relaxed, Gait.Crouched));

    [Fact]
    public void At_eight_metres_and_facing_him_the_guard_is_after_him_within_a_few_strides_and_at_five_has_him()
    {
        Assert.InRange(WalksBefore(Rung.Searching, new(0, -5), new(0, 5), new(8, 0), 270, Alertness.Relaxed)!.Value, 2, 5);
        Assert.Null(WalksBefore(Rung.Alerted, new(0, -5), new(0, 5), new(8, 0), 270, Alertness.Relaxed));
        Assert.InRange(WalksBefore(Rung.Alerted, new(0, -5), new(0, 5), new(5, 0), 270, Alertness.Relaxed)!.Value, 1, 5);
    }

    [Fact]
    public void From_behind_he_notices_nothing_until_the_other_is_nearly_on_him()
    {
        var walked = WalksBefore(Rung.Suspicious, new(0, 0), new(14, 0), new(15, 0), 90, Alertness.Relaxed)!.Value;
        Assert.InRange(15 - walked, 1, 4);
    }

    [Fact]
    public void Crouching_a_man_can_come_within_arms_reach_and_a_half_behind_him()
        => Assert.Null(WalksBefore(Rung.Suspicious, new(5, 0), new(12.5, 0), new(15, 0), 90, Alertness.Relaxed, Gait.Crouched));

    /// <summary>Jeff: "Can't see a unit right beside me unless I turn toward him."</summary>
    [Theory]
    [InlineData(-2, 0, true)]
    [InlineData(-3, 1.5, true)]
    [InlineData(0, 1.8, true)]
    [InlineData(-8, 0, false)]
    public void Somebody_alert_knows_of_a_man_right_beside_or_behind_him_without_turning(double x, double z, bool sees)
    {
        var battle = new Battle(Plans.Empty(60), new[] { Rosters.Ours(new(0, 0), 90), Rosters.Theirs(new(x, z), 270) }, 1);
        battle.Commit(new EndTurnOrder());
        Assert.Equal(sees, battle.View(Side.Player).ContactOn(1) is { InView: true });
    }

    [Fact]
    public void And_does_not_lose_him_by_turning_his_back_at_arms_length()
    {
        var battle = new Battle(Plans.Empty(60), new[] { Rosters.Ours(new(0, 0), 90), Rosters.Theirs(new(2, 0), 90) }, 1);
        battle.Commit(new TurnOrder(91));
        Assert.True(battle.View(Side.Player).ContactOn(1) is { InView: true });
        battle.Commit(new TurnOrder(270));
        Assert.True(battle.View(Side.Player).ContactOn(1) is { InView: true });
    }

    [Fact]
    public void A_soldier_in_combat_sees_a_man_in_the_open_at_forty_metres_at_once()
        => Assert.InRange(WalksBefore(Rung.Alerted, new(0, -7), new(0, 7), new(40, 0), 270, Alertness.Combat)!.Value, 0, 3);

    [Fact]
    public void An_alert_man_takes_a_little_longer()
        => Assert.InRange(WalksBefore(Rung.Alerted, new(0, -7), new(0, 7), new(40, 0), 270, Alertness.Alert)!.Value, 4, 12);

    [Fact]
    public void Seeing_is_not_being_seen()
    {
        // The point of the whole thing: an alert squad has the bored guard long before he has them.
        var battle = Rosters.Duel(30);
        battle.Commit(new EndTurnOrder());
        Assert.True(battle.View(Side.Player).ContactOn(1) is { InView: true });
        Assert.Null(battle.View(Side.Hostile).ContactOn(0));

        var mind = battle.View(Side.Player).ContactOn(1)!.Mind;
        Assert.Equal(Rung.Unaware, mind.Noticed);
        Assert.Equal(Role.Sentry, mind.Role);
    }

    [Fact]
    public void Certainty_fades_when_nothing_confirms_it_and_he_never_relaxes_again()
    {
        var wall = new Wall("w", new Point(12, 2), new Point(12, 30), 3);
        var battle = new Battle(Plans.Empty(60, wall), new[] { Rosters.Ours(new(0, -4)), Rosters.Theirs(new(20, 0), 270, alertness: Alertness.Combat) }, 1);
        battle.Commit(new MoveOrder(battle.Field.Nearest(new(5, 8))!.Value));
        battle.AnswerSuggested();
        battle.Commit(new EndTurnOrder());
        double last = 1000;
        for (var i = 0; i < 24 && battle.Phase != Phase.Over; i++)
        {
            if (battle.Active!.Side == Side.Hostile && battle.View(Side.Hostile).ContactOn(0) is { InView: false } c)
            {
                Assert.True(c.Certainty <= last);
                last = c.Certainty;
            }

            battle.Commit(new EndTurnOrder());
        }

        Assert.True(last < 60, $"still {last}");
        Assert.Equal(Alertness.Wary, battle.Everyone[1].Alertness);
    }

    [Fact]
    public void A_kinetic_shot_tells_a_man_not_far_off_roughly_where_and_an_energy_shot_tells_him_nothing()
    {
        foreach (var (weapon, wakes) in new[] { (Armoury.AutoRifle, true), (Armoury.Carbine, false) })
        {
            var wall = new Wall("w", new Point(-20, -10), new Point(50, -10), 4);
            var battle = new Battle(Plans.Empty(60, wall), new[]
            {
                Rosters.Ours(new(0, 0), weapon: weapon), Rosters.Theirs(new(12, 0), 90), Rosters.Theirs(new(12, -28), 0, name: "Not far"),
            }, 3);
            battle.Commit(new TurnOrder(91));
            battle.Commit(new EndTurnOrder());
            while (battle.Active!.Side == Side.Hostile) battle.Commit(new EndTurnOrder());
            var shot = battle.Commit(new FireOrder(1, "Standard"));
            Assert.True(shot.Allowed, shot.Refusal);
            while (battle.Window is { } w) battle.Answer(1, w.Offers[0].Options.Single(o => o.Action == ReactionAction.Hold));

            var far = battle.View(Side.Hostile).ContactsOf(2);
            if (!wakes) Assert.Empty(far);
            else
            {
                Assert.Equal(LearnedBy.Sound, Assert.Single(far).How);
                Assert.InRange(far[0].Blur, 3, 5);
                Assert.Equal(Rung.Searching, far[0].Rung);
                Assert.True(battle.Everyone[2].Alertness >= Alertness.Alert);
            }
        }
    }

    [Fact]
    public void Shooting_a_long_way_off_makes_a_man_wary_and_gives_him_a_direction_but_not_a_target()
    {
        var wall = new Wall("w", new Point(-20, -10), new Point(50, -10), 4);
        var battle = new Battle(Plans.Empty(60, wall), new[]
        {
            Rosters.Ours(new(0, 0), weapon: Armoury.AutoRifle), Rosters.Theirs(new(12, 0), 90), Rosters.Theirs(new(20, -55), 0, name: "Far"),
        }, 3);
        battle.Commit(new EndTurnOrder());
        while (battle.Active!.Side == Side.Hostile) battle.Commit(new EndTurnOrder());
        Assert.True(battle.Commit(new FireOrder(1)).Allowed);
        while (battle.Window is { } w) battle.Answer(1, w.Offers[0].Options.Single(o => o.Action == ReactionAction.Hold));

        var heard = Assert.Single(battle.View(Side.Hostile).ContactsOf(2));
        Assert.Equal((LearnedBy.Sound, Rung.Suspicious), (heard.How, heard.Rung));
        Assert.True(heard.Blur > 12);
        Assert.Equal(Alertness.Wary, battle.Everyone[2].Alertness);
    }

    [Fact]
    public void Word_reaches_the_whole_side_by_radio_as_a_rough_place_nobody_can_shoot_at()
    {
        var wall = new Wall("w", new Point(-20, -10), new Point(50, -10), 4);
        var battle = new Battle(Plans.Empty(60, wall), new[]
        {
            Rosters.Ours(new(0, 0), alertness: Alertness.Relaxed), Rosters.Theirs(new(20, 0), 270, alertness: Alertness.Combat), Rosters.Theirs(new(20, -40), 180, name: "Far"),
        }, 1);
        battle.Commit(new EndTurnOrder());
        while (battle.Active!.Id != 1) battle.Commit(new EndTurnOrder());
        battle.Commit(new EndTurnOrder());

        var told = Assert.Single(battle.View(Side.Hostile).ContactsOf(2));
        Assert.Equal(LearnedBy.Told, told.How);
        Assert.InRange(told.Certainty, 25, 74);
        Assert.Contains(battle.Log, e => e is WordPassed { Channel: Channel.Radio, Caller: 1 });
        while (battle.Active!.Id != 2) battle.Commit(new EndTurnOrder());
        Assert.Equal("He cannot see him", battle.Plan(new FireOrder(0)).Refusal);
    }

    [Fact]
    public void Finding_one_of_his_own_dead_wakes_a_man_up()
    {
        var battle = new Battle(Plans.Empty(60), new[]
        {
            Rosters.Ours(new(0, 0), weapon: Armoury.Carbine), Rosters.Theirs(new(1.7, 0), 90) with { Stats = new SoldierStats { Initiative = 5, HitPoints = 5 } },
            Rosters.Theirs(new(30, 0), 270, name: "Other") with { Stats = new SoldierStats { Initiative = 1 } },
        }, 1);
        battle.Commit(new TurnOrder(92));
        Assert.True(battle.Commit(new FireOrder(1, "Snap")).Allowed);
        battle.AnswerSuggested();
        Assert.True(battle.Everyone[1].Down);
        while (battle.Active!.Id != 2) battle.Commit(new EndTurnOrder());
        battle.Commit(new EndTurnOrder());
        Assert.True(battle.Everyone[2].Alertness >= Alertness.Alert);
    }

    [Fact]
    public void Planning_a_walk_names_the_guards_who_would_see_it()
    {
        var battle = Rosters.Duel(12, theyFace: 270);
        battle.Commit(new TurnOrder(91));
        battle.Commit(new EndTurnOrder());
        while (battle.Active!.Side == Side.Hostile) battle.Commit(new EndTurnOrder());

        var before = battle.Log.Count;
        var walk = battle.Plan(new MoveOrder(battle.Field.Nearest(new(0, 7))!.Value));
        var witness = Assert.Single(walk.Witnesses);
        Assert.True(witness.Sees && witness.After > witness.Before);
        Assert.Equal(before, battle.Log.Count);
    }

    [Fact]
    public void Old_news_is_not_worth_the_radio_and_is_old_at_the_other_end_when_somebody_insists()
    {
        // He points somebody out to a friend who cannot see the man, then turns his back for some rounds.
        var battle = new Battle(Plans.Empty(60, new Wall("w", new Point(2, 3), new Point(2, 40), 3)), new[]
        {
            Rosters.Ours(new(0, 0), 90, initiative: 40), Rosters.Ours(new(0, 6), 0, initiative: 20, name: "Friend"), Rosters.Theirs(new(20, 0), 90),
        }, 1, Rosters.FeetOnly);
        foreach (var look in new[] { 145, 35, 145, 35, 145 }) battle.Commit(new TurnOrder(look));
        Assert.Contains(battle.Log, e => e is WordPassed { Caller: 0, Channel: Channel.Hand });
        battle.Commit(new TurnOrder(270));
        while (battle.Round < 5 || battle.Active!.Id != 0) battle.Commit(new EndTurnOrder());

        Assert.DoesNotContain(battle.Log, e => e is WordPassed { Channel: Channel.Radio });
        Assert.Equal(100, battle.Everyone[0].Ap);

        var seen = battle.View(Side.Player).ContactsOf(0).Single();
        Assert.True(seen.RoundsOld >= 3);
        Assert.True(battle.Commit(new CallOrder(Channel.Radio)).Allowed);
        var told = battle.View(Side.Player).ContactsOf(1).Single();
        Assert.Equal(LearnedBy.Told, told.How);
        Assert.Equal(seen.RoundsOld, told.RoundsOld);
    }

    [Fact]
    public void A_man_last_seen_in_a_fight_is_not_taken_for_unaware_once_he_is_out_of_sight()
    {
        var battle = new Battle(Plans.Empty(60), new[] { Rosters.Ours(new(0, 0)), Rosters.Theirs(new(20, 0), 270, alertness: Alertness.Combat) }, 1, Rosters.FeetOnly);
        while (battle.Round < 2 || battle.Active!.Id != 0) Pass();
        battle.Commit(new TurnOrder(91));
        Assert.Equal(Alertness.Combat, battle.View(Side.Player).ContactOn(1)!.Mind.Alertness);
        battle.Commit(new TurnOrder(270));
        Assert.Null(battle.View(Side.Player).ContactOn(1)!.Mind.Alertness);

        var plan = battle.Plan(new MoveOrder(battle.Field.Nearest(new(0, 5))!.Value));
        Assert.All(plan.Witnesses, w => Assert.True(w.Before >= Rung.Searching));

        void Pass()
        {
            while (battle.Window is { } window) battle.Answer(window.Open.First().Reactor, window.Open.First().Options.First(o => o.Action == ReactionAction.Hold));
            battle.Commit(new EndTurnOrder());
        }
    }

    [Theory]
    [InlineData(90, true)]
    [InlineData(270, false)]
    public void A_guard_calling_in_plain_view_is_seen_to_call_and_no_more(double weFace, bool seen)
    {
        // The guard knows of one of ours and has a friend far off to tell; another of ours is watching him, or is not.
        var battle = new Battle(Plans.Empty(60, new Wall("w", new Point(30, -40), new Point(30, 40), 3)), new[]
        {
            Rosters.Ours(new(0, 0), weFace, initiative: 40), Rosters.Theirs(new(20, 0), 270, alertness: Alertness.Combat, initiative: 20), Rosters.Theirs(new(45, 0), 90, name: "Away"),
        }, 1);
        while (battle.Round < 3 && !battle.Log.Any(e => e is WordPassed { Caller: 1, Channel: Channel.Radio }))
        {
            while (battle.Window is { } window) battle.Answer(window.Open.First().Reactor, window.Open.First().Options.First(o => o.Action == ReactionAction.Hold));
            battle.Commit(new EndTurnOrder());
        }

        Assert.Contains(battle.Log, e => e is WordPassed { Caller: 1, Channel: Channel.Radio });
        var ours = battle.View(Side.Player).EventsFrom(0).ToList();
        Assert.DoesNotContain(ours, e => e is WordPassed);
        Assert.Equal(seen, ours.Any(e => e is SeenCalling { Caller: 1, Channel: Channel.Radio }));
        Assert.DoesNotContain(battle.View(Side.Hostile).EventsFrom(0), e => e is SeenCalling);
    }

    /// <summary>One of ours sees a guard at his post, turns his back and lets the rounds go by until the guard is no contact of anybody's.</summary>
    private static Battle Forgotten(bool leaves)
    {
        var battle = new Battle(Plans.Empty(60, new Wall("w", new Point(22, -8), new Point(22, 8), 3)), new[] { Rosters.Ours(new(0, 0), 90), Rosters.Theirs(new(18, 0), 90) }, 1, Rosters.FeetOnly);
        foreach (var look in new[] { 145, 35, 145, 35, 270 }) battle.Commit(new TurnOrder(look));
        Assert.True(battle.View(Side.Player).ContactOn(1)!.Identified);
        Assert.Empty(battle.View(Side.Player).Remembered);
        while (battle.Active!.Side == Side.Player || battle.View(Side.Player).ContactOn(1) is not null)
        {
            if (leaves && battle.Active.Id == 1 && battle.Field.Nearest(new(26, -4)) is { } away && battle.Active.Hex != away) battle.Commit(new MoveOrder(away, Gait.Run));
            battle.AnswerSuggested();
            battle.Commit(new EndTurnOrder());
            Assert.True(battle.Round < 20);
        }

        while (battle.Active!.Side == Side.Hostile) battle.Commit(new EndTurnOrder());
        return battle;
    }

    [Fact]
    public void A_guard_lost_track_of_is_remembered_at_his_post_and_a_plan_still_warns_of_him()
    {
        var battle = Forgotten(leaves: false);
        var view = battle.View(Side.Player);
        Assert.Empty(view.Contacts);
        var mark = Assert.Single(view.Remembered);
        Assert.Equal((battle.Everyone[1].Hex, false), (mark.Place, mark.InView));
        Assert.True(mark.RoundsOld > 3);
        Assert.Single(view.Report(battle.Active!.Hex, Stance.Standing).Lines);

        // Close past him he would be heard, if he is still there.
        var plan = battle.Plan(new MoveOrder(battle.Field.Nearest(new(15, 1))!.Value, Gait.Run));
        Assert.True(plan.Allowed, plan.Refusal);
        Assert.True(Assert.Single(plan.Witnesses).FromMemory);
    }

    /// <summary>What was heard at a place says nothing more to somebody who has it before his eyes; round a corner, behind him or far off he has not.</summary>
    [Fact]
    public void A_place_is_before_his_eyes_only_near_in_front_and_in_the_open()
    {
        var battle = new Battle(Plans.Empty(60, new Wall("w", new Point(4, 3), new Point(4, 12), 3)), new[] { Rosters.Ours(new(0, 0), 90), Rosters.Theirs(new(28, 0), 90) }, 1, Rosters.FeetOnly);
        var view = battle.View(Side.Player);
        bool Before(double x, double z, double blur = 1.3) => view.HasBeforeThem(battle.Field.Nearest(new(x, z))!.Value, blur);
        Assert.True(Before(5, 0));
        Assert.True(Before(0, 0));
        Assert.False(Before(-5, 0));
        Assert.False(Before(24, 0));
        Assert.False(Before(8, 7));
        battle.Commit(new TurnOrder(270));
        Assert.False(Before(5, 0));
        Assert.True(Before(-5, 0));
    }

    [Fact]
    public void He_is_forgotten_once_somebody_has_seen_his_post_empty()
    {
        var battle = Forgotten(leaves: true);
        var view = battle.View(Side.Player);
        Assert.Single(view.Remembered);
        foreach (var look in new[] { 90, 145, 35, 145, 35, 145, 35 }) battle.Commit(new TurnOrder(look));
        battle.Commit(new EndTurnOrder());
        Assert.Empty(view.Remembered);
        Assert.Empty(view.Contacts);
    }

    // ---- believing one's eyes, and looking out of the light ----

    [Theory]
    [InlineData(14, Alertness.Relaxed, false)]
    [InlineData(14, Alertness.Wary, true)]
    [InlineData(5, Alertness.Relaxed, true)]
    public void A_relaxed_man_only_wonders_the_first_turn_unless_it_is_right_in_front_of_him(double metres, Alertness awake, bool sure)
    {
        // Back and forth before his eyes for a whole turn.
        var battle = new Battle(Plans.Empty(60), new[] { Rosters.Ours(new(0, -3)), Rosters.Theirs(new(metres, 0), 270, alertness: awake) }, 1);
        for (var i = 0; i < 3; i++)
        {
            battle.Commit(new MoveOrder(battle.Field.Nearest(new(0, i % 2 == 0 ? 3 : -3))!.Value));
            battle.AnswerSuggested();
        }

        var contact = Assert.Single(battle.View(Side.Hostile).ContactsOf(1));
        if (sure) Assert.True(contact.Rung >= Rung.Alerted);
        else Assert.Equal(Rung.Searching, contact.Rung);

        battle.Commit(new EndTurnOrder());
        while (battle.Active!.Side == Side.Hostile) battle.Commit(new EndTurnOrder());
        Assert.True(battle.View(Side.Hostile).ContactsOf(1).Single().Rung >= Rung.Alerted);
    }

    [Fact]
    public void A_shot_at_him_he_believes_at_once()
    {
        var battle = Rosters.Duel(14, theyFace: 90);
        foreach (var look in new[] { 145, 35, 145, 35 }) battle.Commit(new TurnOrder(look));
        Assert.True(battle.Commit(new FireOrder(1, "Snap")).Allowed);
        Assert.True(battle.View(Side.Hostile).ContactsOf(1).Single().Rung >= Rung.Alerted);
    }

    [Fact]
    public void Out_of_a_lit_room_he_sees_half_as_well_and_the_plan_gives_that_as_the_reason_until_the_lights_go()
    {
        // A guard in an open-fronted shed with a lamp in it.
        double Sure(bool lamp, bool cut, out Witness? witness)
        {
            var site = Plans.Empty(60) with
            {
                Buildings = new[] { new Building("shed", "Shed", new Point[] { new(18, -4), new(24, -4), new(24, 4), new(18, 4) }, 3) },
                Lamps = lamp ? new[] { new Lamp("in", new Point(21, 0), 2.6, 6) } : System.Array.Empty<Lamp>(),
                Places = new[] { new Place("switch", PlaceKind.Power, new Point(0, -3)) },
            };
            var battle = new Battle(site, new[] { Rosters.Ours(new(0, -3)), Rosters.Theirs(new(20, 0), 270, alertness: Alertness.Wary) }, 1);
            foreach (var look in new[] { 145, 35, 145 }) battle.Commit(new TurnOrder(look));
            if (cut) Assert.True(battle.Commit(new UseOrder("switch")).Allowed);
            battle.Commit(new EndTurnOrder());
            battle.Commit(new TurnOrder(280));
            battle.Commit(new EndTurnOrder());
            var before = battle.View(Side.Hostile).ContactsOf(1).Single().Certainty;
            var plan = battle.Plan(new MoveOrder(battle.Field.Nearest(new(0, -1))!.Value));
            witness = plan.Witnesses.FirstOrDefault();
            return before;
        }

        double dark = Sure(false, false, out var plain), lit = Sure(true, false, out var dazzled);
        Assert.True(lit < dark * 0.6, $"{lit} against {dark}");
        Assert.True(dazzled is { FromLitRoom: true } && plain is not { FromLitRoom: true });
        Sure(true, true, out var after);
        Assert.False(after is { FromLitRoom: true });
    }

    /// <summary>
    /// One of ours or theirs, up and about, who has made out a man standing in the open 26 m to the east and then turned some way. The other never looks.
    /// </summary>
    private static Battle Turned(Side by, double facing, Alertness awake = Alertness.Alert, params Wall[] walls)
    {
        RosterEntry me = by == Side.Player ? Rosters.Ours(new(0, 0), 90, alertness: awake, initiative: 40) : Rosters.Theirs(new(0, 0), 90, alertness: awake, initiative: 40);
        RosterEntry him = by == Side.Player ? Rosters.Theirs(new(26, 0), 90) : Rosters.Ours(new(26, 0), 90, initiative: 1);
        var battle = new Battle(Plans.Empty(60, walls), new[] { me, him with { Stats = him.Stats with { Perception = 0 } } }, 1);
        for (var i = 0; i < 40 && battle.View(by).ContactOn(1) is not { InView: true }; i++)
            if (!battle.Commit(new TurnOrder(i % 2 == 0 ? 145 : 35)).Allowed) CombatTests.Until(battle, 0);
        Assert.True(battle.View(by).ContactOn(1) is { InView: true });
        CombatTests.Until(battle, 0);
        battle.Commit(new TurnOrder(facing));
        return battle;
    }

    [Theory]
    [InlineData(Side.Player)]
    [InlineData(Side.Hostile)]
    public void Somebody_awake_keeps_a_man_in_the_open_in_view_whichever_way_his_feet_point(Side by)
    {
        foreach (var facing in new[] { 145.0, 185, 200, 215, 270, 330 })
        {
            var battle = Turned(by, facing);
            Assert.True(battle.View(by).ContactOn(1) is { InView: true }, $"facing {facing}");
            CombatTests.Until(battle, 0);
            Assert.True(battle.View(by).ContactOn(1) is { InView: true, RoundsOld: 0 }, $"facing {facing}, a round later");
        }
    }

    [Fact]
    public void Behind_his_back_a_man_who_gets_out_of_the_line_is_lost_and_has_to_be_found_again()
    {
        // The other walks behind a wall and out again at its far end.
        var battle = Turned(Side.Player, 270, Alertness.Alert, new Wall("w", new(23, 2), new(23, 9), 3));
        battle.Commit(new EndTurnOrder());
        battle.Commit(new MoveOrder(battle.Field.Nearest(new(26, 5))!.Value));
        var lost = battle.View(Side.Player).ContactOn(1)!;
        Assert.Equal((false, "behind the wall"), (lost.InView, lost.Lost));
        battle.Commit(new MoveOrder(battle.Field.Nearest(new(26, 12))!.Value));
        Assert.True(battle.View(Side.Player).ContactOn(1) is { InView: false });
        Assert.True(battle.Everyone[0].Hex.Point().DistanceTo(battle.Everyone[1].Hex.Point()) < 40);

        CombatTests.Until(battle, 0);
        battle.Commit(new TurnOrder(90));
        Assert.True(battle.View(Side.Player).ContactOn(1) is { InView: true, Lost: null });
    }

    [Theory]
    [InlineData(Alertness.Alert, 60, true, Rung.Alerted)]
    [InlineData(Alertness.Alert, 115, true, Rung.Alerted)]
    [InlineData(Alertness.Alert, 180, false, Rung.Suspicious)]
    [InlineData(Alertness.Wary, 180, false, Rung.Unaware)]
    [InlineData(Alertness.Relaxed, 180, false, Rung.Unaware)]
    public void A_new_man_in_the_open_is_soon_made_out_by_somebody_awake_and_behind_him_no_more_than_heard_to_stir(Alertness awake, double off, bool inView, Rung rung)
    {
        // He comes into the open 25 m off while the guard stands where he is.
        var battle = new Battle(Plans.Empty(60, new Wall("w", new(22, -9), new(22, 1), 3)), new[]
        {
            Rosters.Ours(new(25, -3), 180, initiative: 40), Rosters.Theirs(new(0, 0), 90 + off, alertness: awake),
        }, 1);
        Assert.Null(battle.View(Side.Hostile).ContactOn(0));
        Assert.True(battle.Commit(new MoveOrder(battle.Field.Nearest(new(25, 11))!.Value)).Allowed);
        var contact = battle.View(Side.Hostile).ContactOn(0);
        Assert.Equal((inView, rung), (contact?.InView ?? false, contact?.Rung ?? Rung.Unaware));
        if (rung == Rung.Suspicious) Assert.Null(contact!.Heading);
    }

    [Fact]
    public void To_shoot_at_somebody_behind_him_he_turns_and_pays_for_it()
    {
        int Cost(double facing, out Battle battle)
        {
            battle = Turned(Side.Player, facing);
            CombatTests.Until(battle, 0);
            var plan = battle.Plan(new FireOrder(1, "Snap"));
            Assert.True(plan.Allowed, plan.Refusal);
            return plan.Cost;
        }

        int ahead = Cost(90, out _), aside = Cost(200, out _), behind = Cost(270, out var last);
        Assert.Equal(ahead, aside);
        Assert.Equal(ahead + last.Plan(new TurnOrder(90)).Cost, behind);
        last.Commit(new FireOrder(1, "Snap"));
        Assert.InRange(Bearing.Apart(90, last.Everyone[0].Facing), 0, 2);
        Assert.Equal(100 - behind, last.Everyone[0].Ap);
    }

    /// <summary>One of each side 32 m apart, until the one who looks has only noticed that something moved.</summary>
    private static Battle OnlyGlimpsed(Side by, double facing, Stance stance = Stance.Standing, int seed = 1, int more = 0)
    {
        RosterEntry ours = Rosters.Ours(new(0, 0), 90, initiative: 40), theirs = Rosters.Theirs(new(32, 0), 270, alertness: Alertness.Wary);
        if (by == Side.Player) theirs = theirs with { Facing = facing, Stance = stance, Alertness = Alertness.Relaxed, Stats = theirs.Stats with { Perception = 0 } };
        else (ours, theirs) = (ours with { Facing = facing, Stance = stance, Stats = ours.Stats with { Perception = 0, Initiative = 1 } }, theirs with { Stats = theirs.Stats with { Initiative = 40 } });
        var battle = new Battle(Plans.Empty(60), new[] { ours, theirs }, seed, Rosters.FeetOnly);
        var (me, him) = by == Side.Player ? (0, 1) : (1, 0);
        if (battle.Active!.Id != me) CombatTests.Until(battle, me);
        for (var i = 0; i < 40 && battle.View(by).ContactOn(him) is null; i++) Look();
        for (var i = 0; i < more; i++) Look();
        Assert.Equal(Rung.Suspicious, battle.View(by).ContactOn(him)!.Rung);
        return battle;

        void Look()
        {
            var ahead = by == Side.Player ? 90 : 270;
            if (!battle.Commit(new TurnOrder(battle.Active!.Facing > ahead ? ahead - 50 : ahead + 50)).Allowed) CombatTests.Until(battle, me);
        }
    }

    [Theory]
    [InlineData(Side.Player)]
    [InlineData(Side.Hostile)]
    public void Something_that_only_moved_tells_neither_which_way_it_looks_nor_how_it_stands(Side by)
    {
        var views = new[] { (90.0, Stance.Standing), (270.0, Stance.Standing), (0.0, Stance.Standing), (270.0, Stance.Crouching) }
            .Select(of => OnlyGlimpsed(by, of.Item1, of.Item2).View(by)).ToList();
        foreach (var view in views)
        {
            var contact = Assert.Single(view.Contacts);
            Assert.Equal((null, false, Stance.Standing, false), (contact.Heading, contact.StanceKnown, contact.Stance, contact.Identified));
            Assert.InRange(contact.Blur, 1, 2.5);

            var line = Assert.Single(view.Report(new Point(by == Side.Player ? 3 : 29, 5).Hex(), Stance.Standing).Lines);
            Assert.True(line is { Watching: false, MayWatch: true, OfMe: > 0.5 });

            // How long it took to notice him is all that differs: a crouching man is harder to see.
            var (first, his) = (Assert.Single(views[0].Contacts), contact with { Certainty = 0, At = 0, RoundsOld = 0 });
            Assert.Equal(first with { Certainty = 0, At = 0, RoundsOld = 0 }, his);
            Assert.Equal(Told(views[0]), Told(view));
        }

        string Told(SideView view)
        {
            var hex = new Point(by == Side.Player ? 3 : 29, 5).Hex();
            var me = view.Own.Single();
            return string.Join("; ", view.Report(hex, Stance.Crouching).Lines.Select(l => l with { Enemy = null! }))
                   + view.ShotFrom(me, hex, Stance.Standing, 1 - me.Id, me.Weapon.Modes[0])!.Chance
                   + string.Join("; ", view.Plan(new MoveOrder(hex)).Witnesses);
        }
    }

    [Fact]
    public void Looking_again_at_something_that_moved_does_not_shift_its_mark_or_show_where_it_truly_is()
    {
        var off = 0;
        for (var seed = 1; seed <= 12; seed++)
        {
            var battle = OnlyGlimpsed(Side.Player, 90, seed: seed);
            Contact once = battle.View(Side.Player).ContactOn(1)!, again = OnlyGlimpsed(Side.Player, 90, seed: seed, more: 1).View(Side.Player).ContactOn(1)!;
            Assert.True(again.Certainty > once.Certainty, $"{once}\n{again}");
            Assert.Equal((once.Place, once.Blur), (again.Place, again.Blur));
            Assert.InRange(once.Place.Point().DistanceTo(battle.Everyone[1].Hex.Point()), 0, once.Blur + 0.01);
            if (once.Place != battle.Everyone[1].Hex) off++;
        }

        Assert.InRange(off, 6, 12);
    }

    [Fact]
    public void Somebody_out_of_sight_for_a_round_may_be_looking_anywhere()
    {
        var battle = new Battle(Plans.Empty(60), new[] { Rosters.Ours(new(0, 0), 90, initiative: 40), Rosters.Theirs(new(16, 0), 270) }, 1, Rosters.FeetOnly);
        foreach (var look in new[] { 145, 35, 145, 35 }) battle.Commit(new TurnOrder(look));
        Exposure Line() => battle.View(Side.Player).Report(new Point(0, 2).Hex(), Stance.Standing).Lines.Single();
        Assert.True(Line() is { Watching: true, MayWatch: false });

        battle.Commit(new TurnOrder(270));
        Assert.True(Line() is { Watching: true, MayWatch: false, Enemy.InView: false });
        CombatTests.Until(battle, 0);
        Assert.True(Line() is { Watching: false, MayWatch: true, Enemy.Heading: not null });
    }

    [Fact]
    public void The_side_has_a_man_where_the_last_to_see_him_had_him()
    {
        // Both of ours are as sure of him as can be. The first turns away; he walks on, and the second sees where he goes and then turns away too.
        var battle = new Battle(Plans.Empty(60), new[]
        {
            Rosters.Ours(new(0, 0), 90, initiative: 30), Rosters.Ours(new(0, 4), 90, initiative: 40, name: "Second"), Rosters.Theirs(new(16, -6), 180, initiative: 1),
        }, 1, Rosters.FeetOnly);
        foreach (var look in new[] { 145, 35, 145, 35, 145, 90 }) battle.Commit(new TurnOrder(look));
        battle.Commit(new EndTurnOrder());
        foreach (var look in new[] { 145, 35, 145, 35, 145, 35, 270 }) battle.Commit(new TurnOrder(look));
        battle.Commit(new EndTurnOrder());
        battle.Commit(new MoveOrder(battle.Field.Nearest(new(16, 4))!.Value));
        battle.AnswerSuggested();
        while (battle.Active!.Id != 1) battle.Commit(new EndTurnOrder());
        battle.Commit(new TurnOrder(270));

        var view = battle.View(Side.Player);
        Assert.False(view.ContactOn(2)!.InView);
        Contact first = view.ContactsOf(0).Single(), second = view.ContactsOf(1).Single();
        Assert.NotEqual(first.Place, second.Place);
        Assert.Equal(first.Certainty, second.Certainty);
        Assert.Equal((second.Place, second.Heading), (view.ContactOn(2)!.Place, view.ContactOn(2)!.Heading));
    }

    [Fact]
    public void A_guard_last_seen_looking_the_other_way_is_named_all_the_same_if_that_was_a_while_ago()
    {
        var battle = new Battle(Plans.Empty(60), new[] { Rosters.Ours(new(0, -3), 90), Rosters.Theirs(new(12, 0), 90) }, 1, Rosters.FeetOnly);
        foreach (var look in new[] { 145, 35, 145, 35 }) battle.Commit(new TurnOrder(look));
        var move = new MoveOrder(battle.Field.Nearest(new(0, 3))!.Value);
        Assert.DoesNotContain(battle.Plan(move).Witnesses, w => w.Sees);

        battle.Commit(new TurnOrder(270));
        while (battle.Round < 3 || battle.Active!.Id != 0) battle.Commit(new EndTurnOrder());
        var witness = Assert.Single(battle.Plan(move).Witnesses);
        Assert.True(witness is { Sees: true, IfLooking: true });
    }
}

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
        while (battle.Active!.Id != 1 && !battle.Choose(1)) battle.Commit(new EndTurnOrder());
        battle.Commit(new EndTurnOrder());

        var told = Assert.Single(battle.View(Side.Hostile).ContactsOf(2));
        Assert.Equal(LearnedBy.Told, told.How);
        Assert.InRange(told.Certainty, 25, 74);
        Assert.Contains(battle.Log, e => e is WordPassed { Channel: Channel.Radio, Caller: 1 });
        while (battle.Active!.Id != 2 && !battle.Choose(2)) battle.Commit(new EndTurnOrder());
        Assert.Equal("He cannot see him", battle.Plan(new FireOrder(0)).Refusal);
    }

    [Fact]
    public void Finding_one_of_his_own_dead_wakes_a_man_up()
    {
        var battle = new Battle(Plans.Empty(60), new[]
        {
            Rosters.Ours(new(0, 0), weapon: Armoury.Carbine), Rosters.Theirs(new(1.7, 0), 90) with { Stats = new SoldierStats { HitPoints = 5 } },
            Rosters.Theirs(new(30, 0), 270, name: "Other"),
        }, 1);
        battle.Commit(new TurnOrder(92));
        Assert.True(battle.Commit(new FireOrder(1, "Snap")).Allowed);
        battle.AnswerSuggested();
        Assert.True(battle.Everyone[1].Down);
        while (battle.Active!.Id != 2 && !battle.Choose(2)) battle.Commit(new EndTurnOrder());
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
            Rosters.Ours(new(0, 0), 90), Rosters.Ours(new(0, 6), 0, name: "Friend"), Rosters.Theirs(new(20, 0), 90),
        }, 1);
        foreach (var look in new[] { 145, 35, 145, 35, 145 }) battle.Commit(new TurnOrder(look));
        Assert.Contains(battle.Log, e => e is WordPassed { Caller: 0, Channel: Channel.Hand });
        battle.Commit(new TurnOrder(270));
        while (battle.Round < 5 || battle.Active!.Id != 0 && !battle.Choose(0)) battle.Commit(new EndTurnOrder());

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
        var battle = new Battle(Plans.Empty(60), new[] { Rosters.Ours(new(0, 0)), Rosters.Theirs(new(20, 0), 270, alertness: Alertness.Combat) }, 1);
        while (battle.Round < 2 || battle.Active!.Id != 0 && !battle.Choose(0)) Pass();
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
            Rosters.Ours(new(0, 0), weFace), Rosters.Theirs(new(20, 0), 270, alertness: Alertness.Combat), Rosters.Theirs(new(45, 0), 90, name: "Away"),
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
        var battle = new Battle(Plans.Empty(60, new Wall("w", new Point(22, -8), new Point(22, 8), 3)), new[] { Rosters.Ours(new(0, 0), 90), Rosters.Theirs(new(18, 0), 90) }, 1);
        foreach (var look in new[] { 145, 35, 145, 35, 270 }) battle.Commit(new TurnOrder(look));
        Assert.True(battle.View(Side.Player).ContactOn(1)!.Identified);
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

    // ---- believing one's eyes, and looking out of the light ----

    [Fact]
    public void A_shot_at_him_he_believes_at_once()
    {
        var battle = Rosters.Duel(14, theyFace: 90);
        foreach (var look in new[] { 145, 35, 145, 35 }) battle.Commit(new TurnOrder(look));
        Assert.True(battle.Commit(new FireOrder(1, "Snap")).Allowed);
        Assert.True(battle.View(Side.Hostile).ContactsOf(1).Single().Rung >= Rung.Alerted);
    }

    /// <summary>
    /// One of ours or theirs, up and about, who has made out a man standing in the open 26 m to the east and then turned some way. The other never looks.
    /// </summary>
    private static Battle Turned(Side by, double facing, Alertness awake = Alertness.Alert, params Wall[] walls)
    {
        RosterEntry me = by == Side.Player ? Rosters.Ours(new(0, 0), 90, alertness: awake) : Rosters.Theirs(new(0, 0), 90, alertness: awake);
        RosterEntry him = by == Side.Player ? Rosters.Theirs(new(26, 0), 90) : Rosters.Ours(new(26, 0), 90);
        var battle = new Battle(Plans.Empty(60, walls), new[] { me, him with { Stats = him.Stats with { Perception = 0 } } }, 1);
        for (var i = 0; i < 40 && battle.View(by).ContactOn(1) is not { InView: true }; i++)
            if (!battle.Commit(new TurnOrder(i % 2 == 0 ? 145 : 35)).Allowed) CombatTests.Until(battle, 0);
        Assert.True(battle.View(by).ContactOn(1) is { InView: true });
        CombatTests.Until(battle, 0);
        battle.Commit(new TurnOrder(facing));
        return battle;
    }

    /// <summary>One of each side 32 m apart, until the one who looks has only noticed that something moved.</summary>
    private static Battle OnlyGlimpsed(Side by, double facing, Stance stance = Stance.Standing, int seed = 1, int more = 0)
    {
        RosterEntry ours = Rosters.Ours(new(0, 0), 90), theirs = Rosters.Theirs(new(32, 0), 270, alertness: Alertness.Wary);
        if (by == Side.Player) theirs = theirs with { Facing = facing, Stance = stance, Alertness = Alertness.Relaxed, Stats = theirs.Stats with { Perception = 0 } };
        else (ours, theirs) = (ours with { Facing = facing, Stance = stance, Stats = ours.Stats with { Perception = 0 } }, theirs);
        var battle = new Battle(Plans.Empty(60), new[] { ours, theirs }, seed);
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

    [Fact]
    public void Somebody_out_of_sight_for_a_round_may_be_looking_anywhere()
    {
        var battle = new Battle(Plans.Empty(60), new[] { Rosters.Ours(new(0, 0), 90), Rosters.Theirs(new(16, 0), 270) }, 1);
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
            Rosters.Ours(new(0, 0), 90), Rosters.Ours(new(0, 4), 90, name: "Second"), Rosters.Theirs(new(16, -6), 180),
        }, 1);
        foreach (var look in new[] { 145, 35, 145, 35, 145, 90 }) battle.Commit(new TurnOrder(look));
        battle.Commit(new EndTurnOrder());
        foreach (var look in new[] { 145, 35, 145, 35, 145, 35, 270 }) battle.Commit(new TurnOrder(look));
        battle.Commit(new EndTurnOrder());
        battle.Commit(new MoveOrder(battle.Field.Nearest(new(16, 4))!.Value));
        battle.AnswerSuggested();
        while (battle.Active!.Id != 1 && !battle.Choose(1)) battle.Commit(new EndTurnOrder());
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
        var battle = new Battle(Plans.Empty(60), new[] { Rosters.Ours(new(0, -3), 90), Rosters.Theirs(new(12, 0), 90) }, 1);
        foreach (var look in new[] { 145, 35, 145, 35 }) battle.Commit(new TurnOrder(look));
        var move = new MoveOrder(battle.Field.Nearest(new(0, 3))!.Value);
        Assert.DoesNotContain(battle.Plan(move).Witnesses, w => w.Sees);

        battle.Commit(new TurnOrder(270));
        while (battle.Round < 3 || battle.Active!.Id != 0 && !battle.Choose(0)) battle.Commit(new EndTurnOrder());
        var witness = Assert.Single(battle.Plan(move).Witnesses);
        Assert.True(witness is { Sees: true, IfLooking: true });
    }
}

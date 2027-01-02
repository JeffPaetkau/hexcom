using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;
using Xunit;

namespace Hexcom.Rules.Tests;

/// <summary>Whoever one of ours sees, all see; a shot needs the shooter's own line; and what a guard makes of somebody is settled by where he goes and how.</summary>
public class SightTests
{
    private static readonly Wall Across = new("w", new Point(-3, 5), new Point(3, 5), 3);

    private static Battle Of(Site site, params RosterEntry[] people) => new(site, people, 1);

    /// <summary>A guard in the middle who looks south, and one of ours so far south of him.</summary>
    private static Battle Before(double metres, Stance stance = Stance.Standing, params RosterEntry[] more)
        => new(Plans.Empty(60), new[] { Rosters.Ours(new(0, metres), 90) with { Stance = stance }, Rosters.Theirs(new(0, 0), 180) }.Concat(more).ToList(), 1);

    private static void Go(Battle battle, double z, Gait gait = Gait.Walk)
    {
        var plan = battle.Commit(new MoveOrder(new Point(0, z).Hex(), gait));
        Assert.True(plan.Allowed, plan.Refusal);
        battle.AnswerSuggested();
    }

    private static Awareness Guard(Battle battle, int id = 1) => battle.Everyone[id].Awareness;

    // ---- the squad's sight ----

    [Fact]
    public void Whoever_one_of_ours_has_a_line_to_within_forty_metres_all_of_them_see_at_once_and_whichever_way_they_look()
    {
        // The first looks away from him and has a clear line; the second stands behind a wall.
        var battle = Of(Plans.Empty(60, Across), Rosters.Ours(new(14, 25), 180), Rosters.Ours(new(0, 6), 180, name: "Behind"), Rosters.Theirs(new(0, -5), 0));
        var view = battle.View(Side.Player);
        Assert.True(view.ContactOn(2) is { InView: true, Rung: Rung.Engaged, Identified: true, Mind.Awareness: Awareness.Unaware });
        Assert.Single(view.Contacts);
        Assert.True(Assert.Single(view.ContactsOf(0)).InView);
        Assert.True(Assert.Single(view.ContactsOf(1)) is { InView: false, RoundsOld: 0, Mind.Awareness: Awareness.Unaware });
        Assert.Empty(Of(Plans.Empty(60), Rosters.Ours(new(0, 41), 0), Rosters.Theirs(new(0, 0), 0)).View(Side.Player).Contacts);
    }

    [Fact]
    public void A_shot_needs_the_shooters_own_line_and_the_plan_says_what_is_in_it()
    {
        var battle = Of(Plans.Empty(60, Across), Rosters.Ours(new(14, 25), 180), Rosters.Ours(new(0, 6), 180, name: "Behind"), Rosters.Theirs(new(0, -5), 0));
        Assert.True(battle.Plan(new FireOrder(2)).Allowed);
        Assert.Equal(180, battle.Active!.Facing);
        Assert.True(battle.Choose(1));
        var plan = battle.Plan(new FireOrder(2));
        Assert.StartsWith("No line from here", plan.Refusal);
        Assert.Equal(0, plan.Shot!.Chance);
    }

    [Fact]
    public void Somebody_nobody_sees_any_more_stays_where_he_was_last_seen_until_one_of_them_has_seen_the_place_empty()
    {
        // He walks his way behind the wall in the guards' turns, and is not looked for at first.
        var battle = Of(Plans.Empty(60, new Wall("w", new Point(-6, 5), new Point(6, 5), 3)), Rosters.Ours(new(8, 20), 0), Rosters.Theirs(new(8, 0), 0));
        var view = battle.View(Side.Player);
        Assert.True(view.ContactOn(1)!.InView);
        battle.Commit(new EndTurnOrder());
        Assert.Equal(1, battle.Active!.Id);
        Assert.True(battle.Commit(new MoveOrder(new Point(0, 0).Hex())).Allowed);
        battle.Commit(new EndTurnOrder());

        var last = view.ContactOn(1)!;
        Assert.False(last.InView);
        Assert.NotNull(last.Lost);
        Assert.True(last.Identified && last.Blur == 0);
        for (var round = 1; round <= 6; round++)
        {
            Assert.Equal((last.Place, round), (view.ContactOn(1)!.Place, view.ContactOn(1)!.RoundsOld));
            battle.Commit(new EndTurnOrder());
            if (round == 1) Assert.True(battle.Commit(new MoveOrder(new Point(-2, 2).Hex())).Allowed);
            battle.Commit(new EndTurnOrder());
        }

        // Round the end of the wall he sees him again, where he is now.
        Assert.True(battle.Commit(new MoveOrder(new Point(9, 5).Hex(), Gait.Run)).Allowed);
        battle.AnswerSuggested();
        var now = view.ContactOn(1);
        Assert.True(now is { InView: true });
    }

    // ---- what a guard makes of it ----

    [Theory]
    [InlineData(26, Stance.Standing, Awareness.Unaware)]
    [InlineData(24, Stance.Standing, Awareness.Suspicious)]
    [InlineData(13, Stance.Standing, Awareness.Suspicious)]
    [InlineData(12, Stance.Standing, Awareness.Alerted)]
    [InlineData(16, Stance.Crouching, Awareness.Unaware)]
    [InlineData(15, Stance.Crouching, Awareness.Suspicious)]
    [InlineData(8, Stance.Crouching, Awareness.Suspicious)]
    [InlineData(7, Stance.Crouching, Awareness.Alerted)]
    public void Before_him_a_guard_is_alerted_at_twelve_metres_and_suspicious_at_twenty_five_and_at_seven_and_fifteen_of_somebody_low(double metres, Stance stance, Awareness what)
    {
        var battle = Before(metres, stance);
        battle.Commit(new EndTurnOrder());
        Assert.Equal(what, Guard(battle));
    }

    [Theory]
    [InlineData(4, Gait.Crouched, Awareness.Unaware)]
    [InlineData(1, Gait.Crouched, Awareness.Unaware)]
    [InlineData(6, Gait.Walk, Awareness.Unaware)]
    [InlineData(4, Gait.Walk, Awareness.Suspicious)]
    [InlineData(3, Gait.Walk, Awareness.Alerted)]
    [InlineData(8, Gait.Run, Awareness.Suspicious)]
    public void Behind_him_he_hears_steps_and_has_whoever_is_upright_within_three_metres_but_somebody_may_creep_up_to_him(double metres, Gait gait, Awareness what)
    {
        var battle = Of(Plans.Empty(60), Rosters.Ours(new(0, metres + 3), 0) with { Stance = gait == Gait.Crouched ? Stance.Crouching : Stance.Standing }, Rosters.Theirs(new(0, 0), 0));
        Go(battle, metres, gait);
        Assert.Equal(what, Guard(battle));
    }

    [Fact]
    public void What_is_marked_on_the_ground_is_what_happens()
    {
        foreach (var gait in new[] { Gait.Walk, Gait.Crouched, Gait.Run })
        for (double x = -6; x <= 6; x += 3)
        for (double z = -6; z <= 27; z += 1.5)
        {
            // A wall to the one side, and a low one across the other.
            var site = Plans.Empty(60, new Wall("w", new Point(-9, 4), new Point(-2, 4), 3), new Wall("l", new Point(2, 9), new Point(9, 9), 1));
            var battle = Of(site, Rosters.Ours(new(x, z + 1), 90) with { Stance = gait == Gait.Crouched ? Stance.Crouching : Stance.Standing }, Rosters.Theirs(new(0, 0), 170));
            var guard = battle.Everyone[1];
            var to = new Point(x, z).Hex();
            if (to == battle.Active!.Hex || battle.View(Side.Player).ContactOn(1) is not { InView: true } || !battle.Plan(new MoveOrder(to, gait)).Allowed) continue;
            var view = battle.View(Side.Player);
            var steps = battle.Plan(new MoveOrder(to, gait)).Move!.Steps.Skip(1).SelectMany(s => view.Notices(s.Hex, gait)).ToList();
            var marked = steps.Count == 0 ? NoticeLevel.Nothing : steps.Max(n => n.Notice);
            var witnessed = battle.Plan(new MoveOrder(to, gait)).Witnesses.SingleOrDefault()?.After ?? Rung.Unaware;
            battle.Commit(new MoveOrder(to, gait));
            Assert.True((int)marked == (int)guard.Awareness, $"{gait} to {x}, {z}: {marked} marked, {guard.Awareness}");
            Assert.Equal(marked switch { NoticeLevel.Alerted => Rung.Alerted, NoticeLevel.Suspicious => Rung.Suspicious, _ => Rung.Unaware }, witnessed);
        }
    }

    [Fact]
    public void The_squad_is_hidden_as_long_as_it_knows_of_nobody_who_is_alerted()
    {
        var battle = Before(26);
        var view = battle.View(Side.Player);
        Assert.True(view.Hidden);
        Go(battle, 20);
        Assert.Equal(Awareness.Suspicious, view.ContactOn(1)!.Mind.Awareness);
        Assert.True(view.Hidden);
        Go(battle, 12);
        Assert.Equal(Awareness.Alerted, view.ContactOn(1)!.Mind.Awareness);
        Assert.False(view.Hidden);
    }

    [Fact]
    public void A_guard_who_finds_nothing_for_two_turns_goes_back_to_it_and_notices_from_half_as_far_again_from_then_on()
    {
        var battle = Before(26);
        var guard = battle.Everyone[1];
        Go(battle, 24);
        Assert.Equal(Awareness.Suspicious, guard.Awareness);
        Assert.True(battle.Commit(new StanceOrder(Stance.Crouching)).Allowed);
        for (var i = 0; i < 2; i++) Round();
        Assert.Equal(Awareness.Suspicious, guard.Awareness);
        Round();
        Assert.Equal((Awareness.Unaware, true), (guard.Awareness, guard.Warier));

        // 1.5 times 25 metres.
        Assert.Equal(NoticeLevel.Suspicious, Assert.Single(battle.View(Side.Player).Notices(new Point(0, 27).Hex(), Gait.Walk)).Notice);
        Go(battle, 27);
        Assert.Equal(Awareness.Suspicious, guard.Awareness);

        void Round()
        {
            battle.Commit(new EndTurnOrder());
            battle.Commit(new EndTurnOrder());
        }
    }

    [Fact]
    public void An_alerted_guard_sees_all_round_and_to_forty_metres_and_his_mate_beside_him_is_no_wiser_for_it()
    {
        var battle = Before(20, Stance.Standing, Rosters.Theirs(new(-3, 0), 0, name: "Mate"), Rosters.Ours(new(0, -38), 0, name: "Far"));
        Go(battle, 12);
        Assert.Equal((Awareness.Alerted, Awareness.Unaware), (Guard(battle), Guard(battle, 2)));
        var his = battle.View(Side.Hostile).ContactsOf(1);
        Assert.Equal(new[] { 0, 3 }, his.Where(c => c.InView).Select(c => c.Subject));
        Assert.Empty(battle.View(Side.Hostile).ContactsOf(2));
    }

    [Fact]
    public void Somebody_looking_round_a_corner_sees_a_guard_who_expects_nobody_and_does_not_show_himself_to_him()
    {
        // He stands beside the end of a wall that hides him.
        var site = Plans.Empty(60, new Wall("w", new Point(-6, 9.3), new Point(0.45, 9.3), 3));
        var battle = Of(site, Rosters.Ours(new(0, 10), 180), Rosters.Theirs(new(0, 0), 180));
        Assert.True(battle.View(Side.Player).ContactOn(1)!.InView);
        battle.Commit(new EndTurnOrder());
        Assert.Equal(Awareness.Unaware, Guard(battle));
    }

    [Fact]
    public void Out_of_a_lit_room_a_guard_notices_half_as_far()
    {
        Assert.Equal(NoticeLevel.Alerted, RuleBook.Default.Noticing.At(12, 0, low: false, 1));
        Assert.Equal(NoticeLevel.Suspicious, RuleBook.Default.Noticing.At(12, 0, low: false, RuleBook.Default.Noticing.LitRoom));
        Assert.Equal(NoticeLevel.Nothing, RuleBook.Default.Noticing.At(13, 0, low: false, RuleBook.Default.Noticing.LitRoom));
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Minds;
using Hexcom.Rules.Sites;
using Xunit;
using Threat = Hexcom.Rules.Minds.Threat;

namespace Hexcom.Rules.Tests;

/// <summary>Looking and shooting past a corner, or over the top of a low wall, by whoever is right beside it.</summary>
public sealed class LeaningTests
{
    /// <summary>A tall wall to the east of him, whose end is half a metre south of where he stands at the origin.</summary>
    private static readonly Wall Corner = new("w", new(0.9, -30), new(0.9, 0.5), 3);

    private static Hex At(double x, double z) => new Point(x, z).Hex();

    private static double Sees(Field field, Hex from, Hex to, Stance stance = Stance.Standing) => field.Exposure(from, stance, to, Stance.Standing, eyeLeans: true);

    /// <summary>One of ours at the origin beside the corner and one of theirs out in the open past it, who looks at him unless told otherwise.</summary>
    private static Battle Facing(Alertness ours = Alertness.Combat, Alertness theirs = Alertness.Combat, double weFace = 90, double theyFace = 270, double x = 0, Wall? wall = null)
        => new(Plans.Empty(40, wall ?? Corner), new[] { Rosters.Ours(new(x, 0), weFace, alertness: ours, initiative: 40), Rosters.Theirs(new(18, -4), theyFace, alertness: theirs) }, 1);

    [Fact]
    public void Right_beside_a_corner_he_sees_past_it_and_from_three_metres_back_he_does_not()
    {
        var field = new Field(Plans.Empty(40, Corner));
        Hex beside = At(0, 0), back = At(-3, 0), there = At(18, -4);
        Assert.Equal(0, field.Exposure(beside, Stance.Standing, there, Stance.Standing));
        Assert.True(Sees(field, beside, there) > 0.9);
        Assert.Equal(0, Sees(field, back, there));
        Assert.Empty(field.LeansFrom(back, Stance.Standing));
    }

    [Fact]
    public void Crouched_close_behind_a_wall_a_little_higher_than_his_eye_he_looks_over_it_and_not_over_one_he_would_have_to_stand_up_for()
    {
        Field Behind(double height) => new(Plans.Empty(40, new Wall("w", new(0.9, -30), new(0.9, 30), height)));
        Assert.Equal(0, Behind(1.2).Exposure(At(0, 0), Stance.Crouching, At(18, 0), Stance.Standing));
        Assert.True(Sees(Behind(1.2), At(0, 0), At(18, 0), Stance.Crouching) > 0.9);
        Assert.InRange(Sees(Behind(1.2), At(-2, 0), At(18, 0), Stance.Crouching), 0, 0.15);
        Assert.Equal(0, Sees(Behind(1.5), At(0, 0), At(18, 0), Stance.Crouching));
        Assert.Equal(Leaning.Shows, Behind(1.2).Exposure(At(18, 0), Stance.Standing, At(0, 0), Stance.Crouching, false, bodyLeans: true), 3);
    }

    [Fact]
    public void Nobody_puts_his_head_through_a_wall_or_a_shut_door()
    {
        // Another wall comes up to the end of the first, on his side of it.
        var inside = new Field(Plans.Empty(40, Corner, new Wall("x", new(-6, 0.5), new(0.9, 0.5), 3)));
        Assert.Equal(0, Sees(inside, At(0, -0.5), At(18, -4)));
        Assert.Equal(0, Sees(inside, At(0, -0.5), At(18, 6)));

        Field Doorway(bool open) => new(Plans.Empty(40, Corner, new Wall("x", new(0.9, 1.5), new(0.9, 30), 3)) with { Doors = new[] { new Door("d", new(0.9, 0.5), new(0.9, 1.5), Open: open) } });
        Assert.True(Sees(Doorway(true), At(0, 0), At(18, -4)) > 0.9);
        Assert.Equal(0, Sees(Doorway(false), At(0, 0), At(18, -4)));

        // A door that opens beside him is one to look round from then on.
        var field = Doorway(false);
        Assert.Equal(0, Sees(field, At(0, 0), At(18, -4)));
        field.SetOpening("d", true);
        Assert.True(Sees(field, At(0, 0), At(18, -4)) > 0.9);
    }

    [Theory]
    [InlineData(Alertness.Relaxed, 270, false)]
    [InlineData(Alertness.Wary, 270, false)]
    [InlineData(Alertness.Alert, 270, true)]
    [InlineData(Alertness.Combat, 270, true)]
    [InlineData(Alertness.Combat, 90, false)]
    public void Only_somebody_awake_leans_and_only_the_way_he_looks(Alertness awake, double looks, bool leans)
    {
        // The guard is the one at the corner now, and ours is out in the open and makes no secret of it.
        var wall = new Wall("w", new(-0.9, -30), new(-0.9, 0.5), 3);
        var battle = new Battle(Plans.Empty(40, wall), new[] { Rosters.Ours(new(-18, -4), 90, alertness: Alertness.Combat, initiative: 40), Rosters.Theirs(new(0, 0), looks, alertness: awake) }, 1);
        var walk = battle.Commit(new MoveOrder(battle.Field.Nearest(new(-16, -4))!.Value, Gait.Walk));
        Assert.True(walk.Allowed);
        battle.AnswerSuggested();
        Assert.Equal(leans, battle.View(Side.Player).ContactsOf(0).Any(c => c.How == LearnedBy.Sight));
        Assert.Equal(leans, battle.View(Side.Hostile).ContactsOf(1).Any(c => c.How == LearnedBy.Sight));
    }

    [Fact]
    public void Leaning_out_he_shows_a_fifth_of_himself_and_is_that_much_of_a_target()
    {
        var field = new Field(Plans.Empty(40, Corner));
        var look = field.LookAt(At(18, -4), Stance.Standing, At(0, 0), Stance.Standing, eyeLeans: true, bodyLeans: true);
        Assert.Equal((0.2f, 0.2f, 0.2f, true, false), (look.Eyes, look.Rounds, look.Beams, look.AtLeaning, look.Leaning));
        Assert.Equal(0, field.Exposure(At(18, -4), Stance.Standing, At(0, 0), Stance.Standing, eyeLeans: true));

        // It is his head that shows, and it can be behind something of its own.
        var post = new Field(Plans.Empty(40, Corner, new Wall("p", new(5, -4), new(5, 2), 3)));
        Assert.Equal(0, post.Exposure(At(18, -4), Stance.Standing, At(0, 0), Stance.Standing, eyeLeans: true, bodyLeans: true));

        // Where more of him shows anyway he has no need to lean, and it is no better for him.
        Assert.True(field.Exposure(At(0, 18), Stance.Standing, At(0, 0), Stance.Standing, false, bodyLeans: true) > 0.9);
    }

    [Fact]
    public void A_shot_at_a_man_who_leans_can_hit_his_head_and_comes_from_a_lean_when_he_fires_himself()
    {
        var hits = 0;
        for (var seed = 1; seed <= 60; seed++)
        {
            var battle = new Battle(Plans.Empty(40, Corner), new[] { Rosters.Ours(new(0, 0), 90, alertness: Alertness.Combat, initiative: 40), Rosters.Theirs(new(9, -3), 270, alertness: Alertness.Combat) }, seed);
            CombatTests.Until(battle, 0);
            if (battle.Everyone.Any(s => s.Down)) continue;
            var plan = battle.Plan(new FireOrder(1));
            Assert.True(plan.Allowed, plan.Refusal);
            var head = plan.Shot!.LeansTo!.Value;
            Assert.True(head.Z > 0.5 && head.Plan.DistanceTo(new Point(0.9, 0.5)) < 0.5);

            var mark = battle.Log.Count;
            battle.Commit(new FireOrder(1));
            var shot = battle.Log.Skip(mark).OfType<ShotFired>().First(s => s.Shooter == 0);
            Assert.True(shot.Leaning && shot.Muzzle.Z > 0.3 && shot.Muzzle.Plan.DistanceTo(head.Plan) < 0.6);

            // The other's turn: a head is all he has to shoot at.
            if (battle.Everyone[1].Down) continue;
            battle.AnswerSuggested();
            CombatTests.Until(battle, 1);
            var answer = battle.Plan(new FireOrder(0));
            Assert.True(answer.Allowed, answer.Refusal);
            Assert.True(answer.Shot is { AtLeaning: true, LeansTo: null });
            Assert.Equal(0.2, answer.Shot.Exposure, 3);
            mark = battle.Log.Count;
            battle.Commit(new FireOrder(0));
            foreach (var back in battle.Log.Skip(mark).OfType<ShotFired>().Where(s => s.StruckSoldier == 0))
            {
                hits++;
                Assert.True(back.End.DistanceTo(head) < 0.1);
            }
        }

        Assert.True(hits > 3);
    }

    [Fact]
    public void A_shot_promised_from_a_corner_is_there_when_he_gets_to_it_and_leaning_is_said_to_be_the_way()
    {
        // He starts where he has the man in plain view, and goes to stand beside the corner.
        var battle = new Battle(Plans.Empty(40, Corner), new[] { Rosters.Ours(new(0, 3), 90, alertness: Alertness.Combat, initiative: 40), Rosters.Theirs(new(18, -4), 90) }, 1);
        CombatTests.Until(battle, 0);
        Assert.True(battle.View(Side.Player).ContactOn(1) is { InView: true });
        var plan = battle.Plan(new MoveOrder(At(0, 0), Gait.Walk));
        var promised = Assert.Single(plan.Move!.Shots);
        Assert.True(promised is { Refusal: null, Leaning: true, Affordable: true });

        battle.Commit(plan.Order);
        battle.AnswerSuggested();
        var there = battle.Plan(new FireOrder(1, promised.Mode.Name));
        Assert.True(there.Allowed, there.Refusal);
        Assert.Equal(promised.Chance, there.Shot!.Chance, 6);

        // The drawing of how far he can shoot says the same, and so does what a place offers.
        var view = battle.View(Side.Player);
        var answer = view.Ranges.Answer(view.AskRange(battle.Everyone[0], At(0, 0), Stance.Standing, promised.Mode));
        var place = view.Ranges.Places.ToList().FindIndex(p => p.Hex == battle.Everyone[1].Hex);
        Assert.True(answer.Seen[place] && answer.Leaning[place]);
        Assert.Equal(there.Shot.Chance, answer.Chance[place], 5);
        var line = Assert.Single(view.Report(At(0, 0), Stance.Standing).Lines);
        Assert.True(line.SeenLeaning && line.OfHim > 0.9);
    }

    [Fact]
    public void What_a_place_offers_counts_the_head_he_puts_out_only_if_he_looks_that_way()
    {
        var battle = Facing(theirs: Alertness.Combat);
        CombatTests.Until(battle, 0);
        var view = battle.View(Side.Player);
        var line = Assert.Single(view.Report(At(0, 0), Stance.Standing).Lines);
        Assert.True(line.ShowsLeaning);
        Assert.Equal(0.2, line.OfMe, 3);
        Assert.Equal(0, Assert.Single(view.Report(At(0, 0), Stance.Standing, facing: 270).Lines).OfMe);
    }

    [Fact]
    public void A_mind_takes_a_corner_for_a_better_place_to_fight_from_than_the_open_and_a_man_at_one_for_a_poorer_target()
    {
        var lay = new Lay(new Field(MindsPlay.Meadow(new[] { Corner })));
        var fighter = new Fighter(lay, MindModel.Normal);
        var me = Rosters.Duel(20).Everyone[1];
        var mode = me.Weapon.Modes[0];
        Hex corner = At(0, 0), open = At(0, 4), there = At(18, -4);
        var threat = new Threat(1, there, 0, Stance.Standing, 1, true, true, 100, 270);
        Assert.Equal(fighter.Chance(me, open, Stance.Standing, threat, mode), fighter.Chance(me, corner, Stance.Standing, threat, mode), 1);
        Assert.InRange(fighter.Danger(corner, Stance.Standing, threat), 0.01, 0.4 * fighter.Danger(open, Stance.Standing, threat));

        var leaner = threat with { At = corner, Heading = 90 };
        Assert.InRange(fighter.Chance(me, there, Stance.Standing, leaner, mode), 0.01, 0.4 * fighter.Chance(me, there, Stance.Standing, leaner with { At = open }, mode));
        Assert.Equal(0, fighter.Chance(me, there, Stance.Standing, leaner with { Awake = false }, mode));
    }
}

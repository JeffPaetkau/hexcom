using System;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Tests;

/// <summary>What a side is told of a shot when it does not see who fired.</summary>
public class UnseenTests
{
    [Fact]
    public void Of_a_shot_from_somebody_unseen_only_the_wind_is_told()
    {
        var dice = new Random(3);
        for (var i = 0; i < 2000; i++)
        {
            var end = new Spot(dice.Next(-40, 40), dice.NextDouble() * 3, dice.Next(-40, 40));
            var truth = dice.NextDouble() * 360;
            var (x, z) = Bearing.Vector(truth);
            var far = 3 + 80 * dice.NextDouble();
            var told = ShotGlimpsed.Somewhere(new Spot(end.X + far * x, 1.4 + 8 * dice.NextDouble(), end.Z + far * z), end);

            // The same point for every place in an eighth, so neither the line, nor how far, nor how high he is can be had from it.
            var wind = Bearing.Of(end.Plan, told.Plan)!.Value;
            Assert.True(Bearing.Apart(wind, Math.Round(wind / 45) * 45) < 1e-6);
            Assert.True(Bearing.Apart(wind, truth) <= 22.5 + 1e-6);
            Assert.Equal(20, end.DistanceTo(told), 6);
            Assert.Equal(end.Y, told.Y);
        }
    }

    [Theory]
    [InlineData(90, false)]
    [InlineData(270, true)]
    public void Who_is_shot_learns_by_whom_only_if_his_side_sees_him(double faces, bool sees)
    {
        var hits = 0;
        for (var seed = 0; seed < 40; seed++)
        {
            var battle = new Battle(Plans.Empty(60), new[]
            {
                Rosters.Ours(new(0, 0), 90, Armoury.LongRifle), Rosters.Theirs(new(12, 0), faces, alertness: sees ? Alertness.Combat : Alertness.Relaxed) with { Stats = new SoldierStats { Initiative = 1, HitPoints = seed % 2 == 0 ? 5 : 90 } },
            }, seed, Rosters.FeetOnly);
            CombatTests.Until(battle, 0);
            Assert.Equal(sees, battle.View(Side.Hostile).ContactOn(0) is { InView: true });
            Assert.True(battle.Commit(new FireOrder(1, "Aimed")).Allowed);
            battle.AnswerSuggested();
            if (!battle.Log.OfType<Hurt>().Any(h => h.Soldier == 1)) continue;
            hits++;
            Told(battle, sees);
        }

        Assert.True(hits > 10);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Who_is_caught_by_a_grenade_learns_who_threw_it_only_if_his_side_sees_him(bool wall)
    {
        var walls = wall ? new[] { new Wall("w", new(6, -20), new(6, 20), 2.5) } : Array.Empty<Wall>();
        var battle = new Battle(Plans.Empty(60, walls), new[]
        {
            Rosters.Ours(new(0, 0), 90), Rosters.Theirs(new(12, 0), wall ? 90 : 270, alertness: wall ? Alertness.Relaxed : Alertness.Combat) with { Stats = new SoldierStats { Initiative = 1, HitPoints = 60 } },
        }, 1, Rosters.FeetOnly);
        CombatTests.Until(battle, 0);
        Assert.Equal(!wall, battle.View(Side.Hostile).ContactOn(0) is { InView: true });
        Assert.True(battle.Commit(new ThrowOrder(battle.Everyone[1].Hex)).Allowed);
        battle.AnswerSuggested();
        Assert.True(battle.Everyone[1].HitPoints < 60);
        Told(battle, !wall);
    }

    /// <summary>The side of the one who did it knows it was he; the other only if it sees him; and neither is told twice.</summary>
    private static void Told(Battle battle, bool sees)
    {
        var harm = battle.View(Side.Hostile).EventsFrom(0).Where(e => e is Hurt { Soldier: 1 } or WentDown { Soldier: 1 }).ToList();
        Assert.NotEmpty(harm);
        Assert.All(harm, e => Assert.Equal(sees ? 0 : null, e is Hurt h ? h.By : ((WentDown)e).By));
        Assert.Equal(harm.Count, harm.Distinct().Count());
        Assert.All(battle.View(Side.Player).EventsFrom(0).Where(e => e is Hurt { Soldier: 1 } or WentDown { Soldier: 1 }), e => Assert.Equal(0, e is Hurt h ? h.By : ((WentDown)e).By));
    }

    [Fact]
    public void A_far_shot_is_told_only_for_what_a_side_can_know_of_it()
    {
        // One of ours is in the way, far behind the guard, who sees neither of them.
        int far = 0, near = 0;
        for (var seed = 0; seed < 400; seed++)
        {
            var battle = new Battle(Plans.Empty(90), new[]
            {
                Rosters.Ours(new(0, 0), 90, Armoury.AutoRifle), Rosters.Ours(new(55, 1), 90, name: "Friend", initiative: 5) with { Stance = Stance.Crouching }, Rosters.Theirs(new(20, 0), 0),
            }, seed, Rosters.FeetOnly);
            CombatTests.Until(battle, 0);
            Assert.True(battle.Commit(new FireOrder(2, "Burst")).Allowed);
            battle.AnswerSuggested();
            var guard = battle.Everyone[2].Hex.Point();
            var told = battle.View(Side.Hostile).EventsFrom(0).OfType<ShotGlimpsed>().ToList();
            Assert.All(told, g => Assert.True(g.StruckSoldier is not null || guard.DistanceTo(g.End.Plan) < 14, $"seed {seed}: {g}"));
            near += told.Count;
            if (battle.Log.OfType<ShotFired>().Any(s => s.StruckSoldier == 1) && battle.View(Side.Hostile).EventsFrom(0).All(e => e is not Hurt { Soldier: 1 })) far++;
        }

        Assert.True(far > 3, $"{far} hits on the one in the way");
        Assert.True(near > 0);
    }
}

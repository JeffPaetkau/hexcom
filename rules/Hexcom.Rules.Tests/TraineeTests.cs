using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Minds;
using Hexcom.Rules.Sites;
using Xunit;

namespace Hexcom.Rules.Tests;

/// <summary>The raid fought by trainees: whoever wins it, it is not because his people were better.</summary>
public sealed class TraineeTests
{
    private static readonly string[] Ways = { "gate", "gap", "rear", "pad" };

    private static readonly (string Name, MindModel Model)[] Levels = { ("easy", MindModel.Easy), ("normal", MindModel.Normal), ("hard", MindModel.Hard) };

    [Fact]
    public void A_trainee_is_a_trainee_on_either_side_however_hard_the_raid_is()
    {
        foreach (var (_, model) in Levels)
            foreach (var way in Ways)
            {
                var roster = OutpostRoster.Build(Rosters.Station, 3, way, model);
                Assert.Single(roster.Select(e => e.Stats).Distinct());
                Assert.Single(roster.Select(e => e.Weapon).Distinct());
                Assert.Equal(CostProfile.Default, roster[0].Stats.Costs);
            }

        // And in the battle they get the same turns out of it: as far on foot, and as good a shot at the same distance.
        var battle = new Battle(Rosters.Station, OutpostRoster.Build(Rosters.Station), 1);
        Assert.Single(battle.Everyone.Select(s => (s.HitPoints, s.Loaded, s.Stats.Costs.Shot(40), s.Stats.Costs.Movement)).Distinct());
        Assert.Single(battle.Everyone.Select(s => battle.Shot(battle.Field, s, new Hex(0, 40), Stance.Standing, battle.Everyone[0], new Hex(5, 40), Stance.Standing, s.Weapon.Modes[0]).Chance).Distinct());
    }

    [Fact]
    public void The_rifle_is_a_plain_one_that_is_a_poor_bet_past_twenty_five_metres_and_puts_a_man_down_with_the_second_hit()
    {
        var rifle = OutpostRoster.Build(Rosters.Station)[0].Weapon;
        Assert.Equal(WeaponFamily.Kinetic, rifle.Family);
        Assert.Equal(new[] { "Snap", "Standard", "Aimed" }, rifle.Modes.Select(m => m.Name));
        Assert.All(rifle.Modes, m => Assert.Equal(1, m.Rounds));

        double At(double metres)
        {
            var battle = Rosters.Duel(metres, ourWeapon: rifle);
            return battle.Shot(battle.Field, battle.Everyone[0], battle.Everyone[0].Hex, Stance.Standing, battle.Everyone[1], battle.Everyone[1].Hex, Stance.Standing, rifle.Mode("Standard")!).Chance;
        }

        Assert.True(At(10) > 0.65);
        Assert.InRange(At(26), 0.4, 0.52);
        Assert.True(At(40) < 0.35);

        double least = rifle.Damage * (1 - rifle.Spread), most = rifle.Damage * (1 + rifle.Spread);
        Assert.True(most < OutpostRoster.Trainee.HitPoints && 2 * rifle.Damage >= OutpostRoster.Trainee.HitPoints);
        Assert.True(least * 3 > OutpostRoster.Trainee.HitPoints);
    }

    [Fact]
    public void Who_goes_first_is_nothing_but_the_dice()
    {
        var before = new Dictionary<int, int>();
        const int rounds = 400;
        for (var seed = 1; seed <= rounds; seed++)
        {
            var battle = new Battle(Rosters.Station, OutpostRoster.Build(Rosters.Station), seed);
            var order = battle.TurnOrder.ToList();
            for (var i = 0; i < order.Count; i++) before[order[i].Id] = before.GetValueOrDefault(order[i].Id) + i;
        }

        var middle = (before.Count - 1) / 2.0;
        Assert.All(before.Values, sum => Assert.InRange((double)sum / rounds, middle - 1, middle + 1));
    }

    [Fact]
    public void Everybody_keeps_his_name_his_place_and_his_job()
    {
        var specialists = OutpostRoster.Build(Rosters.Station, 5, "rear", force: Force.Specialists);
        var trainees = OutpostRoster.Build(Rosters.Station, 5, "rear").ToDictionary(e => e.Name);
        foreach (var name in new[] { "Morgan", "Reyes", "Okafor", "Lindqvist", "Lt. Brandt", "Vasik", "Drum", "Hale", "Ilic", "Sgt. Kovar" })
        {
            var (was, now) = (specialists.Single(e => e.Name == name), trainees[name]);
            Assert.Equal((was.Role, was.At, was.Facing, was.Assignment, was.Activity, was.Alertness, was.Relief), (now.Role, now.At, now.Facing, now.Assignment, now.Activity, now.Alertness, now.Relief));
        }

        // Ours are not called marksmen and gunners when they are nothing of the kind.
        Assert.All(trainees.Values.Where(e => e.Side == Side.Player), e => Assert.StartsWith("Trainee", e.Title));
        Assert.All(trainees.Values.Where(e => e.Side == Side.Player), e => Assert.Equal((1, 1), (e.Grenades, e.Smokes)));
    }

    [Fact]
    public void A_harder_raid_has_more_of_them_and_more_grenades_and_every_job_is_done_in_all_of_them()
    {
        var before = Array.Empty<string>();
        foreach (var (_, model) in Levels)
        {
            var theirs = OutpostRoster.Build(Rosters.Station, 5, "rear", model).Where(e => e.Side == Side.Hostile).ToList();
            Assert.Equal(model.Men, theirs.Count);
            Assert.Equal(model.Kits, theirs.Count(e => e.Grenades == 1 && e.Smokes == 1));
            Assert.All(new[] { Role.Sentry, Role.Officer, Role.Patrolman, Role.Trooper }, job => Assert.Contains(theirs, e => e.Role == job && !e.Relief));
            Assert.Contains(theirs, e => e.Relief);

            // Whoever is there on an easier night is there on a harder one.
            Assert.Subset(theirs.Select(e => e.Name).ToHashSet(), before.ToHashSet());
            Assert.True(theirs.Count > before.Length);
            before = theirs.Select(e => e.Name).ToArray();
        }

        // At its hardest they have exactly what the squad has.
        Assert.Single(OutpostRoster.Build(Rosters.Station, 5, "rear", MindModel.Hard).Select(e => (e.Grenades, e.Smokes)).Distinct());
    }

    [Fact]
    public void Whom_the_officer_looks_in_on_first_cannot_be_known_beforehand_and_he_gets_there()
    {
        const string going = "going round the posts, to ";
        var first = new Dictionary<int, string>();
        Rehearsal Watched(int seed, int rounds) => new(Rosters.Station, OutpostRoster.Build(Rosters.Station, seed, "rear"), new MindsPlay.Statue(), new HostileMind(seed), seed, "rear", null, rounds);
        IEnumerable<string> Said(Rehearsal play)
        {
            var officer = play.Battle.Everyone.Single(s => s.Role == Role.Officer).Id;
            return play.Battle.Log.OfType<ActivityDeclared>().Where(e => e.Soldier == officer).Select(e => e.Reason);
        }

        for (var seed = 1; seed <= 40; seed++) first[seed] = Said(Watched(seed, 1)).First(r => r.StartsWith(going, StringComparison.Ordinal))[going.Length..];
        var visits = first.Values.GroupBy(n => n).ToDictionary(g => g.Key, g => g.Count());
        Assert.Equal(new[] { "Hale", "Jansa", "Sorel", "Vasik" }, visits.Keys.OrderBy(n => n));
        Assert.All(visits.Values, n => Assert.InRange(n, 4, 20));

        var far = first.First(f => f.Value == "Vasik").Key;
        Assert.Contains("having a word with Vasik", Said(Watched(far, 9)));
    }

    [Fact]
    public void A_stranger_is_taken_to_carry_what_the_others_carry()
    {
        var battle = new Battle(Rosters.Station, OutpostRoster.Build(Rosters.Station), 1);
        foreach (var side in new[] { Side.Player, Side.Hostile }) Assert.Equal(Armoury.ServiceRifle, battle.View(side).UsualWeapon);
        var specialists = new Battle(Rosters.Station, OutpostRoster.Build(Rosters.Station, force: Force.Specialists), 1);
        foreach (var side in new[] { Side.Player, Side.Hostile }) Assert.Equal(Armoury.GuardRifle, specialists.View(side).UsualWeapon);
    }

    [Theory]
    [InlineData(1, "gap")]
    [InlineData(2, "pad")]
    [InlineData(4, "gate")]
    public void Nothing_in_a_whole_raid_is_said_of_a_beam_or_of_heat(int seed, string way)
    {
        var play = MindsPlay.Raid(seed, way, force: Force.Trainees);
        Assert.Empty(play.Refused);
        Assert.All(play.Battle.Everyone, s => Assert.Equal(0, s.Heat));
        Assert.Contains(play.Battle.Log, e => e is ShotFired);
        Assert.DoesNotContain(play.Battle.Log, e => e is ShotFired { Family: WeaponFamily.Energy } or ShotGlimpsed { Family: WeaponFamily.Energy } or NoiseHeard { Noise: NoiseKind.Beam });
        Assert.DoesNotContain(play.Hostile.Trace.Thoughts, t => t.Reason.Contains("letting his weapon cool"));
    }
}

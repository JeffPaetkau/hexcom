using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;
using Xunit.Abstractions;

namespace Hexcom.Rules.Tests;

/// <summary>What the player is told of a shot before it is fired holds when it is.</summary>
public class PromiseTests
{
    private readonly ITestOutputHelper _out;

    public PromiseTests(ITestOutputHelper output) => _out = output;

    /// <summary>A guard walks by three of ours lying in wait, with rocks strewn about. Everybody asked fires whatever he is best at.</summary>
    private sealed class Walk
    {
        public int Asked, Fired, Held, Less, Stopped, Dry;
        public string Worst = "";

        public Walk(int seed, bool ambush)
        {
            var dice = new Random(seed);
            var rocks = Enumerable.Range(0, 6).Select(i =>
            {
                double x = 3 + 5 * dice.NextDouble(), z = -8 + 16 * dice.NextDouble(), wide = 0.8 + dice.NextDouble();
                return new Wall($"r{i}", new Point(x, z), new Point(x, z + wide), dice.Next(2) == 0 ? 1.0 : 2.4, Thickness: 0.4);
            }).ToArray();
            var battle = new Battle(Plans.Empty(40, rocks), new[]
            {
                Rosters.Ours(new(0, 0), 90), Rosters.Ours(new(0.5, 4), 90), Rosters.Ours(new(0.5, -4), 90), Rosters.Theirs(new(6, -9), 0, alertness: Alertness.Relaxed), Rosters.Theirs(new(-36, -36), 225),
            }, seed);
            foreach (var who in new[] { 0, 1, 2 })
                if (battle.Choose(who)) battle.Commit(ambush ? new ArmAmbushOrder(90, 180) : new OverwatchOrder(90, 180));
            CombatTests.Until(battle, 3);

            var promised = new Dictionary<int, (double Chance, int Saved, string How)>();
            battle.Fires += (who, plan) =>
            {
                if (!promised.Remove(who.Id, out var said)) return;
                Fired++;
                if (plan.Chance < 0.03) Dry++;
                if (plan.Chance >= said.Chance - 0.01) return;
                Less++;
                Worst = $"seed {seed}: {who.Name} was promised {said.Chance:P0} and had {plan.Chance:P0}: {said.How} / {Told(plan, battle.Everyone[3].Hex)}";
            };
            var way = battle.Commit(new MoveOrder(battle.Field.Nearest(new Point(4 + 4 * dice.NextDouble(), 4))!.Value));
            while (battle.Window is { } window)
            {
                Asked += window.Offers.Count;
                if (ambush) Assert.Single(window.Offers);
                foreach (var offer in window.Open.ToList())
                {
                    var best = offer.Options.OrderByDescending(o => o.Shot?.Chance ?? 0).First();
                    if (best.Shot is { } shot) promised[offer.Reactor] = (shot.Chance, battle.Everyone[offer.Reactor].Bank, Told(shot, best.CatchesAt) + $", {battle.Everyone[3].Alertness} at {battle.Everyone[3].Hex}, {offer.Kind} {best.Starts}-{best.Lands}");
                    battle.Answer(offer.Reactor, best);
                }
            }

            foreach (var kept in battle.Log.OfType<HeldFire>())
            {
                Held++;
                Assert.Equal(promised[kept.Soldier].Saved, battle.Everyone[kept.Soldier].Bank);
                Assert.False(battle.ShotOut(battle.Everyone[kept.Soldier]));
                if (ambush) Assert.NotNull(battle.Everyone[kept.Soldier].Held);
            }

            if (way is { Allowed: true, Move: { } move } && battle.Everyone[3].InPlay && battle.Everyone[3].Hex != move.Steps[^1].Hex) Stopped++;
        }
    }

    private static string Told(ShotPlan shot, Hex at) => $"{at} " + string.Join(" ", shot.Terms.Select(t => $"{t.Label} {t.Points}"));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void No_shot_out_of_turn_is_worse_than_was_promised_and_none_is_fired_at_a_rock(bool ambush)
    {
        var all = Enumerable.Range(1, 150).Select(seed => new Walk(seed, ambush)).ToList();
        _out.WriteLine($"{all.Sum(w => w.Asked)} asked, {all.Sum(w => w.Fired)} fired, {all.Sum(w => w.Held)} held, {all.Sum(w => w.Stopped)} stopped short, {all.Sum(w => w.Less)} worse than promised");
        foreach (var w in all.Where(w => w.Less > 0).Take(5)) _out.WriteLine(w.Worst);
        Assert.True(all.Sum(w => w.Fired) > 100 && all.Sum(w => w.Stopped) > 20, "nothing to go by");
        Assert.Equal(0, all.Sum(w => w.Dry));
        Assert.Equal(0, all.Sum(w => w.Less));
    }

    [Fact]
    public void No_hit_does_less_or_more_than_was_promised_and_only_who_shows_nothing_is_hit_through_what_hides_him()
    {
        int hits = 0, through = 0, wrong = 0;
        var weapons = new[] { Armoury.ServiceRifle, Armoury.Carbine, Armoury.AutoRifle, Armoury.Smg, Armoury.LongRifle, Armoury.QuietPistol };
        for (var seed = 1; seed <= 400; seed++)
        {
            var dice = new Random(seed);
            var things = Enumerable.Range(0, 3).Select(i =>
            {
                double x = 7 + 4 * dice.NextDouble(), z = -2 + 3 * dice.NextDouble();
                return new Wall($"r{i}", new Point(x, z), new Point(x, z + 0.5 + 1.5 * dice.NextDouble()), new[] { 0.9, 1.3, 1.7, 2.4 }[dice.Next(4)], dice.Next(4) == 0 ? Matter.Solid : Matter.Light, 0.15);
            }).ToArray();
            var him = Rosters.Theirs(new(11.5, 0), 270, alertness: dice.Next(2) == 0 ? Alertness.Relaxed : Alertness.Combat) with { Stance = (Stance)dice.Next(2), Stats = new SoldierStats { HitPoints = 200 } };
            var battle = new Battle(Plans.Empty(40, things), new[] { Rosters.Ours(new(0, 0), 90) with { Weapon = weapons[seed % weapons.Length] }, him, Rosters.Ours(new(18, 4), 250, name: "Mate") }, seed);
            CombatTests.Until(battle, 0);
            while (battle.Active is { Id: 0 } me && battle.Phase == Phase.Order)
            {
                if (me.Weapon.Modes.Select(m => battle.Plan(new FireOrder(1, m.Name))).Where(p => p.Allowed && p.Shot!.Chance > 0).MaxBy(p => p.Shot!.Chance) is not { } plan) break;
                var from = battle.Log.Count;
                battle.Commit(plan.Order);
                battle.AnswerSuggested();
                var said = plan.Shot!;
                foreach (var hurt in battle.Log.Skip(from).OfType<Hurt>().Where(h => h.Soldier == 1))
                {
                    hits++;
                    if (said.Through is not null) through++;
                    if (hurt.Damage < said.Least || hurt.Damage > said.Most) wrong++;
                }
                if (said.Through is not null) Assert.True(said.Exposure <= 0.5 && (said.Unsuspecting || said.Least < said.Weapon.Damage * (1 - said.Weapon.Spread)), $"{said.Through} {said.Exposure}");
            }
        }

        _out.WriteLine($"{hits} hits, {through} through something, {wrong} not as promised");
        Assert.True(hits > 200 && through > 5, "nothing to go by");
        Assert.Equal(0, wrong);
    }

    private static readonly Wall Pane = new("pane", new Point(10, -5), new Point(10, 5), 3, Matter.Glass, 0.08);

    private static Battle Behind(Firearm ours)
    {
        var battle = new Battle(Plans.Empty(60, Pane), new[] { Rosters.Ours(new(0, 0), 90) with { Weapon = ours }, Rosters.Theirs(new(20, 0), 270, alertness: Alertness.Combat) }, 1);
        CombatTests.Until(battle, 0);
        return battle;
    }

    [Fact]
    public void A_single_round_through_a_pane_has_no_chance_and_a_burst_has_what_is_left_after_the_first()
    {
        var battle = Behind(Armoury.AutoRifle);
        var single = battle.Plan(new FireOrder(1));
        Assert.True(single.Allowed && single.Shot!.BreaksGlass);
        Assert.Equal((0, 0, 0), (single.Shot!.Chance, single.Shot.DownChance, single.Shot.ExpectedDamage));
        Assert.Equal("It only breaks the glass", single.Warning);
        Assert.Equal("Only breaks the glass", single.Shot.Terms[^1].Label);
        Assert.Equal(0, single.Shot.Terms.Sum(t => t.Points));

        var burst = battle.Plan(new FireOrder(1, "Burst")).Shot!;
        Assert.Equal(burst.Mode.Rounds - 1, burst.Rounds.Count);
        Assert.Equal(burst.Rounds[0], burst.Chance);
        Assert.InRange(burst.Chance, 0.05, 0.9);
        Assert.Equal((int)Math.Round(100 * burst.Chance), burst.Terms.Sum(t => t.Points), 1.0);
    }

    [Fact]
    public void Nobody_fires_out_of_turn_a_single_round_that_would_only_break_a_pane()
    {
        foreach (var (weapon, asked) in new[] { (Armoury.ServiceRifle, false), (Armoury.AutoRifle, true) })
        {
            var battle = new Battle(Plans.Empty(60, Pane), new[] { Rosters.Ours(new(0, 0), 90) with { Weapon = weapon }, Rosters.Theirs(new(20, -3), 0, alertness: Alertness.Relaxed) }, 1);
            CombatTests.Until(battle, 0);
            battle.Commit(new OverwatchOrder(90));
            CombatTests.Until(battle, 1);
            battle.Commit(new MoveOrder(battle.Field.Nearest(new Point(20, 2))!.Value));
            Assert.Equal(asked, battle.Window is not null);
            if (battle.Window is { } window) Assert.DoesNotContain(window.Offers[0].Options, o => o.Shot is { Mode.Rounds: 1 });
        }
    }

    [Theory]
    [InlineData(100, "Aimed")]
    [InlineData(40, "Standard")]
    [InlineData(25, "Snap")]
    [InlineData(5, "Snap")]
    public void The_pistol_comes_up_with_the_surest_shot_he_has_the_points_for(int left, string mode)
    {
        var battle = new Battle(Plans.Empty(60), new[] { Rosters.Ours(new(0, 0), 90) with { Sidearm = Armoury.QuietPistol }, Rosters.Theirs(new(12, 0), 90) }, 1);
        CombatTests.Until(battle, 0);
        var me = battle.Active!;
        me.Ap = left;
        var view = battle.View(Side.Player);
        Assert.Equal(mode, view.Surest(me, me.Sidearm!, 1).Name);
        Assert.Equal(mode, view.Surest(me, me.Sidearm!).Name);
        Assert.Equal(left > 5, view.Plan(new FireOrder(1, mode, true)).Allowed);
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;
using Xunit.Abstractions;

namespace Hexcom.Rules.Tests;

/// <summary>
/// Random battles under audit. Two run with every test, one with the squad already inside and one from the start; HEXCOM_STRESS=from-to runs those seeds instead, so that many can go side by side.
/// </summary>
public class StressTests
{
    private readonly ITestOutputHelper _out;

    /// <summary>Whether the long versions of the tests were asked for.</summary>
    public static bool On => Environment.GetEnvironmentVariable("HEXCOM_STRESS") is not null;

    public StressTests(ITestOutputHelper output) => _out = output;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Nothing_impossible_happens_in_random_battles_and_nobody_knows_what_he_could_not(bool byHand)
    {
        var range = (Environment.GetEnvironmentVariable("HEXCOM_STRESS") ?? "2-3").Split('-').Select(int.Parse).ToArray();
        var kinds = new SortedDictionary<string, int>();
        var failures = new List<string>();
        for (var seed = range[0]; seed <= range[1]; seed++)
        {
            try
            {
                Play(seed, kinds, byHand);
            }
            catch (InvalidOperationException e)
            {
                failures.Add($"seed {seed}: {e.Message}");
            }
        }

        _out.WriteLine(string.Join(", ", kinds.Select(k => $"{k.Key} {k.Value}")));
        Assert.True(failures.Count == 0, $"{failures.Count} failed\n" + string.Join("\n", failures.Take(12)));
    }

    /// <param name="byHand">Half of those who go somewhere, on both sides, go there off the hexes.</param>
    private static void Play(int seed, SortedDictionary<string, int> kinds, bool byHand)
    {
        var dice = new Random(seed);
        var site = Rosters.Station;
        if (site.Places.All(p => p.Kind != PlaceKind.Power))
            site = site with { Places = site.Places.Append(new Place("power", PlaceKind.Power, site.Places.First(p => p.Id == "alarm-shed").At)).ToList() };

        // Two battles in three start with the squad already inside, so that everything gets used.
        var roster = Rosters.Outpost(site);
        if (seed % 3 != 0)
        {
            var spots = site.Places.Where(p => p.Kind is not (PlaceKind.Relief or PlaceKind.Start or PlaceKind.Exit)).ToList();
            for (var i = 0; i < roster.Count; i++)
                if (roster[i].Side == Side.Player)
                {
                    var at = spots[dice.Next(spots.Count)].At;
                    roster[i] = roster[i] with { At = new Point(at.X + dice.Next(-6, 7), at.Z + dice.Next(-6, 7)) };
                }
        }

        var battle = new Battle(site, roster, seed);
        var audit = new Audit(battle);
        while (battle.Phase != Phase.Over && battle.Round <= 14)
        {
            if (battle.Window is { } window)
            {
                var offer = window.Open.First();
                var option = dice.Next(2) == 0 ? offer.Suggested : offer.Options[dice.Next(offer.Options.Count)];
                battle.Answer(offer.Reactor, option);
                audit.Check($"{battle.Everyone[offer.Reactor]} answers {option.Action} ({option.Words}) to {battle.Everyone[offer.Subject]}");
                Count($"~{option.Action}");
                continue;
            }

            var me = battle.Active!;
            var view = battle.View(me.Side);
            var order = Anything(view, me, dice, byHand);
            var before = battle.Log.Count;
            var plan = view.Plan(order);
            if (battle.Log.Count != before) throw new InvalidOperationException($"planning {order} did something");
            if (!plan.Allowed) order = new EndTurnOrder();

            var was = $"{me.Name} at {me.Where}, facing {me.Facing:F0}, {order}";
            if (!battle.Commit(order).Allowed) throw new InvalidOperationException($"{order} was planned as allowed and refused");
            audit.Check(was);
            Count(order.GetType().Name.Replace("Order", ""));
        }

        foreach (var g in battle.Log.GroupBy(e => e.GetType().Name)) kinds[g.Key] = kinds.GetValueOrDefault(g.Key) + g.Count();

        void Count(string what) => kinds["> " + what] = kinds.GetValueOrDefault("> " + what) + 1;
    }

    /// <summary>One order of any kind, likelier to be one that can be done than not.</summary>
    private static Order Anything(SideView view, Soldier me, Random dice, bool byHand)
    {
        for (var tries = 0; tries < 8; tries++)
        {
            var contacts = view.ContactsOf(me.Id);
            var doors = view.Field.Site.Doors.Where(d => view.Field.ToDoor(d.Id, view.Field.Stand(me.Hex).Plan) < 1.7).ToList();
            Order? order = dice.Next(16) switch
            {
                < 3 when contacts.Count > 0 => new FireOrder(contacts[dice.Next(contacts.Count)].Subject, me.Weapon.Modes[dice.Next(me.Weapon.Modes.Count)].Name),
                3 when contacts.Count > 0 => new SpringAmbushOrder(contacts[dice.Next(contacts.Count)].Subject),
                4 when contacts.Count > 0 => new ThrowOrder(contacts[dice.Next(contacts.Count)].Place),
                < 7 when doors.Count > 0 => new DoorOrder(doors[dice.Next(doors.Count)].Id, dice.Next(2) == 0 ? null : (DoorState)dice.Next(3)),
                7 => new UseOrder(),
                8 => dice.Next(4) == 0 ? new OverwatchOrder(dice.Next(360), 60 * dice.Next(1, 4)) : new TurnOrder(dice.Next(360)),
                9 when byHand && dice.Next(2) == 0 => new LeanOrder((Hand)dice.Next(2), 0.25 * dice.Next(0, 5)),
                9 => dice.Next(4) == 0 ? new ArmAmbushOrder(dice.Next(360)) : new StanceOrder((Stance)dice.Next(2)),
                10 => new ReadyWeaponOrder(),
                11 => new CallOrder((Channel)dice.Next(4)),
                13 when dice.Next(4) == 0 => new ThrowOrder(view.Field.Nearest(new Point(me.Hex.Point().X + dice.Next(-12, 13), me.Hex.Point().Z + dice.Next(-12, 13))) ?? me.Hex, GrenadeKind.Smoke),
                12 => dice.Next(6) == 0 ? new LeaveOrder() : new DeclareOrder((Activity)dice.Next(10), "for the test"),
                14 or 15 when byHand => new StrideOrder(dice.Next(360), 0.25 * dice.Next(1, 5), (Gait)dice.Next(3), dice.Next(2) == 0),
                13 when byHand && dice.Next(3) == 0 => new HaltOrder(),
                _ => Somewhere(view, me, dice),
            };
            if (order is not null && view.Plan(order).Allowed) return order;
        }

        return new EndTurnOrder();
    }

    private static Order Somewhere(SideView view, Soldier me, Random dice)
    {
        var gait = (Gait)dice.Next(2);
        var reach = view.Reach(me, gait).All.OrderBy(r => r.Hex.Q).ThenBy(r => r.Hex.R).ToList();
        return new MoveOrder(reach[dice.Next(reach.Count)].Hex, gait);
    }
}

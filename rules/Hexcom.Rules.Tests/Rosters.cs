using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Tests;

/// <summary>People for the tests: a pair of fighters anywhere, and a rough cast for the outpost.</summary>
public static class Rosters
{
    /// <summary>The real outpost, laid out once for all the tests: it does not change.</summary>
    public static readonly Site Station = Sites.Outpost.Build();

    /// <summary>Everybody sees only the way his feet point: for tests of what becomes of a man nobody watches, where to turn one's back is enough.</summary>
    public static readonly RuleBook FeetOnly = RuleBook.Default with { Noticing = new NoticeRules { TurnsHead = false } };

    public static RosterEntry Ours(Point at, double facing = 90, Firearm? weapon = null, Alertness alertness = Alertness.Alert, int initiative = 20, string name = "Ours")
        => new()
        {
            Name = name, Side = Side.Player, Role = Role.Leader, Weapon = weapon ?? Armoury.Carbine, At = at, Facing = facing, Alertness = alertness,
            Stats = new SoldierStats { Initiative = initiative }, Grenades = 1, Smokes = 1,
        };

    public static RosterEntry Theirs(Point at, double facing = 270, Firearm? weapon = null, Alertness alertness = Alertness.Relaxed, int initiative = 1, string name = "Theirs")
        => new()
        {
            Name = name, Side = Side.Hostile, Role = Role.Sentry, Weapon = weapon ?? Armoury.GuardRifle, At = at, Facing = facing, Alertness = alertness,
            Stats = new SoldierStats { Initiative = initiative }, Smokes = 1,
        };

    public static List<RosterEntry> Outpost(Site site)
    {
        var start = site.Places.First(p => p.Kind == PlaceKind.Start).At;
        var list = new List<RosterEntry>
        {
            Ours(start, 60, Armoury.Carbine, name: "Leader", initiative: 11),
            Ours(new Point(start.X + 2, start.Z), 60, Armoury.Smg, name: "Scout", initiative: 14),
            Ours(new Point(start.X, start.Z + 2), 60, Armoury.AutoRifle, name: "Gunner", initiative: 8),
            Ours(new Point(start.X - 2, start.Z), 60, Armoury.LongRifle, name: "Marksman", initiative: 10),
        };
        foreach (var p in site.Places.Where(p => p.Kind is PlaceKind.Post or PlaceKind.Rest))
            list.Add(Theirs(p.At, p.FacingDegrees, p.Id.Contains("tower") ? Armoury.GuardBeam : null, initiative: 9, name: p.Id));
        foreach (var k in new[] { 0.0, 1.5 })
            list.Add(Theirs(new Point(site.Places.First(p => p.Kind == PlaceKind.Relief).At.X + k, site.Places.First(p => p.Kind == PlaceKind.Relief).At.Z), 285, name: "Relief") with { Relief = true });
        return list;
    }

    /// <summary>One of ours at the west and one of theirs at the east of open ground, or whatever walls a test puts up.</summary>
    public static Battle Duel(double metres, Alertness theirs = Alertness.Relaxed, double theyFace = 270, int seed = 1, Firearm? ourWeapon = null, Firearm? theirWeapon = null, params Wall[] walls)
        => new(Plans.Empty(60, walls), new[] { Ours(new Point(0, 0), weapon: ourWeapon), Theirs(new Point(metres, 0), theyFace, theirWeapon, theirs) }, seed);
}

/// <summary>A mind with no plan: it wanders, shoots at what it can and answers as suggested. For finding what breaks.</summary>
public sealed class Wanderer : IMind
{
    private readonly Random _dice;

    public Wanderer(int seed) => _dice = new Random(seed);

    public Order Decide(SideView view, Soldier me)
    {
        foreach (var c in view.ContactsOf(me.Id).Where(c => c.InView))
            foreach (var mode in me.Weapon.Modes.Reverse())
                if (view.Plan(new FireOrder(c.Subject, mode.Name)) is { Allowed: true } shot && shot.Shot!.Chance > 0.15) return shot.Order;

        var roll = _dice.Next(12);
        Order? order = roll switch
        {
            0 => new StanceOrder(me.Stance == Stance.Standing ? Stance.Crouching : Stance.Standing),
            1 => new TurnOrder(_dice.Next(360)),
            2 => new OverwatchOrder(_dice.Next(360), 120),
            3 => new ReadyWeaponOrder(),
            4 => new UseOrder(),
            5 => new CallOrder(Channel.Radio),
            6 => new ArmAmbushOrder(_dice.Next(360)),
            7 => new LeaveOrder(),
            < 11 => Wander(view, me),
            _ => null,
        };
        return order is not null && view.Plan(order).Allowed ? order : new EndTurnOrder();
    }

    private Order? Wander(SideView view, Soldier me)
    {
        var reach = view.Reach(me, _dice.Next(3) == 0 ? Gait.Crouched : Gait.Walk);
        var far = reach.All.OrderBy(r => r.Hex.Q).ThenBy(r => r.Hex.R).ElementAt(_dice.Next(reach.Count));
        return new MoveOrder(far.Hex, _dice.Next(3) == 0 ? Gait.Crouched : Gait.Walk);
    }
}

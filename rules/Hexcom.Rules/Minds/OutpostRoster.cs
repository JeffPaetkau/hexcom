using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Minds;

/// <summary>Who is at the relay station tonight, and who is coming for the core. Positions come from the site's named places.</summary>
public static class OutpostRoster
{
    public static readonly SoldierStats Guard = new() { Initiative = 9, Perception = 10, Aim = 4, HitPoints = 24 };

    /// <summary>The raid as it is played: your four, ten of theirs, and three more who come when the alarm goes.</summary>
    /// <param name="night">Which night it is: where on its round the patrol happens to be.</param>
    /// <param name="way">The way in the squad has chosen: the group of a start place, "gate", "gap", "rear" or "pad". Null for the first there is.</param>
    /// <param name="model">How hard they are to be: give it here as well as to the mind, for how well they shoot. Null for normal.</param>
    public static IReadOnlyList<RosterEntry> Build(Site site, int night = 0, string? way = null, MindModel? model = null)
        => Squad(site, way).Concat(Garrison(site, night, way).Concat(Relief(site)).Select(e => e with { Stats = e.Stats with { Aim = e.Stats.Aim + (model?.Marksmanship ?? 0) } })).ToList();

    /// <summary>Where the squad starts for a way in.</summary>
    public static Place StartFor(Site site, string? way)
    {
        var starts = site.Places.Where(p => p.Kind == PlaceKind.Start).ToList();
        return starts.FirstOrDefault(p => p.Group == way) ?? starts[0];
    }

    public static IEnumerable<RosterEntry> Squad(Site site, string? way = null)
    {
        var start = StartFor(site, way);
        RosterEntry One(string name, Role role, Firearm weapon, double dx, double dz, SoldierStats stats, int grenades = 0) => new()
        {
            Name = name, Side = Side.Player, Role = role, Weapon = weapon, At = new Point(start.At.X + dx, start.At.Z + dz), Facing = start.FacingDegrees,
            Stance = Stance.Crouching, Stats = stats, Alertness = Alertness.Alert, Grenades = grenades,
        };
        yield return One("Morgan", Role.Leader, Armoury.Carbine, 0, 0, new SoldierStats { Initiative = 12, Perception = 11, Aim = 11, HitPoints = 32 }, 1);
        yield return One("Reyes", Role.Scout, Armoury.Smg, 1.8, -1.2, new SoldierStats { Initiative = 15, Perception = 13, Aim = 10, HitPoints = 28, Loudness = 0.6, Costs = CostProfile.Scout }, 1);
        yield return One("Okafor", Role.Gunner, Armoury.AutoRifle, -1.5, 1.8, new SoldierStats { Initiative = 9, Perception = 9, Aim = 11, HitPoints = 36, Loudness = 1.2, Costs = new CostProfile { Movement = 1.2 } }, 1);
        yield return One("Lindqvist", Role.Marksman, Armoury.LongRifle, 0.6, 2.4, new SoldierStats { Initiative = 10, Perception = 12, Aim = 14, HitPoints = 28 });
    }

    public static IEnumerable<RosterEntry> Garrison(Site site, int night = 0, string? way = null)
    {
        // The patrol starts anywhere but beside the squad's own hiding place.
        var hiding = StartFor(site, way).At;
        var beats = new[] { 7, 9, 6, 1, 8, 10, 2, 3, 4, 5 }.Select(n => site.Places.FirstOrDefault(p => p.Id == $"patrol-{n}")).Where(p => p is not null && p.At.DistanceTo(hiding) > 38).Take(6).ToList();
        var beat = beats.Count == 0 ? "patrol-7" : beats[((night % beats.Count) + beats.Count) % beats.Count]!.Id;
        RosterEntry At(string place, string name, Role role, Firearm weapon, SoldierStats? stats = null, string? team = null, string? route = null, int grenades = 0, double dx = 0)
        {
            var p = site.Places.First(x => x.Id == place);
            return new RosterEntry
            {
                Name = name, Side = Side.Hostile, Role = role, Weapon = weapon, At = new Point(p.At.X + dx, p.At.Z), Facing = p.FacingDegrees, Stats = stats ?? Guard,
                Alertness = Alertness.Relaxed, Grenades = grenades, Assignment = new Assignment(place, route, team),
                Activity = role switch { Role.Trooper => Activity.Resting, Role.Patrolman => Activity.Patrolling, Role.Officer => Activity.Idle, _ => Activity.Guarding },
            };
        }

        yield return At("post-gate", "Vasik", Role.Sentry, Armoury.GuardRifle);
        yield return At("post-tower", "Drum", Role.Watchman, Armoury.GuardBeam, Guard with { Perception = 12, Aim = 6 });
        yield return At("post-pad", "Sorel", Role.Sentry, Armoury.GuardBeam);
        yield return At("post-core", "Hale", Role.Sentry, Armoury.GuardRifle, Guard with { HitPoints = 26 });
        yield return At("post-officer", "Lt. Brandt", Role.Officer, Armoury.Sidearm, Guard with { Initiative = 12, Perception = 11, Aim = 6, HitPoints = 24 });
        yield return At(beat, "Ilic", Role.Patrolman, Armoury.GuardRifle, route: "round", team: "patrol");
        yield return At(beat, "Marek", Role.Patrolman, Armoury.GuardBeam, route: "round", team: "patrol", dx: 1.6);
        yield return At("rest-table-a", "Tomas", Role.Trooper, Armoury.GuardRifle, Guard with { Aim = 6, HitPoints = 25 }, "off-duty", grenades: 1);
        yield return At("rest-table-b", "Brok", Role.Trooper, Heavy, Guard with { Initiative = 8, HitPoints = 29, Costs = new CostProfile { Movement = 1.2 } }, "off-duty");
        yield return At("rest-bunk", "Jansa", Role.Trooper, Armoury.GuardRifle, Guard with { Aim = 6, HitPoints = 25 }, "off-duty");
    }

    public static IEnumerable<RosterEntry> Relief(Site site)
    {
        var p = site.Places.First(x => x.Kind == PlaceKind.Relief);
        RosterEntry One(string name, Firearm weapon, double dx, double dz, int hp, int grenades = 0) => new()
        {
            Name = name, Side = Side.Hostile, Role = Role.Trooper, Weapon = weapon, At = new Point(p.At.X + dx, p.At.Z + dz), Facing = p.FacingDegrees,
            Stats = Guard with { Aim = 6, HitPoints = hp }, Alertness = Alertness.Alert, Grenades = grenades, Relief = true, Assignment = new Assignment(Team: "relief"),
        };
        yield return One("Sgt. Kovar", Armoury.GuardRifle, 0, 0, 26, 1);
        yield return One("Pell", Armoury.GuardBeam, 1.6, 1, 24);
        yield return One("Anders", Heavy, -1.4, 1.6, 29);
    }

    /// <summary>Their automatic rifle: the squad's own gun in rougher hands.</summary>
    public static readonly Firearm Heavy = Armoury.AutoRifle with { Name = "Squad gun", Damage = 13, Accuracy = 0.7 };
}

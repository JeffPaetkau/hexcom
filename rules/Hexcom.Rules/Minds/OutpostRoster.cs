using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Minds;

/// <summary>Who fights the raid, on both sides at once.</summary>
public enum Force
{
    /// <summary>Everybody alike: the same body, the same skill, the same service rifle. Only what each is there to do differs.</summary>
    Trainees,

    /// <summary>Everybody with his own strengths and his own weapon.</summary>
    Specialists,
}

/// <summary>Who is at the relay station tonight, and who is coming for the core. Positions come from the site's named places.</summary>
public static class OutpostRoster
{
    /// <summary>A trainee, on either side. Whoever changes this changes it for all of them, and that is the point of it.</summary>
    public static readonly SoldierStats Trainee = new() { Initiative = 10, Perception = 10, Aim = 10, HitPoints = 26 };

    public static readonly SoldierStats Guard = new() { Initiative = 9, Perception = 10, Aim = 2, HitPoints = 24 };

    /// <summary>The raid as it is played: your four, up to ten of theirs, and up to three more who come when the alarm goes.</summary>
    /// <param name="night">Which night it is: where on its round the patrol happens to be.</param>
    /// <param name="way">The way in the squad has chosen: the group of a start place, "gate", "gap", "rear" or "pad". Null for the gap.</param>
    /// <param name="model">How hard they are to be: give it here as well as to the mind, for how well they shoot, or among trainees how many they are. Null for normal.</param>
    public static IReadOnlyList<RosterEntry> Build(Site site, int night = 0, string? way = null, MindModel? model = null, Force force = Force.Trainees)
        => force == Force.Trainees ? Trainees(site, night, way, model ?? MindModel.Normal) : Specialists(site, night, way, model);

    /// <summary>
    /// The same people in the same places with the same orders, and nothing to choose between them. A harder raid has more of them and more of them with
    /// grenades, never better ones.
    /// </summary>
    private static IReadOnlyList<RosterEntry> Trainees(Site site, int night, string? way, MindModel model)
        => Squad(site, way).Select(e => e with { Title = e.Role == Role.Leader ? "Trainee, leading" : "Trainee", Grenades = 1, Smokes = 1, Sidearm = Armoury.QuietPistol, SidearmMagazines = 1, Gases = e.Name is "Morgan" or "Reyes" ? 1 : 0 })
            .Concat(Garrison(site, night, way).Concat(Relief(site)).Where(e => !SecondMen.Take(Everybody - model.Men).Contains(e.Name))
                .Select(e => WithKit(e, model)))
            .Select(e => e with { Stats = Trainee, Weapon = Armoury.ServiceRifle }).ToList();

    private const int Everybody = 13;

    /// <summary>
    /// Who is left out first when there are fewer of them: the second of each lot, so that every job is still done, and last
    /// the one at the back door, who does more than anybody to keep a quiet squad out.
    /// </summary>
    private static readonly string[] SecondMen = { "Anders", "Brok", "Marek", "Pell", "Jansa" };

    /// <summary>Who has the grenades when there are not enough for all: those who come for the squad rather than those who stand and wait.</summary>
    private static readonly string[] Throwers = { "Sgt. Kovar", "Tomas" };

    private static RosterEntry WithKit(RosterEntry e, MindModel model)
    {
        var kit = model.Kits >= model.Men || Throwers.Take(model.Kits).Contains(e.Name) ? 1 : 0;
        return e with { Grenades = kit, Smokes = kit };
    }

    private static IReadOnlyList<RosterEntry> Specialists(Site site, int night, string? way, MindModel? model)
        => Squad(site, way).Concat(Garrison(site, night, way).Concat(Relief(site)).Select(e => e with { Stats = e.Stats with { Aim = e.Stats.Aim + (model?.Marksmanship ?? 0) } })).ToList();

    /// <summary>The places the squad starts from for a way in, one each where there are enough.</summary>
    public static IReadOnlyList<Place> StartsFor(Site site, string? way)
    {
        var starts = site.Places.Where(p => p.Kind == PlaceKind.Start).ToList();
        var own = starts.Where(p => p.Group == (way ?? "gap")).ToList();
        return own.Count > 0 ? own : starts;
    }

    public static IEnumerable<RosterEntry> Squad(Site site, string? way = null)
    {
        var starts = StartsFor(site, way);
        var next = 0;
        RosterEntry One(string name, Role role, Firearm weapon, double dx, double dz, SoldierStats stats, int grenades = 0)
        {
            var own = next < starts.Count && starts.Count >= 4;
            var place = own ? starts[next] : starts[0];
            next++;
            return new RosterEntry
            {
                Name = name, Side = Side.Player, Role = role, Weapon = weapon, At = own ? place.At : new Point(place.At.X + dx, place.At.Z + dz), Facing = place.FacingDegrees,
                Stance = Stance.Crouching, Stats = stats, Alertness = Alertness.Alert, Grenades = grenades,
                // One smoke each for the two who go first.
                Smokes = name is "Morgan" or "Reyes" ? 1 : 0,
                // The scout has a set on their channel.
                Listens = role == Role.Scout,
            };
        }

        yield return One("Morgan", Role.Leader, Armoury.Carbine, 0, 0, new SoldierStats { Initiative = 12, Perception = 11, Aim = 11, HitPoints = 32 }, 1);
        yield return One("Reyes", Role.Scout, Armoury.Smg, 1.8, -1.2, new SoldierStats { Initiative = 15, Perception = 13, Aim = 10, HitPoints = 28, Loudness = 0.6, Costs = CostProfile.Scout }, 1);
        yield return One("Okafor", Role.Gunner, Armoury.AutoRifle, -1.5, 1.8, new SoldierStats { Initiative = 9, Perception = 9, Aim = 11, HitPoints = 36, Loudness = 1.2, Costs = new CostProfile { Movement = 1.2 } }, 1);
        yield return One("Lindqvist", Role.Marksman, Armoury.LongRifle, 0.6, 2.4, new SoldierStats { Initiative = 10, Perception = 12, Aim = 14, HitPoints = 28 });
    }

    /// <summary>
    /// Where on its round the patrol may be when the squad arrives, for each way in: out of sight, more than thirty metres off, and not about to
    /// come by in the first two rounds. Nobody is to be found out before he has done anything. Walk it through again before adding a stop.
    /// </summary>
    private static int[] BeatsFor(string? way) => way switch
    {
        "gate" => new[] { 7, 9, 6, 8 },
        "rear" => new[] { 9, 1, 8, 10 },
        "pad" => new[] { 1, 6, 10, 2 },
        _ => new[] { 9, 7, 1, 8, 10 },
    };

    public static IEnumerable<RosterEntry> Garrison(Site site, int night = 0, string? way = null)
    {
        var beats = BeatsFor(way);
        var beat = $"patrol-{beats[((night % beats.Length) + beats.Length) % beats.Length]}";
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

        yield return At("post-gate", "Vasik", Role.Sentry, Armoury.GuardRifle, Guard with { Aim = 0, HitPoints = 20 });
        yield return At("post-tower", "Drum", Role.Watchman, Armoury.GuardBeam, Guard with { Perception = 12, Aim = 1, HitPoints = 20 });
        yield return At("post-pad", "Sorel", Role.Sentry, Armoury.GuardBeam, Guard with { Aim = 5, HitPoints = 28 });
        // The back door, which is the one that a squad coming quietly makes for. Round the corner from the rocks behind the wall, so that whoever
        // starts there is not looked at before he has done anything.
        yield return At("post-door", "Jansa", Role.Sentry, Armoury.GuardRifle, Guard with { Perception = 13, Aim = 9, HitPoints = 26 }) with
            { At = new Point(1.5, -21.5), Facing = 20, Assignment = new Assignment() };
        yield return At("post-core", "Hale", Role.Sentry, Armoury.GuardRifle, Guard with { Perception = 14, Aim = 9, HitPoints = 28 });
        yield return At("post-officer", "Lt. Brandt", Role.Officer, Armoury.Sidearm, Guard with { Initiative = 12, Perception = 13, Aim = 8, HitPoints = 26 });
        yield return At(beat, "Ilic", Role.Patrolman, Armoury.GuardRifle, Guard with { Perception = 13 }, route: "round", team: "patrol");
        yield return At(beat, "Marek", Role.Patrolman, Armoury.GuardBeam, Guard with { Perception = 13 }, route: "round", team: "patrol", dx: 1.6);
        yield return At("rest-table-a", "Tomas", Role.Trooper, Armoury.GuardRifle, Guard with { Perception = 13, Aim = 4, HitPoints = 24 }, "off-duty", grenades: 1);
        yield return At("rest-table-b", "Brok", Role.Trooper, Heavy, Guard with { Initiative = 8, HitPoints = 29, Costs = new CostProfile { Movement = 1.2 } }, "off-duty") with { Smokes = 1 };
    }

    public static IEnumerable<RosterEntry> Relief(Site site)
    {
        var p = site.Places.First(x => x.Kind == PlaceKind.Relief);
        RosterEntry One(string name, Firearm weapon, double dx, double dz, int hp, int grenades = 0) => new()
        {
            Name = name, Side = Side.Hostile, Role = Role.Trooper, Weapon = weapon, At = new Point(p.At.X + dx, p.At.Z + dz), Facing = p.FacingDegrees,
            Stats = Guard with { Aim = 1, HitPoints = hp }, Alertness = Alertness.Alert, Grenades = grenades, Relief = true, Assignment = new Assignment(Team: "relief"),
        };
        yield return One("Sgt. Kovar", Armoury.GuardRifle, 0, 0, 26, 1) with { Smokes = 1 };
        yield return One("Pell", Armoury.GuardBeam, 1.6, 1, 24);
        yield return One("Anders", Heavy, -1.4, 1.6, 29);
    }

    /// <summary>Their automatic rifle: the squad's own gun in rougher hands.</summary>
    public static readonly Firearm Heavy = Armoury.AutoRifle with { Name = "Squad gun", Damage = 12, Accuracy = 0.64 };
}

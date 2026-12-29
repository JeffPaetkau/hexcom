using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Grounds;

namespace Hexcom.Rules.Battles;

/// <summary>What a shot may do to one of the shooter's own.</summary>
/// <param name="Chance">That at least one round of the burst hits him.</param>
public sealed record FriendRisk(int Soldier, string Name, double Chance);

// Bodies in the line of a shot. Nobody is made of air: a round that comes to a body is stopped by it, whoever's it is. It is never forbidden to fire past one's
// own; how much of the target he covers is taken from the chance, and it is he who is hit then.
public sealed partial class Battle
{
    /// <summary>Half the width of somebody's trunk and of his head, as far as a round is concerned, and how much of his height is head.</summary>
    private const double TrunkHalf = 0.24, HeadHalf = 0.12, HeadHigh = 0.28;

    /// <summary>The share of the way along a line at which it goes into somebody's body, or null.</summary>
    private double? Strikes(Spot a, Spot b, Soldier body)
    {
        var feet = Field.Stand(body.Where);
        double dx = b.X - a.X, dz = b.Z - a.Z, length = Math.Sqrt(dx * dx + dz * dz);
        if (length < 1e-6) return null;
        double along = ((feet.X - a.X) * dx + (feet.Z - a.Z) * dz) / length, off = Math.Abs((feet.X - a.X) * dz - (feet.Z - a.Z) * dx) / length;

        // Not one who is beside the muzzle or behind it.
        if (along < 0.25 || along >= length || off > TrunkHalf) return null;
        var up = a.Y + (b.Y - a.Y) * along / length - feet.Y;
        var tall = Body.Height(body.Stance);
        return up > 0 && up <= tall && off <= (up > tall - HeadHigh ? HeadHalf : TrunkHalf) ? along / length : null;
    }

    /// <summary>Whom a round on its way from one place to another comes to first.</summary>
    private (Soldier Who, double At)? Between(Spot a, Spot b, IEnumerable<Soldier> bodies)
    {
        (Soldier, double)? first = null;
        foreach (var body in bodies)
            if (Strikes(a, b, body) is { } t && (first is not { } had || t < had.Item2)) first = (body, t);
        return first;
    }

    /// <summary>Who stops the round that was to break a pane, standing on this side of it, and where.</summary>
    private (Soldier Who, Spot At)? BeforeTheGlass(Field field, Spot eye, Spot aimed, WeaponFamily family, IEnumerable<Soldier> bodies)
    {
        if (Between(eye, aimed, bodies) is not { } first) return null;
        var at = eye.Towards(aimed, first.At);
        return field.Fly(eye, aimed, family, stopsOnGlass: true) is { Struck: Struck.Glass } pane && eye.DistanceTo(pane.At) < eye.DistanceTo(at) ? null : (first.Who, at);
    }

    /// <summary>
    /// Whether a round that has missed hits somebody it passes, and where. Whoever stands right in its way it hits for certain, however near the muzzle; whom it only goes
    /// close by it hits by chance, but not those at the shooter's elbow.
    /// </summary>
    private double? Endangers(Spot eye, Spot past, Soldier shooter, Soldier other, out bool surely)
    {
        surely = true;
        if (Strikes(eye, past, other) is { } t) return t;
        surely = false;
        return Metres(shooter.Where, other.Where) < 2 ? null : Passes(eye, past, other, 0.35);
    }

    /// <summary>Everybody who may stand in the way of a shot, as far as the shooter's side can tell.</summary>
    private List<Soldier> KnownBodies(Soldier shooter, Soldier target)
        => _everyone.Where(o => o != shooter && o != target && o.InPlay && (o.Side == shooter.Side || InViewOf(shooter.Side, o))).ToList();

    /// <summary>How much of what a shooter can get at of his target is covered by each of those who stand between.</summary>
    private Dictionary<Soldier, double> Covering(Field field, Spot eye, Spot feet, Stance stance, Spot? head, WeaponFamily family, IReadOnlyList<Soldier> bodies)
    {
        var covering = new Dictionary<Soldier, double>();
        if (!bodies.Any(b => Sites.Plan.DistanceTo(eye.Plan, feet.Plan, Field.Stand(b.Where).Plan) < 0.6)) return covering;
        var parts = field.OpenParts(eye, feet, stance, family, head);
        var all = parts.Sum(p => p.Share);
        foreach (var part in parts)
            if (Between(eye, part.At, bodies) is { } first) covering[first.Who] = covering.GetValueOrDefault(first.Who) + part.Share / all;
        return covering;
    }

    /// <summary>
    /// What a burst may do to each of his own: by the rounds that would have hit, had he not stood there, and by those that miss, wherever they may go.
    /// </summary>
    /// <param name="chances">Of each round, as if there were nobody between.</param>
    /// <param name="before">Whoever takes the round that was meant for a pane.</param>
    private IReadOnlyList<FriendRisk> Risks(Field field, Soldier shooter, Spot eye, Spot chest, double range, WeaponFamily family, IReadOnlyList<double> chances, IReadOnlyDictionary<Soldier, double> covering, IReadOnlyList<Soldier> bodies,
        Soldier? before)
    {
        if (before is not null) return before.Side == shooter.Side ? new[] { new FriendRisk(before.Id, before.Name, 1) } : Array.Empty<FriendRisk>();

        var length = Math.Max(1e-6, eye.Plan.DistanceTo(chest.Plan));
        double fx = (chest.X - eye.X) / length, fz = (chest.Z - eye.Z) / length;

        // Only those whom a round that goes wide could come near.
        var near = bodies.Where(b =>
        {
            var feet = Field.Stand(b.Where);
            double x = feet.X - eye.X, z = feet.Z - eye.Z, along = x * fx + z * fz;
            return along > 0 && along < length + 62 && Math.Abs(x * fz - z * fx) < 0.36 + (1 + range / 40) * along / length;
        }).ToList();
        if (chances.Count == 0 || !near.Any(b => b.Side == shooter.Side)) return Array.Empty<FriendRisk>();

        // The ways a miss can go, evenly spread as the dice spread them.
        const int wide = 5, high = 5;
        var missed = new Dictionary<Soldier, double>();
        foreach (var side in new[] { -1, 1 })
        for (var w = 0; w < wide; w++)
        for (var h = 0; h < high; h++)
        {
            var by = side * (0.4 + (w + 0.5) / wide * (0.6 + range / 40));
            var past = eye.Towards(new Spot(chest.X - by * fz, chest.Y - 0.5 + (h + 0.5) / high * 1.4, chest.Z + by * fx), 1 + 60 / Math.Max(1, range));
            var met = near.Select(b => (Who: b, At: Endangers(eye, past, shooter, b, out var surely), Surely: surely)).Where(m => m.At is not null).OrderBy(m => m.At).ToList();
            if (met.Count == 0) continue;
            var reach = eye.DistanceTo(field.Fly(eye, past, family, stopsOnGlass: true).At) / Math.Max(1e-6, eye.DistanceTo(past));
            var goesOn = 1.0 / (2 * wide * high);
            foreach (var (who, at, surely) in met)
            {
                if (at >= reach) break;
                var hit = goesOn * (surely ? 1 : Rules.Shooting.Stray);
                missed[who] = missed.GetValueOrDefault(who) + hit;
                goesOn -= hit;
            }
        }

        return near.Where(b => b.Side == shooter.Side)
            .Select(b => new FriendRisk(b.Id, b.Name, 1 - chances.Aggregate(1.0, (none, c) => none * (1 - Math.Clamp(c * covering.GetValueOrDefault(b) + (1 - c) * missed.GetValueOrDefault(b), 0, 1)))))
            .Where(r => r.Chance >= 0.005).OrderByDescending(r => r.Chance).ToList();
    }
}

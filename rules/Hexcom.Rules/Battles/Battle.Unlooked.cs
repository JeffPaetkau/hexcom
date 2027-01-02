using System;
using System.Linq;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Battles;

// Rooms nobody of ours has looked into. A man sent to a doorway stands before whoever is in there, and the squad should know beforehand that it knows nothing of them.
public sealed partial class Battle
{
    /// <summary>From further off a dark room is no news: it is the man in the doorway, or beside the window, who is caught by it.</summary>
    private const double BeforeARoom = 2.5;

    /// <summary>How far in from there he would be looking, metres.</summary>
    private const double IntoTheRoom = 6;

    /// <summary>
    /// Whether somebody of the squad would, in a place, have a room before him that none of them has looked into this round: through an open door, an arch
    /// or a window, or because he stands in it. A door that is shut is not asked about, see <see cref="DoorPlan.Unseen"/>. It says nothing about whether anybody is there.
    /// </summary>
    internal bool BeforeUnlooked(Hex at, Stance stance)
    {
        var field = FieldOf(Side.Player);
        var feet = field.Stand(at).Plan;
        // A room somebody looked into from its door and has left again is no news: what is seen from just inside that door goes with it.
        var looked = _lookedIn.Where(l => l.Value == Round).Select(l => l.Key.Beyond).ToList();
        var steps = (int)Math.Ceiling(BeforeARoom + IntoTheRoom);

        for (var dq = -steps; dq <= steps; dq++)
            for (var dr = Math.Max(-steps, -dq - steps); dr <= Math.Min(steps, -dq + steps); dr++)
            {
                var room = new Hex(at.Q + dq, at.R + dr);
                if (room == at || field.BuildingAt(room) is not { } inside || !field.CanStand(room)) continue;
                var there = field.Stand(room).Plan;
                if (there.DistanceTo(feet) > IntoTheRoom) continue;
                if (field.BuildingAt(at) != inside && !Near(field, inside, feet)) continue;
                if (looked.Any(l => l == room || field.Exposure(l, Stance.Standing, room, Stance.Standing) >= Rules.Noticing.RoomExposure) || Squad.Any(o => o.InPlay && SeesInto(o, room))) continue;
                if (field.Exposure(at, stance, room, Stance.Standing) >= Rules.Noticing.RoomExposure) return true;
            }

        return false;
    }

    /// <summary>He stands right at its wall.</summary>
    private static bool Near(Field field, Building house, Point feet)
    {
        for (var i = 0; i < house.Outline.Count; i++)
            if (feet.DistanceTo(Nearest(house.Outline[i], house.Outline[(i + 1) % house.Outline.Count], feet)) <= BeforeARoom) return true;
        return false;
    }

    private static Point Nearest(Point a, Point b, Point p)
    {
        double dx = b.X - a.X, dz = b.Z - a.Z, all = dx * dx + dz * dz;
        var t = all <= 0 ? 0 : Math.Clamp(((p.X - a.X) * dx + (p.Z - a.Z) * dz) / all, 0, 1);
        return new Point(a.X + t * dx, a.Z + t * dz);
    }
}

public sealed partial class SideView
{
    /// <summary>
    /// Whether the way of a move ends with a room before him that nobody of ours has looked into this round: on the doorway itself and beside a window, not one hex later.
    /// It says nothing about whether anybody is in there.
    /// </summary>
    public bool EndsBlind(OrderPlan move)
        => Side == Side.Player && move is { Allowed: true, Move: { Steps: { Count: > 0 } steps } way }
           && _battle.BeforeUnlooked(steps[^1].Where.Hex, way.Gait == Gait.Crouched ? Stance.Crouching : Stance.Standing);

    /// <summary>
    /// What each known guard makes of one of ours where he stands: only what he would see, since nobody hears somebody standing. Those who would make nothing of it are not in the list.
    /// </summary>
    public System.Collections.Generic.IReadOnlyList<Noticed> NoticesHim(int soldier)
        => _battle.Everyone[soldier] is { InPlay: true } s && s.Side == Side
            ? _battle.NoticesOf(s, s.Where, s.Stance == Stance.Crouching ? Gait.Crouched : Gait.Walk).Where(n => !n.ByEar).ToList() : Array.Empty<Noticed>();
}

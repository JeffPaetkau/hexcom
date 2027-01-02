using System;
using System.Collections.Generic;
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

    /// <summary>For so many rounds a look holds: whoever is in there now came since, and then the squad has most likely heard of it. Said for longer it is not believed any more.</summary>
    private const int LooksHold = 2;

    /// <summary>So much of a room, in hexes: a corner behind a cupboard is no room.</summary>
    private const int WorthSaying = 4;

    /// <summary>Whoever of ours is so near, metres, and sees anything of a place at all, is in the room with it.</summary>
    private const double SameRoom = 8;

    /// <summary>From where the squad has looked about, and in which round last. What they saw from there is asked only when somebody is to be sent in.</summary>
    private readonly Dictionary<(Where At, Stance Stance), int> _lookedFrom = new();

    private bool StillHolds(int round) => Round - round <= LooksHold;

    /// <summary>Whether one of ours has this place before him, or had it in the last rounds.</summary>
    private Glance Looked(Field field, Hex room, IReadOnlyList<Hex> doors, IReadOnlyList<(Where At, Stance Stance)> stood)
    {
        if (Squad.Any(o => o.InPlay && (o.Hex == room || Metres(o.Where, room) <= SameRoom && field.Exposure(o.Where, Stance.Standing, room, Stance.Standing) > 0))) return Glance.Room;
        if (doors.Any(l => l == room || field.Exposure(l, Stance.Standing, room, Stance.Standing) >= Rules.Noticing.RoomExposure)) return Glance.Room;
        foreach (var (from, stance) in stood)
            if (from.Hex == room || Metres(from, room) <= Rules.Noticing.FarthestMetres && field.Exposure(from, stance, room, Stance.Standing) >= Rules.Noticing.RoomExposure)
                return Metres(from, room) <= SameRoom ? Glance.Room : Glance.Strip;
        return Glance.None;
    }

    /// <summary>What a look at a place was worth: from across the yard it is the strip one sees through the door and no more, from close by it is the room.</summary>
    private enum Glance { None, Strip, Room }

    /// <summary>
    /// Whether somebody of the squad would, in a place, have a room before him that none of them has looked into in the last rounds, and none is in: through an open door, an arch
    /// or a window, or because he stands in it. A door that is shut is not asked about, see <see cref="DoorPlan.Unseen"/>. It says nothing about whether anybody is there.
    /// </summary>
    internal bool BeforeUnlooked(Hex at, Stance stance)
    {
        var field = FieldOf(Side.Player);
        var feet = field.Stand(at).Plan;
        // A door that has been shut since hides the room again, but not what was seen: what is seen from just inside it goes with that look.
        var doors = _lookedIn.Where(l => StillHolds(l.Value)).Select(l => l.Key.Beyond).Distinct().ToList();
        var stood = _lookedFrom.Where(l => StillHolds(l.Value)).Select(l => l.Key).OrderBy(l => Metres(l.At, at)).ToList();
        var (known, unknown) = (new List<Hex>(), new List<Hex>());
        var steps = (int)Math.Ceiling(BeforeARoom + IntoTheRoom);

        for (var dq = -steps; dq <= steps; dq++)
            for (var dr = Math.Max(-steps, -dq - steps); dr <= Math.Min(steps, -dq + steps); dr++)
            {
                var room = new Hex(at.Q + dq, at.R + dr);
                if (room == at || field.BuildingAt(room) is not { } inside || !field.CanStand(room)) continue;
                var there = field.Stand(room).Plan;
                if (there.DistanceTo(feet) > IntoTheRoom) continue;
                if (field.BuildingAt(at) != inside && !Near(field, inside, feet)) continue;
                if (field.Exposure(at, stance, room, Stance.Standing) < Rules.Noticing.RoomExposure) continue;
                var look = Looked(field, room, doors, stood);
                if (look == Glance.None) unknown.Add(room);
                else if (look == Glance.Room) known.Add(room);
            }

        // Who has seen the middle of a room from its door has looked into it, and the corners beside the door are no other room.
        var some = known.Where((_, i) => i % Math.Max(1, known.Count / 6) == 0).ToList();
        unknown.RemoveAll(u => some.Any(k => field.Exposure(k, Stance.Standing, u, Stance.Standing) >= Rules.Noticing.RoomExposure));
        return unknown.Count >= WorthSaying;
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
    /// Whether the way of a move ends with a room before him that nobody of ours has looked into in this round or the two before, and nobody of ours is in: on the doorway itself and beside a window, not one hex later.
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

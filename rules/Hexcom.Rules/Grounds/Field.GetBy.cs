using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Grounds;

/// <summary>How somebody gets by a friend where there is no room for two abreast.</summary>
public enum Passing
{
    /// <summary>He turns side-on.</summary>
    SideOn,

    /// <summary>The friend is down on one knee: he leans over him, his legs beside him.</summary>
    LeaningOver,
}

/// <summary>
/// A friend makes room for somebody walked by hand, and goes back to where he stood. It is for the picture alone: in the rules he has not moved, sees and
/// shoots and is seen and shot at from his own place all the while, and faces and watches as before.
/// </summary>
/// <param name="Soldier">Who makes room.</param>
/// <param name="For">Who gets by.</param>
/// <param name="Home">Where he stands, before and after.</param>
/// <param name="Aside">Where he goes meanwhile. The same as <paramref name="Home"/> if there is no need.</param>
/// <param name="Leaves">The tick of the move at which he begins to step aside, in the count of <see cref="PathStep.Tick"/>.</param>
/// <param name="There">When he has got there.</param>
/// <param name="Returns">When he begins to go back.</param>
/// <param name="Back">When he stands where he stood.</param>
public sealed record MakesRoom(int Soldier, int For, Passing Passing, Spot Home, Spot Aside, int Leaves, int There, int Returns, int Back);

/// <summary>A friend as somebody walked by hand finds him.</summary>
/// <param name="Near">How near the middles of the two may come while one gets by the other.</param>
internal readonly record struct Mate(int Id, Spot At, double Near, Passing Passing);

/// <summary>One stretch of the way past somebody.</summary>
/// <param name="By">Whom he is right beside.</param>
/// <param name="Price">What the ground and his friends have asked for from the start of the passage to here, in points.</param>
internal readonly record struct Pace(Where To, double Metres, double Price, int Tick, int? By, Hand Room, Passing Passing);

internal sealed record Passage(IReadOnlyList<Pace> Paces, IReadOnlyList<MakesRoom> Room);

// Getting by one's own. Nobody of ours is a wall: with room enough he is walked round in a curve, and without it he makes room. That is one movement from the
// first place where both have room to the next, so that nobody is ever left standing in another.
public sealed partial class Field
{
    /// <summary>Metres ahead at which he begins to go round somebody.</summary>
    private const double SeesHimComing = 1.3;

    /// <summary>
    /// The friend in front of somebody walked by hand, if he would come too near to him by going straight on.
    /// </summary>
    internal Mate? InFront(Spot at, double bearing, IReadOnlyList<Mate> mates)
    {
        var (bx, bz) = Bearing.Vector(bearing);
        Mate? first = null;
        var least = SeesHimComing;
        foreach (var mate in mates)
        {
            if (Math.Abs(mate.At.Y - at.Y) > 1.5) continue;
            double x = mate.At.X - at.X, z = mate.At.Z - at.Z, along = x * bx + z * bz;
            if (along <= 0.02 || along >= least || Math.Abs(z * bx - x * bz) >= Prices.Shoulders || !Open(at, mate.At, 0)) continue;
            (first, least) = (mate, along);
        }

        return first;
    }

    /// <summary>The bearing that takes him round a friend with room for both, on the side he is on already if he can; null if there is no room on either.</summary>
    internal double? Round(Spot at, double bearing, Mate mate, IReadOnlyList<(Spot At, double Room)> bodies)
    {
        var room = Prices.Shoulders + 0.02;
        var (bx, bz) = Bearing.Vector(bearing);
        double x = mate.At.X - at.X, z = mate.At.Z - at.Z, away = Math.Sqrt(x * x + z * z);

        // To the right of the way as he goes it is (-bz, bx).
        var off = z * bx - x * bz;
        foreach (var side in off > 0.02 ? new[] { -1, 1 } : new[] { 1, -1 })
        {
            double rx = -bz * side, rz = bx * side;
            var abreast = new Point(mate.At.X + rx * room, mate.At.Z + rz * room);
            if (new[] { -0.3, 0, 0.3 }.Any(f => !Roomy(new Point(abreast.X + bx * f, abreast.Z + bz * f), at.Y, 1)) || !Open(at, new Spot(abreast.X, at.Y, abreast.Z), Prices.Squeeze)) continue;
            if (bodies.Any(b => b.At != mate.At && Math.Abs(b.At.Y - at.Y) < 1.5 && b.At.Plan.DistanceTo(abreast) < b.Room)) continue;

            // Along the line that just touches the room he needs.
            var toward = Bearing.Of(at.Plan, mate.At.Plan) ?? bearing;
            return Bearing.Wrap(toward + side * (away <= room ? 90 : Math.Asin(room / away) * 180 / Math.PI));
        }

        return null;
    }

    /// <summary>Whether somebody has room by the walls at a point. With a share of less than one he makes himself thin.</summary>
    private bool Roomy(Point p, double level, double share)
    {
        if (p.X < _minX || p.X > _maxX || p.Z < _minZ || p.Z > _maxZ) return false;
        foreach (var box in _cells[CellX(p.X) + CellZ(p.Z) * _cellsX] ?? Enumerable.Empty<Box>())
            if (!box.Gone && Clear(box, p, level) is { } clear && box.Distance(p) < clear * share - 1e-6) return false;
        return true;
    }

    private Spot Feet(Point p) => new(p.X, DeckAt(p) is >= 0 and var deck ? _decks[deck].Level : _heights.At(p.X, p.Z), p.Z);

    /// <summary>
    /// The way past the friend in front, and past whoever stands so close behind him that there is no stopping between them. It ends at the first place where all have
    /// room. Null if it cannot be done.
    /// </summary>
    /// <param name="bodies">The others, who make no room: opponents and the fallen.</param>
    /// <param name="rate">Points for what the ground asks.</param>
    /// <param name="tick">The tick at which so many points have been spent since the passage began.</param>
    internal Passage? GetBy(Where from, double bearing, Mate first, int walker, IReadOnlyList<Mate> mates, IReadOnlyList<(Spot At, double Room)> bodies, double rate, Func<double, int> tick)
    {
        var a = Stand(from);
        var toward = Bearing.Of(a.Plan, first.At.Plan) ?? bearing;

        // Along the way he is going; if that leads into a wall, along the line to his friend, which in a passage is the way it runs.
        foreach (var way in new[] { bearing, toward, toward + 15, toward - 15, toward + 30, toward - 30 })
            if (Bearing.Apart(way, bearing) <= 60 && Lane(from, a, Bearing.Wrap(way), first, walker, mates, bodies, rate, tick) is { } passage) return passage;
        return null;
    }

    private Passage? Lane(Where from, Spot a, double bearing, Mate first, int walker, IReadOnlyList<Mate> mates, IReadOnlyList<(Spot At, double Room)> bodies, double rate, Func<double, int> tick)
    {
        var (ux, uz) = Bearing.Vector(bearing);
        double rx = -uz, rz = ux;
        double start = (a.X - first.At.X) * ux + (a.Z - first.At.Z) * uz, beside = (a.X - first.At.X) * rx + (a.Z - first.At.Z) * rz;
        if (start > -0.1) return null;

        Point On(double along, double across) => new(first.At.X + ux * along + rx * across, first.At.Z + uz * along + rz * across);
        var places = new Dictionary<int, List<Spot>>();
        Passage? best = null;
        var least = double.MaxValue;
        for (var k = 0; k <= 24; k++)
        {
            // From the middle outward, to either hand.
            var lane = 0.05 * ((k + 1) / 2) * (k % 2 == 0 ? -1 : 1);
            if (Way(lane) is not { } way) continue;
            foreach (var share in new[] { 0.5, 0.75, 1, 0.25 })
            {
                if (Timed(way, lane, share) is not { } timed) continue;
                var cost = timed.Room.Sum(m => m.Home.Plan.DistanceTo(m.Aside.Plan)) * 1.5 + 0.3 * Math.Abs(lane - beside) + 0.05 * way.Count;
                if (cost < least - 1e-9) (best, least) = (timed, cost);
                break;
            }
        }

        return best;

        // Where he puts his feet, a tenth of a metre at a time, until there is room for everybody; null if he touches something, or somebody who does not make room.
        List<Spot>? Way(double lane)
        {
            var spots = new List<Spot> { a };
            var over = Math.Min(-0.15, start + 0.6);
            var last = 0.0;
            for (var along = start + 0.1; along < 3; along += 0.1)
            {
                var into = Smooth((along - start) / (over - start));
                var p = On(along, beside + (lane - beside) * into);
                if (!Fits(p, 0.62)) return null;
                spots.Add(Feet(p));
                if (mates.Any(m => m.At.Plan.DistanceTo(p) < Prices.Shoulders)) last = along;
                else if (along > Math.Max(0, last) && Ends(along, lane, spots)) return spots;
            }

            return null;
        }

        // He straightens up again: as he goes, or a hand's breadth further from the wall.
        bool Ends(double along, double lane, List<Spot> spots)
        {
            for (var inward = 0.0; inward <= 0.15; inward += 0.05)
            {
                var p = On(along, lane - Math.Sign(lane) * inward);
                if (!Roomy(p, spots[^1].Y, 1) || mates.Any(m => m.At.Plan.DistanceTo(p) < Prices.Shoulders) || Counts(Feet(p), Taken) is null) continue;
                spots[^1] = Feet(p);
                return true;
            }

            return false;
        }

        bool Fits(Point p, double share)
        {
            var level = DeckAt(p) is >= 0 and var deck ? _decks[deck].Level : _heights.At(p.X, p.Z);
            return Math.Abs(level - a.Y) < 1.5 && Roomy(p, level, share) && bodies.All(b => Math.Abs(b.At.Y - level) > 1.5 || b.At.Plan.DistanceTo(p) >= b.Room);
        }

        bool Taken(Hex hex) => mates.Any(m => m.At.Plan.Hex() == hex);

        // When he is where, and where the others go meanwhile. The points for each friend are the time he takes over it: a share of them going in, the rest coming out.
        Passage? Timed(List<Spot> way, double lane, double share)
        {
            var passed = mates.Where(m => way.Any(p => p.Plan.DistanceTo(m.At.Plan) < Prices.Shoulders)).OrderBy(m => Along(m.At)).ToList();
            if (passed.Count == 0) return null;

            var prices = new double[way.Count];
            double ground = 0;
            for (var i = 1; i < way.Count; i++)
            {
                double metres = way[i - 1].Plan.DistanceTo(way[i].Plan), rise = way[i].Y - way[i - 1].Y;
                if (Math.Abs(rise) > Math.Max(Prices.StepOver, metres * Prices.MaxGrade) || metres > 0.05 && DeckAt(way[i].Plan) < 0 && Math.Abs(rise) / metres > Math.Max(Prices.MaxGrade, _heights.GradeAt(a.X, a.Z))) return null;
                var metre = DeckAt(way[i].Plan) < 0 && Site.Ground.SurfaceAt(way[i].X, way[i].Z) == Surface.Paved ? Prices.PavedMetre : Prices.Metre;
                ground += (metre * metres + (rise > 0 ? Prices.Up * rise : Prices.Down * -rise)) * rate;
                var more = passed.Sum(m => Prices.PastFriend * (share * Smooth((Along(way[i]) - Along(m.At) + 0.6) / 0.4) + (1 - share) * Smooth((Along(way[i]) - Along(m.At) - 0.15) / 0.4)));
                prices[i] = ground + more;
            }

            prices[^1] = ground + Prices.PastFriend * passed.Count;
            var ticks = prices.Select(p => tick(p)).ToArray();
            var begins = tick(0);
            ticks[0] = begins;
            var lasts = ticks[^1] - begins;

            // Where he is at every half tick.
            var at = new Point[2 * lasts + 1];
            for (int t = 0, i = 0; t < at.Length; t++)
            {
                var now = begins + t / 2.0;
                while (i + 1 < ticks.Length - 1 && ticks[i + 1] <= now) i++;
                var part = ticks[i + 1] == ticks[i] ? 1 : Math.Clamp((now - ticks[i]) / (ticks[i + 1] - ticks[i]), 0, 1);
                at[t] = new Point(way[i].X + (way[i + 1].X - way[i].X) * part, way[i].Z + (way[i + 1].Z - way[i].Z) * part);
            }

            var room = new List<MakesRoom>();
            foreach (var mate in passed)
            {
                var close = Enumerable.Range(0, at.Length).Where(t => at[t].DistanceTo(mate.At.Plan) < Prices.Shoulders).ToList();
                if (close.Count == 0) continue;
                if (Aside(mate, close[0] / 2, (close[^1] + 1) / 2) is not { } makes) return null;
                room.Add(makes);
            }

            var paces = new List<Pace>();
            for (int i = 1, since = 0; i < way.Count; i++)
            {
                // As many pieces as there are ticks for, none longer than any other piece of a walk by hand.
                if (i < way.Count - 1 && (ticks[i] == ticks[since] || way[since].Plan.DistanceTo(way[i + 1].Plan) <= LongestPiece - 0.02)) continue;
                var middle = new Point((way[since].X + way[i].X) / 2, (way[since].Z + way[i].Z) / 2);
                var by = passed.Where(m => Plan.DistanceTo(way[since].Plan, way[i].Plan, m.At.Plan) < Prices.Shoulders).OrderBy(m => m.At.Plan.DistanceTo(middle)).Cast<Mate?>().FirstOrDefault();
                var hex = Counts(way[i], Taken) ?? (paces.Count > 0 ? paces[^1].To.Hex : from.Hex);
                paces.Add(new Pace(new Where(hex, way[i]), way[since].Plan.DistanceTo(way[i].Plan), prices[i], ticks[i], by?.Id,
                    by is { } him && (way[i].X - him.At.X) * rx + (way[i].Z - him.At.Z) * rz < 0 ? Hand.Left : Hand.Right, by?.Passing ?? Passing.SideOn));
                since = i;
            }

            return new Passage(paces, room);

            // The shortest step out of the way that keeps the two apart at every moment, there and back.
            MakesRoom? Aside(Mate mate, int nears, int gone)
            {
                foreach (var to in Places(mate))
                {
                    var far = to.Plan.DistanceTo(mate.At.Plan);
                    var takes = far < 0.01 ? 0 : Math.Max(1, (int)Math.Ceiling(far / 0.12));
                    if (2 * takes > lasts) break;
                    int leaves = Math.Max(0, nears - takes - 1), returns = Math.Max(leaves + takes, Math.Min(lasts - takes, gone + 1));
                    if (room.Any(r => r.Aside.Plan.DistanceTo(to.Plan) < Prices.Near || r.Home.Plan.DistanceTo(to.Plan) < Prices.Near)) continue;
                    var apart = true;
                    for (var t = 0; t < at.Length && apart; t++)
                    {
                        var now = t / 2.0;
                        var aside = takes == 0 ? 0 : Math.Clamp(Math.Min((now - leaves) / takes, (returns + takes - now) / takes), 0, 1);
                        var him = new Point(mate.At.X + (to.X - mate.At.X) * aside, mate.At.Z + (to.Z - mate.At.Z) * aside);
                        apart = him.DistanceTo(at[t]) >= mate.Near;
                    }

                    if (apart) return new MakesRoom(mate.Id, walker, mate.Passing, mate.At, to, begins + leaves, begins + leaves + takes, begins + returns, begins + returns + takes);
                }

                return null;
            }
        }

        double Along(Spot p) => (p.X - first.At.X) * ux + (p.Z - first.At.Z) * uz;

        // Where a friend can go to make room, the nearest first: to the wall, or in a doorway out of it.
        List<Spot> Places(Mate mate)
        {
            if (places.TryGetValue(mate.Id, out var known)) return known;
            var found = new List<Spot> { mate.At };
            for (var away = 0.1; away < Prices.MakesRoom + 1e-6; away += 0.05)
            for (var turn = 0; turn < 24; turn++)
            {
                // Straight aside before any other way, for that is how one makes room.
                var angle = (turn / 2 * 15 * (turn % 4 < 2 ? 1 : -1) + (turn % 2 == 0 ? 90 : -90)) * Math.PI / 180;
                double along = Math.Cos(angle) * away, across = Math.Sin(angle) * away;
                var p = new Point(mate.At.X + ux * along + rx * across, mate.At.Z + uz * along + rz * across);
                var to = Feet(p);
                if (Math.Abs(to.Y - mate.At.Y) > Prices.StepOver || !Roomy(p, to.Y, 0.8) || !Open(mate.At, to, 0.2)) continue;
                if (mates.Any(m => m.Id != mate.Id && m.At.Plan.DistanceTo(p) < Prices.Near) || bodies.Any(b => Math.Abs(b.At.Y - to.Y) < 1.5 && b.At.Plan.DistanceTo(p) < Math.Min(b.Room, b.At.Plan.DistanceTo(mate.At.Plan)))) continue;
                found.Add(to);
            }

            return places[mate.Id] = found;
        }

        static double Smooth(double share) => Math.Clamp(share, 0, 1) is var x ? x * x * (3 - 2 * x) : 0;
    }
}

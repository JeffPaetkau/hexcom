using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Grounds;

/// <summary>How far somebody can put his head past what he stands behind, and what shows of him then.</summary>
public static class Leaning
{
    /// <summary>How near to where he stands a corner, or a thing to look over, has to be, metres.</summary>
    public const double Beside = 0.95;

    /// <summary>The highest thing somebody crouching raises himself to look over. Behind anything higher he has to stand up.</summary>
    public const double Highest = 1.35;

    /// <summary>The share of him that shows: his head and one shoulder.</summary>
    public const double Shows = 0.2;

    /// <summary>How far past the end his eye goes, and how far off the face of the thing it keeps.</summary>
    internal const double Past = 0.2, Off = 0.1;

    /// <summary>How far he puts his head aside when told to where there is no corner.</summary>
    internal const double InTheOpen = 0.3;

    /// <summary>How far above the top his eye goes.</summary>
    internal const double Above = 0.05;

    /// <summary>How far to one side he leans from behind something round.</summary>
    internal const double PastRound = 0.6;

    /// <summary>The room a head needs, from its middle.</summary>
    internal const double Head = 0.09;

    /// <summary>How much better a look has to be before anybody leans for it, out of the three that eyes, rounds and beams add up to.</summary>
    internal const double WorthIt = 0.15;
}

// Leaning: somebody right beside a corner looks and shoots past it with little of himself showing, and so does somebody crouched close behind a
// low wall over the top of it. Whether he does it depends on who he is, which the field does not know: whoever asks says so.
public sealed partial class Field
{
    private static readonly Spot[] Nowhere = Array.Empty<Spot>();

    /// <summary>For every hex, standing and crouching, the places his eye can go besides its own. They hold until something opens, shuts or falls.</summary>
    private readonly Spot[]?[] _leans;

    /// <summary>While a door is only thought of as open nothing worked out may be kept.</summary>
    private bool _supposing;

    /// <summary>The places somebody in a hex could lean his head to: past the ends of what he is right beside, and, crouching, just over it.</summary>
    public IReadOnlyList<Spot> LeansFrom(Where hex, Stance stance) => IndexOf(hex.Hex) is >= 0 and var i ? LeansAt(i, hex, stance) : Nowhere;

    /// <summary>Where his eye is for a look, leaned out or not.</summary>
    internal Spot EyeOf(Where hex, Stance stance, Look look) => look.By > 0 ? LeansFrom(hex, stance)[look.By - 1] : Body.Eye(Stand(hex), stance);

    /// <summary>The head he leans out, if that is all a look finds of him.</summary>
    internal Spot? HeadOf(Where hex, Stance stance, Look look) => look.At > 0 ? LeansFrom(hex, stance)[look.At - 1] : null;

    private Spot[] LeansAt(int index, Where hex, Stance stance)
    {
        if (hex.Head is { } head) return new[] { head };
        if (_supposing) return FindLeans(hex, stance);
        var key = index * 2 + (stance == Stance.Crouching ? 1 : 0);
        return _leans[key] ??= FindLeans(hex, stance);
    }

    private Spot[] FindLeans(Where hex, Stance stance)
    {
        if (!CanStand(hex.Hex)) return Nowhere;
        var feet = Stand(hex);
        var eye = Body.Eye(feet, stance);
        List<Spot>? found = null;
        var over = 0.0;
        foreach (var box in _cells[CellX(feet.X) + CellZ(feet.Z) * _cellsX] ?? Enumerable.Empty<Box>())
        {
            if (box.Gone || box.Matter is not (Matter.Solid or Matter.Light) || box.Distance(feet.Plan) > Leaning.Beside) continue;
            var bottom = BaseOf(box, feet.X, feet.Z);
            var top = bottom + box.Height;
            if (bottom >= eye.Y || top - Lip < eye.Y) continue;

            if (stance == Stance.Crouching && top - feet.Y <= Leaning.Highest) over = Math.Max(over, top + Leaning.Above);
            double dx = feet.X - box.Centre.X, dz = feet.Z - box.Centre.Z;
            if (box.Round)
            {
                // Its side falls away from him, so straight to one hand or the other is past it.
                var off = Math.Sqrt(dx * dx + dz * dz);
                foreach (var hand in new[] { -1, 1 })
                    if (off > 1e-6) Add(new Spot(feet.X - hand * dz / off * Leaning.PastRound, eye.Y, feet.Z + hand * dx / off * Leaning.PastRound));
                continue;
            }

            double along = dx * box.Ux + dz * box.Uz, across = dz * box.Ux - dx * box.Uz;
            bool beyond = Math.Abs(along) > box.HalfLength, clear = Math.Abs(across) > box.HalfThickness;
            foreach (var end in new[] { -1, 1 })
            {
                // Along its face he goes past either end; standing at the end of it, past either face. Off its corner he is past it already.
                if (clear && !beyond) Try(end * box.HalfLength, Math.Sign(across) * box.HalfThickness, end * Leaning.Past, Math.Sign(across) * Leaning.Off);
                else if (beyond && !clear) Try(Math.Sign(along) * box.HalfLength, end * box.HalfThickness, Math.Sign(along) * Leaning.Off, end * Leaning.Past);
            }

            void Try(double cornerAlong, double cornerAcross, double byAlong, double byAcross)
            {
                if (Math.Sqrt((cornerAlong - along) * (cornerAlong - along) + (cornerAcross - across) * (cornerAcross - across)) > Leaning.Beside) return;
                double a = cornerAlong + byAlong, b = cornerAcross + byAcross;
                Add(new Spot(box.Centre.X + a * box.Ux - b * box.Uz, eye.Y, box.Centre.Z + a * box.Uz + b * box.Ux));
            }

            void Add(Spot spot)
            {
                if (found?.Any(f => f.Plan.DistanceTo(spot.Plan) < 0.15) != true && HeadFits(eye, spot)) (found ??= new()).Add(spot);
            }
        }

        if (over > 0 && HeadFits(eye, eye with { Y = over })) (found ??= new()).Add(eye with { Y = over });
        return found is null ? Nowhere : found.OrderBy(f => f.DistanceTo(eye)).Take(7).ToArray();
    }

    /// <summary>Whether he can move his head from one place to another without anything in the way of it, glass and mesh too.</summary>
    private bool HeadFits(Spot from, Spot to)
    {
        double low = Math.Min(from.Y, to.Y) - Leaning.Head, high = Math.Max(from.Y, to.Y) + Leaning.Head;
        foreach (var at in new[] { from.Plan, to.Plan })
            foreach (var box in _cells[CellX(at.X) + CellZ(at.Z) * _cellsX] ?? Enumerable.Empty<Box>())
            {
                if (box.Gone || !(from.Plan == to.Plan ? box.Distance(at) < Leaning.Head : box.Crosses(from.X, from.Z, to.X, to.Z, Leaning.Head, out _, out _))) continue;
                var bottom = BaseOf(box, at.X, at.Z);
                if (bottom < high && bottom + box.Height > low) return false;
            }

        return !Under(from, to.X, to.Y, to.Z);
    }

    /// <summary>
    /// A look between two of whom one or both may lean. Each of them leans the one way that gets him the better look at the other, and only if it is
    /// clearly better than from where he stands; what he then shows is his head, where that is more than shows of him anyway and the line to it is open.
    /// </summary>
    private Look LeaningLook(int i, Where eye, Stance eyeStance, Spot[] mine, int j, Where body, Stance bodyStance, Spot[] theirs)
    {
        // Whoever has been told to lean out does so whoever looks.
        if (body.Head is not null) return Best(i, eye, eyeStance, mine, j, body, bodyStance, theirs, 0);
        if (theirs.Length > 0)
        {
            var back = Best(j, body, bodyStance, theirs, i, eye, eyeStance, mine, 0);
            return Best(i, eye, eyeStance, mine, j, body, bodyStance, back.By > 0 ? theirs[(back.By - 1)..back.By] : Nowhere, Math.Max(0, back.By - 1));
        }

        return Best(i, eye, eyeStance, mine, j, body, bodyStance, Nowhere, 0);
    }

    /// <summary>The best look from an eye or any place it can be leaned to, at a body or any head it may put out.</summary>
    private Look Best(int i, Where eye, Stance eyeStance, Spot[] mine, int j, Where body, Stance bodyStance, Spot[] heads, int headsFrom)
    {
        var feet = Stand(body);
        if (eye.Head is { } put) return OrHead(put, body.Head is not null && ThroughAGap(put, feet) ? Look.None : Trace(put, feet, bodyStance)) with { By = 1 };
        var beside = body.Head is not null && ThroughAGap(Body.Eye(Stand(eye), eyeStance), feet);
        body = body with { Head = null };
        var plain = beside ? Look.None : _supposing ? Trace(Body.Eye(Stand(eye), eyeStance), feet, bodyStance) : InClearAir(eye, eyeStance, body, bodyStance);
        if (plain is { Eyes: > 0.95f, Rounds: > 0.95f, Beams: > 0.95f, Glass: false }) return plain;

        var best = OrHead(Body.Eye(Stand(eye), eyeStance), plain);
        var worth = Worth(best) + Leaning.WorthIt;
        for (var m = 0; m < mine.Length; m++)
        {
            var look = OrHead(mine[m], Trace(mine[m], feet, bodyStance));
            if (Worth(look) <= worth) continue;
            worth = Worth(look);
            best = look with { By = (byte)(m + 1) };
        }

        return best.Eyes >= plain.Eyes ? best : best with { Eyes = plain.Eyes };

        static double Worth(Look look) => look.Eyes + look.Rounds + look.Beams - (look.Glass ? 0.3 : 0);

        Look OrHead(Spot from, Look look)
        {
            for (var h = 0; h < heads.Length; h++)
            {
                if (look.Eyes >= Leaning.Shows) break;
                var head = TraceTo(from, heads[h]);
                if (Worth(head) > Worth(look)) look = head with { At = (byte)(headsFrom + h + 1) };
            }

            return look;
        }
    }

    /// <summary>
    /// Where somebody puts his eyes who is told to lean out to one side of the way he looks: past the corner he is beside, or a share of the way there; and
    /// where there is none, a little to that side, as far as there is room for his head. Null if there is no room at all.
    /// </summary>
    internal Spot? LeanTo(Where at, Stance stance, double facing, Hand side, double share, out bool round)
    {
        at = at with { Head = null };
        var eye = Body.Eye(Stand(at), stance);
        var (fx, fz) = Bearing.Vector(facing);
        var hand = side == Hand.Right ? 1 : -1;
        double Aside(Spot to) => (-(to.X - eye.X) * fz + (to.Z - eye.Z) * fx) * hand;
        var corner = LeansFrom(at, stance).Where(to => Aside(to) > 0.1).OrderByDescending(to => Aside(to) / Math.Max(0.3, to.DistanceTo(eye))).Cast<Spot?>().FirstOrDefault();
        round = corner is not null;
        if (corner is { } past) return eye.Towards(past, share);
        for (var far = Leaning.InTheOpen * share; far > 0.04; far -= 0.05)
            if (new Spot(eye.X - fz * hand * far, eye.Y, eye.Z + fx * hand * far) is var to && HeadFits(eye, to)) return to;
        return null;
    }

    /// <summary>What there is to be got at of a head put out at a spot.</summary>
    private Look TraceTo(Spot eye, Spot head)
    {
        Traced++;
        double dx = head.X - eye.X, dz = head.Z - eye.Z;
        var flat = Math.Sqrt(dx * dx + dz * dz);
        if (flat < 1e-6) return Look.None;
        Gather(eye.X, eye.Z, head.X, head.Z);
        if (!Reaches(eye, head.X, head.Y, head.Z, flat, Horizon(eye, dx, dz, flat), out var seen, out var round, out var beam, out var pane)) return Look.None;
        const float share = (float)Leaning.Shows;
        return new Look(seen ? share : 0, share * (float)round, beam ? share : 0, pane && (beam || round > 0));
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Sites;

namespace Hexcom.Rules.Grounds;

/// <summary>How tall somebody is and where the parts of him are, in each stance.</summary>
public static class Body
{
    public static double EyeHeight(Stance stance) => stance == Stance.Standing ? 1.65 : 1.10;

    public static double Height(Stance stance) => stance == Stance.Standing ? 1.80 : 1.25;

    public static double ChestHeight(Stance stance) => stance == Stance.Standing ? 1.35 : 0.88;

    /// <summary>How high a weapon is held.</summary>
    public static double MuzzleHeight(Stance stance) => stance == Stance.Standing ? 1.52 : 1.06;

    public static Spot Eye(Spot feet, Stance stance) => feet with { Y = feet.Y + EyeHeight(stance) };

    public static Spot Chest(Spot feet, Stance stance) => feet with { Y = feet.Y + ChestHeight(stance) };

    internal const double Shoulder = 0.22;

    /// <summary>The points looked for: height standing, height crouching, side, and the share of him each stands for.</summary>
    internal static readonly (double Standing, double Crouching, int Side, double Share)[] Parts =
    {
        (1.68, 1.13, 0, 0.14), (1.35, 0.88, 0, 0.26), (0.95, 0.55, 0, 0.20), (0.45, 0.25, 0, 0.20),
        (1.42, 0.92, -1, 0.10), (1.42, 0.92, 1, 0.10),
    };
}

/// <summary>How much of somebody can be got at from an eye.</summary>
/// <param name="Eyes">The share that can be seen.</param>
/// <param name="Rounds">The share a kinetic round can reach, what lies behind something light counting half.</param>
/// <param name="Beams">The share a beam can reach.</param>
/// <param name="Glass">A pane is in the way and would have to be broken first.</param>
public readonly record struct Look(float Eyes, float Rounds, float Beams, bool Glass)
{
    /// <summary>Which of the places he can lean to the eye is at, counted from one, or 0 if he looks from where he stands.</summary>
    internal byte By { get; init; }

    /// <summary>The same for the other, if his head put out is all of him that is to be got at.</summary>
    internal byte At { get; init; }

    /// <summary>How much of what there would be to see the smoke takes, 0 to 1. It is out of the shares already.</summary>
    internal float Haze { get; init; }

    /// <summary>He looks, or shoots, from a lean.</summary>
    public bool Leaning => By > 0;

    /// <summary>What there is to see of the other is the head he leans out.</summary>
    public bool AtLeaning => At > 0;

    public static readonly Look None = default;
    public static readonly Look All = new(1, 1, 1, false);

    public double For(WeaponFamily family) => family == WeaponFamily.Kinetic ? Rounds : Beams;

    /// <summary>Why somebody who can be seen cannot be hit, or not at once.</summary>
    public Stopper StoppedBy(WeaponFamily family) => Eyes > 0.02 && For(family) < 0.02 ? Stopper.EnergyFence : Glass ? Stopper.Glass : Stopper.None;
}

/// <summary>What one can see through and not shoot through.</summary>
public enum Stopper
{
    None,

    /// <summary>It stops everything, until the power is cut.</summary>
    EnergyFence,

    /// <summary>It stops the first round, which breaks it.</summary>
    Glass,
}

/// <summary>What a straight line through the field runs into first.</summary>
public readonly record struct Impact(Struck Struck, Spot At, string? Id, bool Weakened)
{
    /// <summary>The first thing it went through on its way and lost half its force in.</summary>
    public string? Through { get; init; }
}

public sealed partial class Field
{
    /// <summary>A hair off the top of everything, so that somebody crouched behind a breast-high wall can just look over it.</summary>
    private const double Lip = 0.05;

    /// <summary>More looks than this are not worth the memory.</summary>
    private const int Remembered = 2_000_000;

    private Dictionary<long, Look> _looks = new();
    private readonly List<Box> _path = new();

    /// <summary>The doors standing a crack open near the line last gathered for.</summary>
    private readonly List<Box> _gaps = new();

    /// <summary>How many looks have been worked out rather than remembered.</summary>
    public int Traced { get; private set; }

    /// <summary>The share of somebody that an eye elsewhere could see, 0 to 1, whichever way it is turned. See <see cref="LookAt"/>.</summary>
    public double Exposure(Where eye, Stance eyeStance, Where body, Stance bodyStance, bool eyeLeans = false, bool bodyLeans = false)
        => LookAt(eye, eyeStance, body, bodyStance, eyeLeans, bodyLeans).Eyes;

    /// <summary>
    /// What an eye in one hex can get at of a body in another. Remembered until a door moves, a pane breaks or the air changes. Smoke takes the
    /// same share of what can be shot at as of what can be seen: rounds go through it, but nobody aims at what he cannot see.
    /// </summary>
    /// <param name="eyeLeans">He would put his head past a corner he is right beside to look there. Only somebody awake and facing that way does.</param>
    /// <param name="bodyLeans">The other would do so to look back at him, and shows his head by it.</param>
    public Look LookAt(Where eye, Stance eyeStance, Where body, Stance bodyStance, bool eyeLeans = false, bool bodyLeans = false)
    {
        var look = InClearAir(eye, eyeStance, body, bodyStance, eyeLeans, bodyLeans);
        if (_clouds.Count == 0 || eye == body || look is { Eyes: 0, Rounds: 0, Beams: 0 }) return look;

        if (eye.Loose || body.Loose) return Through(look, (float)Clear(Body.Eye(Stand(eye), eyeStance), Body.Chest(Stand(body), bodyStance)));

        var key = KeyOf(IndexOf(eye.Hex), eyeStance, IndexOf(body.Hex), bodyStance);
        if (!_airs.TryGetValue(key, out var clear))
            _airs[key] = clear = (float)Clear(Body.Eye(Stand(eye), eyeStance), Body.Chest(Stand(body), bodyStance));
        return Through(look, clear);
    }

    /// <summary>What it would be if a door between them stood open. Nothing is changed or remembered by asking.</summary>
    internal Look LookThrough(string doorId, Where eye, Stance eyeStance, Where body, Stance bodyStance, bool eyeLeans = false, bool bodyLeans = false)
    {
        int i = IndexOf(eye.Hex), j = IndexOf(body.Hex);
        var door = _openings[doorId];
        if (door.Gone || i < 0 || j < 0 || eye == body) return LookAt(eye, eyeStance, body, bodyStance, eyeLeans, bodyLeans);

        door.Gone = _supposing = true;
        try
        {
            var look = LeaningLook(i, eye, eyeStance, eyeLeans || eye.Head is not null ? LeansAt(i, eye, eyeStance) : Nowhere, j, body, bodyStance, bodyLeans || body.Head is not null ? LeansAt(j, body, bodyStance) : Nowhere);
            return _clouds.Count == 0 ? look : Through(look, (float)Clear(Body.Eye(Stand(eye), eyeStance), Body.Chest(Stand(body), bodyStance)));
        }
        finally
        {
            door.Gone = _supposing = false;
        }
    }

    /// <summary>
    /// What something would come to with a door standing open, or shut, that may not be so. Whatever is worked out meanwhile is forgotten again, and nothing
    /// is changed by asking.
    /// </summary>
    internal T Suppose<T>(string doorId, bool open, Func<T> what)
    {
        var door = _openings[doorId];
        var ajar = door.Ajar is not null;
        if (door.Gone == open && !ajar) return what();

        var (was, looks, stood) = (Version, _looks, door.Gone);
        Version = --_supposed;
        _looks = new Dictionary<long, Look>();
        door.Gone = open;
        door.SetAjar(false);
        _loose.Clear();
        _supposing = true;
        try
        {
            return what();
        }
        finally
        {
            door.Gone = stood;
            door.SetAjar(ajar);
            _supposing = false;
            (Version, _looks) = (was, looks);
        }
    }

    private int _supposed;

    /// <summary>Whether splinters from a burst get at anything of somebody. Whatever stops a beam stops them too, but for a thin door that is shut: through it they come weakened.</summary>
    /// <param name="door">Only through such a door.</param>
    internal bool Splinters(Spot burst, Spot feet, Stance stance, out bool door)
    {
        door = false;
        if (Trace(burst, feet, stance).Beams > 0.02) return true;
        var thin = _openings.Values.Where(d => !d.Gone && d.Kind == BoxKind.Door && d.Matter == Matter.Light && d.Crosses(burst.X, burst.Z, feet.X, feet.Z, 0, out _, out _)).ToList();
        if (thin.Count == 0) return false;

        foreach (var shut in thin) shut.Gone = true;
        door = Trace(burst, feet, stance).Beams > 0.02;
        foreach (var shut in thin) shut.Gone = false;
        return door;
    }

    private static Look Through(Look look, float clear)
        => clear >= 1 ? look : look with { Eyes = look.Eyes * clear, Rounds = look.Rounds * clear, Beams = look.Beams * clear, Glass = look.Glass && clear > 0, Haze = 1 - clear };

    private static long KeyOf(int eye, Stance eyeStance, int body, Stance bodyStance)
        => ((long)eye << 33) | ((long)body << 2) | (long)(eyeStance == Stance.Crouching ? 2 : 0) | (bodyStance == Stance.Crouching ? 1L : 0);

    /// <summary>The same as if there were no smoke: what walls and ground alone leave open.</summary>
    internal Look InClearAir(Where eye, Stance eyeStance, Where body, Stance bodyStance, bool eyeLeans = false, bool bodyLeans = false)
    {
        if (eye == body) return Look.All;

        int i = IndexOf(eye.Hex), j = IndexOf(body.Hex);
        if (i < 0 || j < 0) return Look.None;

        // Most places have nothing to lean past, and then it is the plain look that is remembered.
        var mine = eyeLeans || eye.Head is not null ? LeansAt(i, eye, eyeStance) : Nowhere;
        var theirs = bodyLeans || body.Head is not null ? LeansAt(j, body, bodyStance) : Nowhere;
        if (eye.Loose || body.Loose) return Loose(i, eye, eyeStance, mine, j, body, bodyStance, theirs);

        var key = KeyOf(i, eyeStance, j, bodyStance) | (mine.Length > 0 ? 1L << 62 : 0) | (theirs.Length > 0 ? 1L << 61 : 0);
        if (_looks.TryGetValue(key, out var known)) return known;

        var look = mine.Length > 0 || theirs.Length > 0 ? LeaningLook(i, eye, eyeStance, mine, j, body, bodyStance, theirs) : Trace(Body.Eye(At(i, eye.Hex).Spot, eyeStance), At(j, body.Hex).Spot, bodyStance);
        if (_looks.Count > Remembered) _looks.Clear();
        _looks[key] = look;
        return look;
    }

    /// <summary>
    /// Looks from and at spots that are no hex's own. There are too many of those to keep them all, but one look is asked for several times over while a man
    /// stands there.
    /// </summary>
    private Look Loose(int i, Where eye, Stance eyeStance, Spot[] mine, int j, Where body, Stance bodyStance, Spot[] theirs)
    {
        var key = (eye, eyeStance, mine.Length > 0, body, bodyStance, theirs.Length > 0);
        if (_loose.TryGetValue(key, out var known)) return known;
        var look = mine.Length > 0 || theirs.Length > 0 ? LeaningLook(i, eye, eyeStance, mine, j, body, bodyStance, theirs) : Trace(Body.Eye(Stand(eye), eyeStance), Stand(body), bodyStance);
        if (_supposing) return look;
        if (_loose.Count > 5000) _loose.Clear();
        return _loose[key] = look;
    }

    private readonly Dictionary<(Where, Stance, bool, Where, Stance, bool), Look> _loose = new();

    /// <summary>The same between any two points, smoke aside.</summary>
    public Look Trace(Spot eye, Spot feet, Stance stance) => Trace(eye, feet, stance, null);

    /// <summary>The parts of him a round could be on its way to, each with its share and what is left of a round that gets there.</summary>
    /// <param name="head">The head he leans out, if that is all of him there is to hit.</param>
    internal List<(Spot At, double Share, double Force)> OpenParts(Spot eye, Spot feet, Stance stance, WeaponFamily family, Spot? head = null)
    {
        if (head is { } put)
            return TraceTo(eye, put).For(family) is > 0 and var open ? new() { (put, Leaning.Shows, open / Leaning.Shows) } : new();

        var parts = new List<(Spot, double, double, double, bool)>();
        Trace(eye, feet, stance, parts);
        return parts.Select(p => (p.Item1, p.Item2, family == WeaponFamily.Kinetic ? p.Item3 : p.Item4)).Where(p => p.Item3 > 0).ToList();
    }

    /// <summary>The parts of him an eye can see.</summary>
    internal IEnumerable<Spot> SeenParts(Spot eye, Spot feet, Stance stance, Spot? head = null)
    {
        if (head is { } put) return TraceTo(eye, put).Eyes > 0 ? new[] { put } : Array.Empty<Spot>();

        var parts = new List<(Spot At, double, double, double, bool Seen)>();
        Trace(eye, feet, stance, parts);
        return parts.Where(p => p.Seen).Select(p => p.At);
    }

    private Look Trace(Spot eye, Spot feet, Stance stance, List<(Spot At, double Share, double Round, double Beam, bool Seen)>? parts)
    {
        Traced++;
        double dx = feet.X - eye.X, dz = feet.Z - eye.Z;
        var flat = Math.Sqrt(dx * dx + dz * dz);
        if (flat < 1e-6) return Look.All;

        // One march over the ground does for every part of him: the highest line of ground seen from the eye.
        var horizon = Horizon(eye, dx, dz, flat);
        double sx = -dz / flat * Body.Shoulder, sz = dx / flat * Body.Shoulder;
        Gather(eye.X, eye.Z, feet.X, feet.Z);

        double eyes = 0, rounds = 0, beams = 0;
        var glass = false;

        foreach (var (standing, crouching, side, share) in Body.Parts)
        {
            var y = feet.Y + (stance == Stance.Standing ? standing : crouching);
            double x = feet.X + side * sx, z = feet.Z + side * sz;
            if (!Reaches(eye, x, y, z, flat, horizon, out var seen, out var round, out var beam, out var pane)) continue;

            if (seen) eyes += share;
            if (beam) beams += share;
            rounds += share * round;
            glass |= pane && (beam || round > 0);
            parts?.Add((new Spot(x, y, z), share, round, beam ? 1 : 0, seen));
        }

        var strip = _gaps.Count > 0 ? Strip(eye, feet) : 1;
        return new Look((float)(eyes * strip), (float)(rounds * strip), (float)(beams * strip), glass);
    }

    /// <summary>What gets from an eye to one point, past the boxes just gathered for it. False if ground, a roof or a raised floor is in the way.</summary>
    private bool Reaches(Spot eye, double x, double y, double z, double flat, double horizon, out bool seen, out double round, out bool beam, out bool pane)
    {
        (seen, round, beam, pane) = (true, 1.0, true, false);
        var drop = y - eye.Y;
        if (drop / flat < horizon || Under(eye, x, y, z)) return false;

        foreach (var box in _path)
        {
            if (!box.Crosses(eye.X, eye.Z, x, z, 0, out var t0, out var t1)) continue;

            var tm = (t0 + t1) / 2;
            var bottom = BaseOf(box, eye.X + (x - eye.X) * tm, eye.Z + (z - eye.Z) * tm);
            double y0 = eye.Y + drop * t0, y1 = eye.Y + drop * t1;
            if (Math.Min(y0, y1) > bottom + box.Height - Lip || Math.Max(y0, y1) < bottom) continue;

            switch (box.Matter)
            {
                case Matter.Solid:
                    seen = beam = false;
                    round = 0;
                    break;
                case Matter.Light:
                    seen = beam = false;
                    round = round < 1 ? 0 : 0.5;
                    break;
                case Matter.Glass:
                    pane = true;
                    break;
                case Matter.Field:
                    beam = false;
                    round = 0;
                    break;
            }

            if (!seen && round <= 0) break;
        }

        return true;
    }

    /// <summary>Whether an eye could follow a line from one spot to another.</summary>
    internal bool Sees(Spot from, Spot to) => (_clouds.Count == 0 || Clear(from, to) > 0.05) && SeesInClearAir(from, to);

    internal bool SeesInClearAir(Spot from, Spot to) => Fly(from, to, null, stopsOnGlass: false).Struck == Struck.Nothing;

    /// <summary>
    /// What a round fired along a line stops on: the first thing that stops its family, or the ground, or nothing. With no family it is a
    /// look that flies, and is stopped by what hides.
    /// </summary>
    internal Impact Fly(Spot from, Spot to, WeaponFamily? family, bool stopsOnGlass)
    {
        Gather(from.X, from.Z, to.X, to.Z);
        var first = 1.0;
        var struck = Struck.Nothing;
        string? id = null;
        var weakened = false;
        var light = new List<double>();
        string? through = null;

        foreach (var box in _path)
        {
            if (box.Matter == Matter.Mesh || (family is null && box.Matter == Matter.Field) || (box.Matter == Matter.Glass && !stopsOnGlass)) continue;
            if (!box.Crosses(from.X, from.Z, to.X, to.Z, 0, out var t0, out var t1)) continue;

            var tm = (t0 + t1) / 2;
            var bottom = BaseOf(box, from.X + (to.X - from.X) * tm, from.Z + (to.Z - from.Z) * tm);
            double y0 = from.Y + (to.Y - from.Y) * t0, y1 = from.Y + (to.Y - from.Y) * t1;
            if (Math.Min(y0, y1) > bottom + box.Height - Lip || Math.Max(y0, y1) < bottom) continue;

            if (box.Matter == Matter.Light && family == WeaponFamily.Kinetic)
            {
                light.Add(t0);
                light.Sort();
                if (light[0] == t0) through = box.Id;
                if (light.Count < 2) continue;
                t0 = Math.Max(t0, light[1]);
            }

            if (t0 >= first) continue;
            first = t0;
            struck = box.Matter == Matter.Glass ? Struck.Glass : box.Kind == BoxKind.Prop ? Struck.Prop : Struck.Wall;
            id = box.Id;
        }

        foreach (var t in light) weakened |= t < first;

        for (var b = 0; b < _buildings.Length; b++)
            if (Plane(_buildings[b].Roof, from, to) is { } t && t < first)
            {
                var at = from.Towards(to, t);
                if (Inside(_buildings[b].Building.Outline, at.X, at.Z)) (first, struck, id) = (t, Struck.Wall, _buildings[b].Building.Id);
            }

        foreach (var (deck, _, _, level) in _decks)
            if (Plane(level, from, to) is { } t && t < first)
            {
                var at = from.Towards(to, t);
                if (DeckAt(at.Plan) >= 0) (first, struck, id) = (t, Struck.Wall, deck.Id);
            }

        // The ground last: walk along until the line is under it.
        var length = from.Plan.DistanceTo(to.Plan);
        for (var s = 0.5; s < length * first; s += 0.5)
        {
            var at = from.Towards(to, s / length);
            if (at.Y > _heights.At(at.X, at.Z)) continue;
            (first, struck, id) = (s / length, Struck.Ground, null);
            break;
        }

        return new Impact(struck, from.Towards(to, first), id, weakened) { Through = weakened ? through : null };
    }

    /// <summary>Where something lobbed would hit what stands in its way, or null if it gets there.</summary>
    internal Spot? LobStops(Spot from, Spot to, double peak) => LobHits(from, to, peak)?.At;

    /// <summary>
    /// What something lobbed runs into on its way from one spot to another, or null if it gets there. It rises above the straight line between
    /// the two by the peak in the middle.
    /// </summary>
    internal Impact? LobHits(Spot from, Spot to, double peak)
    {
        var last = from;
        const int pieces = 10;
        for (var i = 1; i <= pieces; i++)
        {
            var t = (double)i / pieces;
            var on = from.Towards(to, t);
            var next = on with { Y = on.Y + 4 * peak * t * (1 - t) + (i == pieces ? 0.2 : 0) };
            if (Fly(last, next, WeaponFamily.Energy, stopsOnGlass: true) is { Struck: not (Struck.Nothing or Struck.Ground) } hit) return hit;
            last = next;
        }

        return null;
    }

    private static double? Plane(double level, Spot from, Spot to)
    {
        if (from.Y > level == to.Y > level) return null;
        return (level - from.Y) / (to.Y - from.Y);
    }

    /// <summary>Whether a roof or a raised floor lies between an eye and a point.</summary>
    private bool Under(Spot eye, double x, double y, double z)
    {
        foreach (var (building, roof) in _buildings)
        {
            if (eye.Y > roof == y > roof) continue;
            var t = (roof - eye.Y) / (y - eye.Y);
            if (Inside(building.Outline, eye.X + (x - eye.X) * t, eye.Z + (z - eye.Z) * t)) return true;
        }

        foreach (var (deck, ux, uz, level) in _decks)
        {
            if (eye.Y > level == y > level) continue;
            var t = (level - eye.Y) / (y - eye.Y);
            double px = eye.X + (x - eye.X) * t - deck.Centre.X, pz = eye.Z + (z - eye.Z) * t - deck.Centre.Z;
            if (Math.Abs(px * ux + pz * uz) <= deck.Width / 2 && Math.Abs(pz * ux - px * uz) <= deck.Depth / 2) return true;
        }

        return false;
    }

    private double Horizon(Spot eye, double dx, double dz, double flat)
    {
        if (_heights.High - _heights.Low < 0.3) return double.NegativeInfinity;

        var highest = double.NegativeInfinity;
        for (var s = 1.0; s < flat - 0.6; s += 1.0)
        {
            var t = s / flat;
            var slope = (_heights.At(eye.X + dx * t, eye.Z + dz * t) - eye.Y) / s;
            if (slope > highest) highest = slope;
        }

        return highest;
    }

    /// <summary>Every box in the cells a line passes through, shoulders and all, that is actually near it.</summary>
    private void Gather(double x0, double z0, double x1, double z1)
    {
        _path.Clear();
        _gaps.Clear();
        _stamp++;
        double dx = x1 - x0, dz = z1 - z0;

        // From cell to cell along the line: boxes are filed with a margin wider than a shoulder, so the cells it touches are enough.
        int i = CellX(x0), j = CellZ(z0);
        int iEnd = CellX(x1), jEnd = CellZ(z1);
        int si = dx > 0 ? 1 : -1, sj = dz > 0 ? 1 : -1;
        var tx = Math.Abs(dx) < 1e-12 ? double.MaxValue : (_minX + (i + (si > 0 ? 1 : 0)) * Cell - x0) / dx;
        var tz = Math.Abs(dz) < 1e-12 ? double.MaxValue : (_minZ + (j + (sj > 0 ? 1 : 0)) * Cell - z0) / dz;
        var gx = Math.Abs(dx) < 1e-12 ? double.MaxValue : Cell / Math.Abs(dx);
        var gz = Math.Abs(dz) < 1e-12 ? double.MaxValue : Cell / Math.Abs(dz);

        for (var guard = _cellsX + _cellsZ + 2; guard > 0; guard--)
        {
            if (_cells[i + j * _cellsX] is { } boxes)
                foreach (var box in boxes)
                {
                    if (box.Stamp == _stamp || box.Gone) continue;
                    box.Stamp = _stamp;
                    if (!box.Crosses(x0, z0, x1, z1, Body.Shoulder + 0.03, out _, out _)) continue;
                    if (box.Ajar is { } leaves)
                    {
                        _path.AddRange(leaves);
                        _gaps.Add(box);
                    }
                    else _path.Add(box);
                }

            if (i == iEnd && j == jEnd) break;
            if (tx < tz)
            {
                if (i == iEnd) { tx = double.MaxValue; if (j == jEnd) break; continue; }
                i += si;
                tx += gx;
            }
            else
            {
                if (j == jEnd) { tz = double.MaxValue; if (i == iEnd) break; continue; }
                j += sj;
                tz += gz;
            }
        }
    }
}

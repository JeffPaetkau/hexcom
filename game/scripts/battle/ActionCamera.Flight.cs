using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Hexcom.Game.Fx;

namespace Hexcom.Game.Play;

// The way to somebody seen for the first time, and back. A cut shows who he is and not where: one has to have gone there to know that. So from where the player looks it goes
// down by the one who sees him, along his line of sight to the man, stays with him, draws back until both are in the picture, and goes home.
public sealed partial class ActionCamera
{
    private enum Leg { There, With, Back, Both, Home }

    /// <summary>Seconds for each, three and a half altogether: whoever plays wants to get on.</summary>
    private static readonly float[] Lasts = { 0.9f, 1f, 0.65f, 0.5f, 0.45f };

    /// <summary>How near to a wall or over the ground the lens goes on its way.</summary>
    private const float Berth = 0.3f;

    private sealed class Flight
    {
        public required Actor Met;
        public Actor? Finder;
        public required IReadOnlyList<Vector3> Others;
        public Leg Leg = Leg.There;
        public float Gone;
        public LensPose From, To;
        public Vector3[]? Way;
        public float[] Lengths = Array.Empty<float>();

        /// <summary>Where he was when the picture of him was looked for; on the way back, when it was left.</summary>
        public Vector3 Stood;
    }

    private Flight? _flight;
    private LensPose _last;

    /// <summary>Where the player's own view is.</summary>
    private LensPose _free;
    private float _flown;

    /// <summary>It is on its way, or looks at both from above: the houses, the things in the way and the sharpness are as they are for the player's own view.</summary>
    public bool Flies => _flight is { } f && f.Leg != Leg.With;

    /// <summary>On the way to him.</summary>
    public bool Comes => _flight is { Leg: Leg.There };

    /// <summary>About to go up from him: the roof over the lens begins to open, or it would go through it.</summary>
    public bool Leaves => _flight is { Leg: Leg.With } f && f.Gone > Lasts[(int)Leg.With] - 0.15f;

    /// <summary>All of it, the picture of him in the middle as well.</summary>
    public bool Meeting => _flight is not null;

    /// <summary>How plainly the line between the two is to be drawn.</summary>
    public float Joined => _flight switch
    {
        { Leg: Leg.Back } f => Mathf.SmoothStep(0.45f, 1f, f.Gone / Lasts[(int)Leg.Back]),
        { Leg: Leg.Both } => 1f,
        { Leg: Leg.Home } f => 1f - Mathf.SmoothStep(0.5f, 1f, f.Gone / Lasts[(int)Leg.Home]),
        _ => 0f,
    };

    /// <summary>For tests: how long it has been going on, and how much higher each way had to go for what stands there, with what was hit if none was clear.</summary>
    public float Flown => _flown;
    public string Ways { get; private set; } = "";

    /// <summary>For tests: whether these two are in the picture from above.</summary>
    public (Actor Met, Actor? Finder)? Pair => _flight is { Leg: Leg.Both } f ? (f.Met, f.Finder) : null;

    /// <summary>Goes to somebody just seen. The picture of him has been looked for before; if there was no place for one it goes straight to where both are seen.</summary>
    /// <param name="others">Who was seen with him, to be marked as well.</param>
    public void FlyTo(Actor met, Actor? finder, IReadOnlyList<Vector3> others)
    {
        _flight = new Flight { Met = met, Finder = finder, Others = others, Stood = Heart(met), Leg = _shot is null ? Leg.Back : Leg.There };
        (_flown, _last, Ways) = (0, default, "");
        // It is no cut: nothing changes at once.
        CutOn = 0;
        Of = met;
        // Before anything is shown of it: where no way is clear it is cut to him, and only the way back is flown.
        if (_flight.Leg == Leg.There && !Plans(_flight, _free)) (_flight.Leg, _since, CutOn) = (Leg.With, 0, Engine.GetProcessFrames());
    }

    private LensPose? Fly(float delta, LensPose free)
    {
        var f = _flight!;
        _flown += delta;
        if (f.Way is null && f.Leg != Leg.With)
        {
            if (!Plans(f, free))
            {
                CutOn = Engine.GetProcessFrames();
                if (f.Leg == Leg.Home) { Ends(); return null; }
                (f.Leg, f.Gone, f.Way) = (Leg.Both, 0, new[] { f.To.At });
            }
        }
        f.Gone += delta;
        if (f.Gone >= Lasts[(int)f.Leg])
        {
            if (f.Leg == Leg.Home) { Ends(); return null; }
            // Both stand there on the same spot: where the way back ends.
            (f.Gone, f.Leg) = (f.Gone - Lasts[(int)f.Leg], f.Leg + 1);
            if (f.Leg == Leg.With) _since = 0;
            if (f.Leg == Leg.Both) f.Way = new[] { f.To.At };
            if (f.Leg == Leg.Back) f.Stood = Heart(f.Met);
            if (f.Leg is Leg.Back or Leg.Home) { f.Way = null; return Fly(0, free); }
        }
        if (f.Leg == Leg.With)
        {
            _since += delta;
            return _last = Follows(Drift(_shot!.Value, delta), f);
        }
        if (f.Leg == Leg.Both) return _last = f.To;
        var t = f.Gone / Lasts[(int)f.Leg];
        // Soft at both ends, and without the rush in the middle that a softer one has.
        var s = t * t * (3 - 2 * t);
        var at = Along(f, s);
        var (yaw, pitch) = (Mathf.LerpAngle(f.From.Yaw, f.To.Yaw, s), Mathf.Lerp(f.From.Pitch, f.To.Pitch, s));
        if (f.Leg != Leg.Home)
        {
            // It keeps its eye on him wherever it is: what changes is only how far beside the middle he stands, from what that was to what it will be.
            var (was, comes) = (Off(f.From, f.Leg == Leg.There ? Heart(f.Met) : f.Stood), Off(f.To, f.Leg == Leg.There ? f.Stood : Heart(f.Met)));
            var on = f.Leg == Leg.There ? Mathf.SmoothStep(0f, 0.6f, s) : s;
            var him = Pose(at, Heart(f.Met), f.To.Lens);
            (yaw, pitch) = (him.Yaw + Mathf.LerpAngle(was.X, comes.X, on), him.Pitch + Mathf.Lerp(was.Y, comes.Y, on));
            if (f.Leg == Leg.There) pitch = Mathf.Lerp(pitch, Headroom(at, pitch, f), Mathf.SmoothStep(0.5f, 1f, s));
        }
        return _last = new LensPose(at, yaw, pitch, Mathf.Lerp(f.From.Lens, f.To.Lens, s), Mathf.Min(f.From.Near, f.To.Near));
    }

    /// <summary>As high as his chest, without what it does at every step.</summary>
    private static Vector3 Heart(Actor who) => who.Feet + Vector3.Up * 1.1f;

    /// <summary>How far beside a place a lens looks.</summary>
    private static Vector2 Off(LensPose lens, Vector3 at)
    {
        var straight = Pose(lens.At, at, lens.Lens);
        return new Vector2(Mathf.AngleDifference(straight.Yaw, lens.Yaw), lens.Pitch - straight.Pitch);
    }

    /// <summary>He may be walking: the lens turns after him, so that he stays where he was to stand in the picture.</summary>
    private static LensPose Follows(LensPose lens, Flight f)
    {
        var (off, him) = (Off(lens, f.Stood), Pose(lens.At, Heart(f.Met), lens.Lens));
        return lens with { Yaw = him.Yaw + off.X, Pitch = Headroom(lens.At, him.Pitch + off.Y, f) };
    }

    /// <summary>He may come nearer as well: his helmet is not to touch the edge of the picture.</summary>
    private static float Headroom(Vector3 at, float pitch, Flight f)
        => Mathf.Min(pitch, Pose(at, f.Met.Figure.HeadTop, f.To.Lens).Pitch + Mathf.DegToRad(f.To.Lens / 2) * 0.8f);

    /// <summary>Looks for the way of this leg; false if none is clear of walls.</summary>
    private bool Plans(Flight f, LensPose free)
    {
        f.From = _last == default ? free : _last;
        f.To = f.Leg switch { Leg.There => _shot!.Value.From, Leg.Home => free, _ => Overlooking(f, free) };
        if (WayBetween(f.From.At, f.To.At, f.Leg == Leg.There ? f.Finder : null, f) is not { } clear) return false;
        (f.Way, f.Lengths) = clear;
        return true;
    }

    /// <summary>It is home, and nothing was cut: what fades goes on fading.</summary>
    private void Ends() => (_flight, _shot, _focus, Opens, Of, _last) = (null, null, null, null, null, default);

    /// <summary>Softness comes and goes with the picture of him, or the ground behind him would blur at a stroke.</summary>
    private ShotFocus? Softly(ShotFocus? full)
        => _flight is not { } f ? full : f.Leg != Leg.With || full is not { } sharp ? null
            : sharp with { Amount = sharp.Amount * Mathf.Round(8f * Mathf.Min(Mathf.SmoothStep(0f, 0.25f, f.Gone), 1f - Mathf.SmoothStep(Lasts[1] - 0.2f, Lasts[1], f.Gone))) / 8f } is { Amount: > 0 } soft ? soft : null;

    /// <summary>From above with both in the picture, turned and tilted as the player has it: then they know at once where that is.</summary>
    private LensPose Overlooking(Flight f, LensPose free)
    {
        var heads = new List<Vector3> { f.Met.Chest };
        if (f.Finder is { } finder) heads.Add(finder.Chest);
        var pitch = Mathf.Clamp(free.Pitch, Mathf.DegToRad(40), Mathf.DegToRad(80));
        // The others too, if it need not go too far off for them.
        return Fitting(heads.Concat(f.Others).ToList(), 65f) ?? Fitting(heads, 150f) ?? free;

        LensPose? Fitting(List<Vector3> all, float most)
        {
            var middle = (all.Aggregate((a, b) => a with { X = Mathf.Min(a.X, b.X), Z = Mathf.Min(a.Z, b.Z), Y = Mathf.Min(a.Y, b.Y) }) + all.Aggregate((a, b) => a with { X = Mathf.Max(a.X, b.X), Z = Mathf.Max(a.Z, b.Z), Y = Mathf.Max(a.Y, b.Y) })) / 2;
            var basis = new Basis(Vector3.Up, -free.Yaw) * new Basis(Vector3.Right, -pitch);
            var high = Mathf.Tan(Mathf.DegToRad(free.Lens) / 2);
            for (var away = 16f; away <= most; away += 2f)
            {
                var at = middle + basis.Z * away;
                if (at.Y < _ground(at.X, at.Z) + 4f || _solids.Depth(at) > -Berth || _solids.Roof(at, at + Vector3.Up * 0.3f) is not null) continue;
                // The bars of a cut are in the picture, and the line of words.
                if (all.All(p => basis.Inverse() * (p - at) is var seen && Mathf.Abs(seen.X) < -seen.Z * high * 1.3f && Mathf.Abs(seen.Y) < -seen.Z * high * 0.62f)) return new LensPose(at, free.Yaw, pitch, free.Lens, free.Near);
            }
            return null;
        }
    }

    /// <summary>
    /// A way through the air from here to there, by somebody if he is given: straight if it can be, and else over whatever stands there, as little higher as it must. A house that
    /// somebody is seen in has no roof while it goes, but it has its walls.
    /// </summary>
    private (Vector3[] Way, float[] Lengths)? WayBetween(Vector3 from, Vector3 to, Actor? by, Flight f)
    {
        var (home, his) = (((IRoom)_solids).Inside(f.Met.Feet), f.Finder is { } finder ? ((IRoom)_solids).Inside(finder.Feet) : null);
        var hit = new List<string>();
        // Well clear of the tops of walls if it can be, and if not, just so.
        foreach (var wall in new[] { 0.75f, 0.4f })
        foreach (var lift in new[] { 0f, 1f, 2.2f, 3.5f, 5f, 7f, 10f, 14f })
        {
            foreach (var (sheer, plumb) in new[] { (false, false), (true, false), (true, true) })
            {
                if (sheer && lift == 0) continue;
                var knots = new List<Vector3> { from };
                if (by is not null)
                {
                    var head = HeadOf(by);
                    var ahead = Level(f.Met.Chest - head);
                    knots.Add(head - ahead * 1.6f + ahead.Cross(Vector3.Up) * 0.7f + Vector3.Up * (0.5f + lift));
                }
                // Over what is between: straight up from him at one end if it is a room, and never higher than it starts from, unless that is too low.
                var (low, high) = (from.Y < to.Y ? from : to, from.Y < to.Y ? to : from);
                if (sheer)
                {
                    var over = low + Vector3.Up * Mathf.Min(lift, plumb ? 6f : 4.5f);
                    if (low == to) knots.Add(over); else knots.Insert(1, over);
                    // In a narrow room straight down the last piece, or the bend would take it through the wall beside it.
                    if (plumb) { if (low == to) knots.Add(low.Lerp(over, 0.5f)); else knots.Insert(1, low.Lerp(over, 0.5f)); }
                }
                else if (lift > 0) knots.Add(knots[^1].Lerp(to, 0.6f) with { Y = Mathf.Max(Mathf.Max(knots[^1].Y, to.Y) * 0.5f + Mathf.Min(knots[^1].Y, to.Y) * 0.5f, low.Y + lift) });
                knots.Add(to);
                var way = Curve(knots);
                if (!Free(way, wall)) continue;
                Ways += $" {f.Leg} {lift:0.#}{(plumb ? " plumb" : sheer ? " sheer" : "")}";
                return Measured(way);
            }
        }
        Ways += $" {f.Leg} NONE CLEAR ({string.Join("; ", hit.Distinct())})";
        return null;

        bool Free(Vector3[] way, float wall)
        {
            for (var i = 1; i < way.Length; i++)
            {
                var (a, b) = (way[i - 1], way[i]);
                // Where it starts and ends it may be as near to things as it stands.
                var near = Mathf.Min(a.DistanceTo(from), b.DistanceTo(to)) < 1f;
                if (b.Y < _ground(b.X, b.Z) + (near ? 0.15f : Berth) || _solids.Depth(b) > (near ? 0f : -Berth)) return Hits(b, _solids.Inside(b).Name);
                var far = a.DistanceTo(b);
                if (far > 0.01f && _solids.First(a, (b - a) / far, far) is not null) return Hits(b, "a thing");
                if (_solids.Parapet(a, b, wall)) return Hits(b, "the top of a wall");
                if (_solids.Roof(a, b, home) is { } roof && roof != his) return Hits(b, "the roof of " + roof);
            }
            return true;
        }

        bool Hits(Vector3 at, string what) { hit.Add($"{what} {at:0.0}"); return false; }

        static (Vector3[], float[]) Measured(Vector3[] way)
        {
            var lengths = new float[way.Length];
            for (var i = 1; i < way.Length; i++) lengths[i] = lengths[i - 1] + way[i - 1].DistanceTo(way[i]);
            return (way, lengths);
        }
    }

    /// <summary>One bend through all of these, by the distances between them, so that it makes no loop where two are close together.</summary>
    private static Vector3[] Curve(List<Vector3> knots)
    {
        for (var i = knots.Count - 1; i > 0; i--) if (knots[i].DistanceTo(knots[i - 1]) < 0.3f) knots.RemoveAt(i == knots.Count - 1 ? i - 1 : i);
        if (knots.Count < 2) knots.Insert(0, knots[0]);
        var way = new List<Vector3> { knots[0] };
        for (var i = 0; i + 1 < knots.Count; i++)
        {
            Vector3 b = knots[i], c = knots[i + 1], a = i > 0 ? knots[i - 1] : b - (c - b), d = i + 2 < knots.Count ? knots[i + 2] : c + (c - b);
            float one = Root(a, b), two = Root(b, c), three = Root(c, d);
            var leaves = ((b - a) / one - (c - a) / (one + two) + (c - b) / two) * two;
            var comes = ((c - b) / two - (d - b) / (two + three) + (d - c) / three) * two;
            var steps = Mathf.Clamp(Mathf.CeilToInt(b.DistanceTo(c) / 0.7f), 4, 60);
            for (var k = 1; k <= steps; k++)
            {
                float t = k / (float)steps, t2 = t * t, t3 = t2 * t;
                way.Add((2 * t3 - 3 * t2 + 1) * b + (t3 - 2 * t2 + t) * leaves + (3 * t2 - 2 * t3) * c + (t3 - t2) * comes);
            }
        }
        return way.ToArray();

        static float Root(Vector3 a, Vector3 b) => Mathf.Max(0.3f, Mathf.Sqrt(a.DistanceTo(b)));
    }

    private static Vector3 Along(Flight f, float share)
    {
        var (way, lengths) = (f.Way!, f.Lengths);
        if (way.Length < 2) return way[0];
        var at = share * lengths[^1];
        var i = Array.BinarySearch(lengths, at);
        if (i < 0) i = ~i;
        i = Mathf.Clamp(i, 1, way.Length - 1);
        var piece = lengths[i] - lengths[i - 1];
        return piece < 1e-5f ? way[i] : way[i - 1].Lerp(way[i], Mathf.Clamp((at - lengths[i - 1]) / piece, 0, 1));
    }
}

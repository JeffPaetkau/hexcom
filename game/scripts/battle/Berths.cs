using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Hexcom.Game.Soldiers;

namespace Hexcom.Game.Play;

/// <summary>
/// Two men close by each other: the one who walks keeps to his side and turns a shoulder, the one who stands gives him half a step. The places they belong
/// to stay as they are; what is added is only ever in the picture, and gone again when they are past.
/// </summary>
internal sealed class Berths : IUnderfoot
{
    /// <summary>Between the middles of two men who pass: with their shoulders square, and turned as far as they turn.</summary>
    private const float Shoulders = 0.70f, Narrow = 0.46f;

    private const float Ahead = 0.6f;

    /// <summary>Turned as far as they can, in the measure of a shoulder turned as usual: where the rules take one past there is less room than anywhere.</summary>
    private const float Thin = 1.35f;

    /// <summary>So near to a wall come whoever makes room, his arms being in the way of more, and whoever goes by.</summary>
    private const float Side = 0.22f, By = 0.15f;

    private sealed class Own
    {
        public Vector3 Was, Speed, Wants;
        public float Edge, WantsEdge, Crowded, WantsCrowded;
        /// <summary>Somebody is going by: for so long he presses himself closer to a wall than he would stand.</summary>
        public bool Passing;
        /// <summary>Whom he gets by where the rules say, where that is and which way is across: what a wall does not let one of them give, the other gives.</summary>
        public Own? With;
        public Vector3 Gate, Across;
        public bool Goes;
        public float Hand = 1;
        /// <summary>Where he is drawn but for what he gives way: beside a wall that is off his place already.</summary>
        public Vector3 Stands;
        public Vector3 Butt, Muzzle;
        public Rods Shape = null!;
    }

    /// <summary>About where a man is, for another's weapon.</summary>
    internal sealed class Rods { public Vector3 At, Hips, Neck, Eye; }

    /// <summary>For checks: the microseconds all of it has taken, and how often.</summary>
    public static double Took { get; private set; }
    public static int Looks { get; private set; }

    private readonly Dictionary<Actor, Own> _own = new();
    private readonly Dictionary<(int, int), float> _sides = new();
    private readonly Solids? _solids;

    public Berths(Solids? solids) => _solids = solids;

    public void Look(IReadOnlyCollection<Actor> all, ulong frame, float real)
    {
        if (real <= 0) return;
        var began = System.Diagnostics.Stopwatch.GetTimestamp();
        foreach (var a in all) if (a.Down && a.Showing != Showing.Hidden && a.Figure is SoldierFigure { Lies: true } f && !_lies.ContainsKey(a)) _lies[a] = Lying(f);
        var men = all.Where(a => !a.Down && a.Showing != Showing.Hidden && a.Figure is SoldierFigure).ToList();
        foreach (var gone in _own.Keys.Where(a => !men.Contains(a)).ToList()) _own.Remove(gone);
        foreach (var man in men)
        {
            if (!_own.TryGetValue(man, out var own)) _own[man] = own = new Own { Was = man.Feet, Shape = new Rods() };
            var gone = man.Feet - own.Was;
            own.Speed = frame - man.MovedOn > 1 || gone.Length() > 1 ? Vector3.Zero : own.Speed.Lerp((gone with { Y = 0 }) / real, 1 - Mathf.Exp(-real / 0.05f));
            (own.Was, own.Wants, own.WantsEdge, own.WantsCrowded, own.Passing, own.With) = (man.Feet, Vector3.Zero, 0, 0, false, null);
            own.Stands = man.Feet + man.Yields + ((SoldierFigure)man.Figure).OffPlace;
            // On his knees he is longer than wide.
            if (man.Crouched) own.Stands += Bearings.Ahead(man.Bearing) * 0.12f;
            (own.Butt, own.Muzzle) = ((SoldierFigure)man.Figure).Barrel;
            own.Shape.At = man.Figure.Node.GlobalPosition;
            (own.Shape.Hips, own.Shape.Neck, own.Shape.Eye) = ((SoldierFigure)man.Figure).Trunk;
        }

        for (var i = 0; i < men.Count; i++)
            for (var j = 0; j < i; j++) { Meet(men[i], men[j]); Before(men[i], men[j]); Before(men[j], men[i]); }

        // First whoever is led past, and he keeps a little more off the door frame than he must: touching it he is held up. What the other cannot give for that he gives after all.
        foreach (var man in men.Where(m => _own[m] is { With: not null, Goes: true })) Shares(man, _own[man], 0.23f);
        foreach (var man in men.Where(m => _own[m] is { With: not null, Goes: false })) Shares(man, _own[man], Side);
        foreach (var man in men)
        {
            var own = _own[man];
            // Where it is narrow every inch counts: what the other could not give is not lost again by halves.
            if (own.With is not null) Fits(man, own);
            // Never into a wall for it.
            else for (var k = 0; k < 5 && own.Wants != Vector3.Zero && !Free(man, own.Stands, own.Wants, Mathf.Lerp(0.30f, own.Passing ? 0.17f : 0.23f, Mathf.Min(1, Mathf.Abs(own.WantsEdge) * 1.2f))); k++) own.Wants = k == 4 ? Vector3.Zero : own.Wants * 0.7f;
            own.Edge = Mathf.MoveToward(own.Edge, own.WantsEdge, real / (Mathf.Abs(own.WantsEdge) > Mathf.Abs(own.Edge) ? 0.22f : 0.4f));
            own.Crowded = Mathf.MoveToward(own.Crowded, own.WantsCrowded, real / 0.3f);
            ((SoldierFigure)man.Figure).Berth(man.Yields + own.Wants, own.Edge, own.Crowded, own.Speed.Length() > 0.3f ? High(man.Feet, own.Speed) : 0);
        }

        (Took, Looks) = (Took + System.Diagnostics.Stopwatch.GetElapsedTime(began).TotalMicroseconds, Looks + 1);
    }

    /// <summary>For his weapon and hands: how deep a place is in another man, below nothing when it is out of all of them.</summary>
    public float Depth(Actor me, Vector3 at)
    {
        var deepest = -0.6f;
        foreach (var (man, own) in _own)
        {
            if (man == me || own.Shape.At.DistanceSquaredTo(at) > 6) continue;
            float trunk = 0.22f - Geometry3D.GetClosestPointToSegment(at, own.Shape.Hips, own.Shape.Neck).DistanceTo(at), head = 0.17f - Geometry3D.GetClosestPointToSegment(at, own.Shape.Neck, own.Shape.Eye).DistanceTo(at);
            deepest = Mathf.Max(deepest, Mathf.Max(trunk, head));
        }
        return deepest;
    }

    // The fallen, once they lie still: from joint to joint, and how thick.
    private readonly Dictionary<Actor, List<(Vector3 A, Vector3 B, float Round)>> _lies = new();

    private static List<(Vector3, Vector3, float)> Lying(SoldierFigure man)
    {
        var at = new Dictionary<string, Vector3>();
        foreach (var (part, place) in man.Outline()) at.TryAdd(part, place);
        return new()
        {
            (at["Pelvis"], at["Neck"], 0.19f), (at["Neck"], at["Eye"], 0.13f), (at["Thigh.L"], at["Shin.L"], 0.10f), (at["Thigh.R"], at["Shin.R"], 0.10f), (at["Shin.L"], at["Toes.L"], 0.07f), (at["Shin.R"], at["Toes.R"], 0.07f),
            (at["UpperArm.L"], at["LowerArm.L"], 0.07f), (at["UpperArm.R"], at["LowerArm.R"], 0.07f), (at["LowerArm.L"], at["Fingers.L"], 0.05f), (at["LowerArm.R"], at["Fingers.R"], 0.05f), (at["Weapon"], man.Outline().Last().At, 0.04f),
        };
    }

    /// <summary>How high he has to lift his boots for whoever lies on his way.</summary>
    private float High(Vector3 at, Vector3 speed) => Over(at, at + (speed with { Y = 0 }).LimitLength(1) * 0.55f, 0.26f);

    public float Over(Vector3 from, Vector3 to) => Over(from, to, 0.10f);

    private float Over(Vector3 start, Vector3 end, float wide)
    {
        var high = 0f;
        foreach (var rods in _lies.Values)
        {
            if (rods[0].A.DistanceSquaredTo(start) > 6) continue;
            foreach (var (a, b, round) in rods)
            {
                if (Mathf.Abs(a.Y - start.Y) > 1) continue;
                var near = Geometry3D.GetClosestPointsBetweenSegments(start with { Y = 0 }, end with { Y = 0 }, a with { Y = 0 }, b with { Y = 0 });
                if (near[0].DistanceTo(near[1]) < round + wide) high = Mathf.Max(high, Mathf.Max(a.Y, b.Y) + round - start.Y);
            }
        }

        return Mathf.Min(high, 0.55f);
    }

    public int Count => _lies.Count;

    public bool Near(Vector3 at)
    {
        foreach (var rods in _lies.Values) foreach (var (a, b, round) in rods) if (Mathf.Abs(a.Y - at.Y) < 1 && Geometry3D.GetClosestPointToSegment(at, a, b).DistanceTo(at) < round + 0.75f) return true;
        return false;
    }

    public float In(Vector3 at)
    {
        var deep = -1f;
        foreach (var rods in _lies.Values) foreach (var (a, b, round) in rods) deep = Mathf.Max(deep, round - Geometry3D.GetClosestPointToSegment(at, a, b).DistanceTo(at));
        return deep;
    }

    /// <summary>For checks: how deep a boot or a shin is in somebody who lies there.</summary>
    public float Trodden(Vector3 from, Vector3 to, float round)
    {
        var deep = -1f;
        foreach (var rods in _lies.Values)
            foreach (var (a, b, thick) in rods)
            {
                var near = Geometry3D.GetClosestPointsBetweenSegments(from, to, a, b);
                deep = Mathf.Max(deep, round + thick - near[0].DistanceTo(near[1]));
            }
        return deep;
    }

    /// <summary>A place for a boot beside whoever lies there, not on him.</summary>
    public Vector3 Beside(Vector3 boot, float yaw)
    {
        if (_lies.Count == 0 || On(boot, yaw) <= 0) return boot;
        var key = (Mathf.RoundToInt(boot.X * 50), Mathf.RoundToInt(boot.Z * 50), Mathf.PosMod(Mathf.RoundToInt(yaw * 6), 38) * 100 + _lies.Count);
        if (_spots.TryGetValue(key, out var known)) return boot + known;
        if (_spots.Count > 400) _spots.Clear();
        // The nearest that is free, all round.
        for (var far = 0.06f; far < 0.34f; far += 0.06f)
        {
            var (least, best) = (0f, Vector3.Zero);
            for (var i = 0; i < 16; i++)
            {
                var way = new Vector3(Mathf.Cos(i * Mathf.Tau / 16), 0, Mathf.Sin(i * Mathf.Tau / 16)) * far;
                if (On(boot + way, yaw) is var on && on < least) (least, best) = (on, way);
            }
            if (least < 0) return boot + (_spots[key] = best);
        }
        return boot + (_spots[key] = Vector3.Zero);
    }

    private readonly Dictionary<(int, int, int), Vector3> _spots = new();

    /// <summary>How far a boot put down there would be on somebody who lies there, seen from above.</summary>
    private float On(Vector3 boot, float yaw)
    {
        var deepest = -1f;
        var fore = new Vector3(-Mathf.Sin(yaw), 0, -Mathf.Cos(yaw));
        Vector3 toe = boot with { Y = 0 } + fore * 0.09f, heel = toe - fore * 0.27f;
        foreach (var rods in _lies.Values)
        {
            if (rods[0].A.DistanceSquaredTo(boot) > 4) continue;
            foreach (var (a, b, round) in rods)
            {
                var near = Geometry3D.GetClosestPointsBetweenSegments(toe, heel, a with { Y = 0 }, b with { Y = 0 });
                deepest = Mathf.Max(deepest, round + 0.06f - near[0].DistanceTo(near[1]));
            }
        }
        return deepest;
    }

    /// <summary>That way, or as little aside of it as there is room; nothing if there is none.</summary>
    private Vector3 Give(Actor man, Own own, Vector3 push)
    {
        foreach (var turn in Turns)
        {
            var way = push.Rotated(Vector3.Up, turn * own.Hand) * (1 + 0.6f * Mathf.Abs(turn));
            if (!Free(man, own.Stands, way, 0.22f)) continue;
            // The side he found room on is the one he keeps to.
            if (turn < 0) own.Hand = -own.Hand;
            return way;
        }

        return Vector3.Zero;
    }

    private void Fits(Actor man, Own own)
    {
        var wants = own.Wants;
        for (var share = 15; share >= 0 && own.Wants != Vector3.Zero && !(Free(man, own.Stands, own.Wants, own.Goes ? By : Side) && Through(own, own.Wants, own.Goes ? By : Side)); share--) own.Wants = wants * (share / 16f);
    }

    /// <summary>So far aside he still comes through where the other stands: before a door frame there is room enough, and he ran against it.</summary>
    private bool Through(Own own, Vector3 off, float least = 0.17f)
    {
        if (_solids is null) return true;
        var from = (own.Stands + off - own.Gate) with { Y = 0 };
        var at = own.Gate + own.Across * from.Dot(own.Across);
        // Before it he may still be further out, and comes in by and by.
        var room = least - Mathf.Max(0, (from - own.Across * from.Dot(own.Across)).Length() - 0.5f) * 0.8f;
        return _solids.Depth(at + Vector3.Up * 0.4f) <= -room && _solids.Depth(at + Vector3.Up * 1.1f) <= -room;
    }

    /// <summary>What he cannot give for a wall, here or where they will be beside each other, the other gives.</summary>
    private void Shares(Actor man, Own own, float least)
    {
        if (own.Wants == Vector3.Zero) return;
        var room = Mathf.Lerp(0.30f, Mathf.Min(0.2f, least), Mathf.Min(1, Mathf.Abs(own.WantsEdge) * 1.2f));
        for (var share = 1f; share >= 0; share -= 0.125f)
        {
            var off = own.Wants * share;
            if (share > 0 && !(Free(man, own.Stands, off, room) && Through(own, off, least))) continue;
            own.With!.Wants = (own.With.Wants - (own.Wants - off)).LimitLength(0.42f);
            own.Wants = off;
            return;
        }
    }

    private static readonly float[] Turns = { 0, 0.6f, -0.6f, 1.2f, -1.2f };

    private bool Free(Actor man, Vector3 stands, Vector3 off, float room)
    {
        if (_solids is null) return true;
        // On his knee his thigh stands out from him.
        if (man.Crouched) room += 0.11f;
        foreach (var high in new[] { 0.4f, 1.1f })
        {
            float there = _solids.Depth(stands + off + Vector3.Up * high), here = _solids.Depth(stands + Vector3.Up * high);
            if (there > -room && there > here + 0.01f) return false;
        }
        return Mathf.Abs(_solids.Ground(stands + off) - _solids.Ground(stands)) < 0.15f;
    }

    private void Meet(Actor a, Actor b)
    {
        Own x = _own[a], y = _own[b];
        var apart = (y.Stands - x.Stands) with { Y = 0 };
        var told = a.Past(b.Id) is not null || b.Past(a.Id) is not null;
        var Wide = Shoulders + (a.Crouched || b.Crouched ? 0.14f : 0) + (told ? 0.08f : 0);
        if (Mathf.Abs(b.Feet.Y - a.Feet.Y) > 1 || apart.LengthSquared() > 12) return;
        Faces(a, x, apart); Faces(b, y, -apart);
        var speed = y.Speed - x.Speed;
        var pace = speed.Length();
        var key = (Math.Min(a.Id, b.Id), Math.Max(a.Id, b.Id));
        if (pace < 0.3f)
        {
            // Both where they are, or going along together: only if they stand in each other.
            _sides.Remove(key);
            var close = apart.Length();
            if (close >= Wide || close < 0.02f) return;
            var push = apart / close * ((Wide - close) / 2);
            // Closer than their shoulders are wide they stand side on to each other as well.
            var turned = Mathf.Clamp((Shoulders - close) / (Shoulders - Narrow), 0, 1);
            // Who has a wall behind him goes aside of it, or leaves it to the other.
            Vector3 mineGo = Give(a, x, -push), hisGo = Give(b, y, push);
            if (mineGo == Vector3.Zero) hisGo *= 2; else if (hisGo == Vector3.Zero) mineGo *= 2;
            if (close < 0.66f) x.Passing = y.Passing = true;
            Add(x, mineGo, Turned(a, x, apart / close) * turned); Add(y, hisGo, Turned(b, y, -apart / close) * turned);
            return;
        }

        // Somebody walked by hand is taken past by the rules, on a side they choose: who gave way to him on another went to the wrong one, and back through him.
        var when = Mathf.Clamp(-apart.Dot(speed) / (pace * pace), 0, !told && (a.Led || b.Led) ? 0.3f : Ahead);
        var nearest = apart + speed * when;
        // The way they go past each other, and how wide of it.
        Vector3 along = speed / pace, across = new(-along.Z, 0, along.X);
        float lateral = apart.Dot(across), length = nearest.Dot(along);
        // Hard by each other a stride counts too: his hind foot is still beside his friend when he himself is past.
        var Long = told ? 1.1f : Wide;
        if (Mathf.Abs(lateral) >= Wide || Mathf.Abs(length) >= Long) { if (apart.Length() > 1.6f) _sides.Remove(key); return; }
        if (!_sides.TryGetValue(key, out var side) || told)
        {
            // Told by the rules on which side there is room; else the side he is on already, else to his right, as anybody would.
            var walker = told ? a.Past(b.Id) is not null ? a : b : x.Speed.Length() >= y.Speed.Length() ? a : b;
            var other = walker == a ? b : a;
            var way = _own[walker].Speed.Normalized();
            if (walker.Past(other.Id) is { } right) side = Mathf.Sign((walker == a ? 1 : -1) * across.Dot(way.Cross(Vector3.Up)) * (right ? -1 : 1));
            else side = Mathf.Abs(lateral) > 0.12f ? Mathf.Sign(lateral) : Mathf.Sign((walker == a ? 1 : -1) * -across.Dot(way.Cross(Vector3.Up)));
            if (side == 0) side = 1;
            _sides[key] = side;
        }

        // Round a corner what was left of him may be right of him.
        if (!told && lateral * side < -0.2f) _sides[key] = side = -side;

        x.Passing = y.Passing = true;
        // Round, not square: ahead of him and behind him less will do.
        var round = Mathf.Sqrt(Mathf.Max(0, 1 - length * length / (Long * Long)));
        float has = lateral * side, needs = Wide * round - has;
        if (needs <= 0) return;
        float ax = x.Speed.Length(), by = y.Speed.Length(), share = Mathf.Clamp(ax / Mathf.Max(ax + by, 0.01f), 0.38f, 0.62f);
        // Who takes aim or is up on something stays where he is.
        // Taken past by the rules he has the wall on his other side already; the one who stands in the middle has the room.
        if (told) share = a.Past(b.Id) is not null ? 0.35f : 0.65f;
        if (a.Aiming && !b.Aiming) share = 0.1f; else if (b.Aiming && !a.Aiming) share = 0.9f;
        float mine = Mathf.Min(needs * share, 0.36f), his = Mathf.Min(needs * (1 - share), 0.36f);
        var edge = Mathf.Clamp((Wide * round - has) / (Wide - Narrow), 0, told ? Thin : 1);
        if (told)
        {
            (x.With, y.With) = (y, x);
            var led = a.Past(b.Id) is not null ? a : b;
            var there = led == a ? b : a;
            x.Gate = y.Gate = there.Feet;
            (x.Goes, y.Goes) = (led == a, led == b);
            x.Across = y.Across = Bearings.Ahead(led.Bearing).Cross(Vector3.Up);
        }
        Add(x, -across * (side * mine), Turned(a, x, across * side) * edge);
        Add(y, across * (side * his), Turned(b, y, -across * side) * edge);
    }

    /// <summary>Out of the way of a barrel that is levelled past him: whoever takes aim does not lift it for a friend.</summary>
    private void Before(Actor aims, Actor man)
    {
        Own his = _own[aims], own = _own[man];
        if (!((SoldierFigure)aims.Figure).Levels || Mathf.Abs(man.Feet.Y - aims.Feet.Y) > 1 || own.Stands.DistanceSquaredTo(his.Stands) > 5) return;
        // Where it will be: he holds it up until his friend is out of the way.
        Vector3 along = Bearings.Ahead(aims.Wanted), butt = his.Stands with { Y = 0 }, muzzle = butt + along * 0.85f;
        if (!aims.Crouched && man.Crouched && his.Muzzle.Y > man.Feet.Y + 1.35f && his.Muzzle.Y < his.Butt.Y + 0.2f) return;
        var on = Geometry3D.GetClosestPointToSegment(own.Stands with { Y = 0 }, butt, muzzle + along * 0.25f);
        var off = (own.Stands - on) with { Y = 0 };
        const float Room = 0.36f;
        if (off.Length() >= Room) return;
        var across = along.Cross(Vector3.Up);
        var side = Mathf.Abs(off.Dot(across)) > 0.03f ? Mathf.Sign(off.Dot(across)) : 1;
        // Before the muzzle's end it may be shorter to stay back than to step aside.
        Add(own, across * (side * (Room - Mathf.Abs(off.Dot(across)))), 0);
    }

    private static void Faces(Actor man, Own own, Vector3 other)
    {
        var far = other.Length();
        if (far is > 1.15f or < 0.02f || own.Speed.Length() > 0.3f) return;
        var before = Bearings.Ahead(man.Bearing).Dot(other / far);
        own.WantsCrowded = Mathf.Max(own.WantsCrowded, Mathf.SmoothStep(0.5f, 0.85f, before) * Mathf.Clamp((1.15f - far) / 0.35f, 0, 1));
    }

    private static void Add(Own own, Vector3 off, float edge)
    {
        own.Wants = (own.Wants + off).LimitLength(0.42f);
        if (Mathf.Abs(edge) > Mathf.Abs(own.WantsEdge)) own.WantsEdge = edge;
    }

    /// <summary>Which way he turns his shoulders to be narrow towards the other: his chest and his rifle away from him. 1 is to his left.</summary>
    private static float Turned(Actor man, Own own, Vector3 other)
    {
        var ahead = Bearings.Ahead(man.Bearing);
        var right = ahead.Cross(Vector3.Up);
        float beside = other.Dot(right), before = other.Dot(ahead);
        // Whoever has him right before him or behind him is narrow enough only when he turns a side to him, whichever.
        if (Mathf.Abs(beside) < 0.35f) return before > 0 ? 0.8f : 0;
        return beside > 0 ? 1 : -1;
    }
}

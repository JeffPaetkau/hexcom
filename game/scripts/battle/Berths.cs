using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Hexcom.Game.Play;

/// <summary>
/// Two men close by each other: the one who walks keeps to his side and turns a shoulder, the one who stands gives him half a step. The places they belong
/// to stay as they are; what is added is only ever in the picture, and gone again when they are past.
/// </summary>
internal sealed class Berths
{
    /// <summary>Between the middles of two men who pass: with their shoulders square, and turned as far as they turn.</summary>
    private const float Shoulders = 0.70f, Narrow = 0.46f;

    private const float Ahead = 0.6f;

    private sealed class Own
    {
        public Vector3 Was, Speed, Wants;
        public float Edge, WantsEdge, Crowded, WantsCrowded;
        /// <summary>Where he is drawn but for what he gives way: beside a wall that is off his place already.</summary>
        public Vector3 Stands;
        public Vector3 Butt, Muzzle;
        public Rods Shape = null!;
    }

    /// <summary>About where a man is, for another's weapon.</summary>
    internal sealed class Rods { public Vector3 At, Hips, Neck, Eye; }

    private readonly Dictionary<Actor, Own> _own = new();
    private readonly Dictionary<(int, int), float> _sides = new();
    private readonly Solids? _solids;

    public Berths(Solids? solids) => _solids = solids;

    public void Look(IReadOnlyCollection<Actor> all, ulong frame, float real)
    {
        if (real <= 0) return;
        foreach (var a in all) if (a.Down && a.Showing != Showing.Hidden && a.Figure is SoldierFigure { Lies: true } f && !_lies.ContainsKey(a)) _lies[a] = Lying(f);
        var men = all.Where(a => !a.Down && a.Showing != Showing.Hidden && a.Figure is SoldierFigure).ToList();
        foreach (var gone in _own.Keys.Where(a => !men.Contains(a)).ToList()) _own.Remove(gone);
        foreach (var man in men)
        {
            if (!_own.TryGetValue(man, out var own)) _own[man] = own = new Own { Was = man.Feet, Shape = new Rods() };
            var gone = man.Feet - own.Was;
            own.Speed = frame - man.MovedOn > 1 || gone.Length() > 1 ? Vector3.Zero : own.Speed.Lerp((gone with { Y = 0 }) / real, 1 - Mathf.Exp(-real / 0.05f));
            (own.Was, own.Wants, own.WantsEdge, own.WantsCrowded) = (man.Feet, Vector3.Zero, 0, 0);
            own.Stands = man.Feet + ((SoldierFigure)man.Figure).OffPlace;
            // On his knees he is longer than wide.
            if (man.Crouched) own.Stands += Bearings.Ahead(man.Bearing) * 0.12f;
            (own.Butt, own.Muzzle) = ((SoldierFigure)man.Figure).Barrel;
            own.Shape.At = man.Figure.Node.GlobalPosition;
            (own.Shape.Hips, own.Shape.Neck, own.Shape.Eye) = ((SoldierFigure)man.Figure).Trunk;
        }

        for (var i = 0; i < men.Count; i++)
            for (var j = 0; j < i; j++) { Meet(men[i], men[j]); Before(men[i], men[j]); Before(men[j], men[i]); }

        foreach (var man in men)
        {
            var own = _own[man];
            // Never into a wall for it.
            for (var k = 0; k < 5 && own.Wants != Vector3.Zero && !Free(man, own.Stands, own.Wants, Mathf.Abs(own.WantsEdge) > 0.5f ? 0.23f : 0.30f); k++) own.Wants = k == 4 ? Vector3.Zero : own.Wants * 0.7f;
            own.Edge = Mathf.MoveToward(own.Edge, own.WantsEdge, real / (Mathf.Abs(own.WantsEdge) > Mathf.Abs(own.Edge) ? 0.22f : 0.4f));
            own.Crowded = Mathf.MoveToward(own.Crowded, own.WantsCrowded, real / 0.3f);
            ((SoldierFigure)man.Figure).Berth(own.Wants, own.Edge, own.Crowded, own.Speed.Length() > 0.3f ? High(man.Feet, own.Speed) : 0);
        }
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
    private float High(Vector3 at, Vector3 speed)
    {
        var high = 0f;
        foreach (var rods in _lies.Values)
            foreach (var (a, b, round) in rods)
            {
                if (Mathf.Abs(a.Y - at.Y) > 1) continue;
                Vector3 from = at with { Y = 0 }, to = from + speed.LimitLength(1) * 0.55f;
                var near = Geometry3D.GetClosestPointsBetweenSegments(from, to, a with { Y = 0 }, b with { Y = 0 });
                if (near[0].DistanceTo(near[1]) < round + 0.26f) high = Mathf.Max(high, Mathf.Max(a.Y, b.Y) + round - at.Y);
            }
        return Mathf.Min(high, 0.55f);
    }

    /// <summary>A place for a boot beside whoever lies there, not on him.</summary>
    public Vector3 Beside(Vector3 boot)
    {
        foreach (var rods in _lies.Values)
        {
            if (rods[0].A.DistanceSquaredTo(boot) > 4) continue;
            for (var turn = 0; turn < 3; turn++)
            {
                (float deep, var out_) = (0f, Vector3.Zero);
                foreach (var (a, b, round) in rods)
                {
                    Vector3 on = Geometry3D.GetClosestPointToSegment(boot with { Y = 0 }, a with { Y = 0 }, b with { Y = 0 }), off = (boot - on) with { Y = 0 };
                    var d = round + 0.09f - off.Length();
                    if (d > deep) (deep, out_) = (d, off.Length() > 0.01f ? off.Normalized() : (b - a).Cross(Vector3.Up).Normalized());
                }
                if (deep <= 0) break;
                boot += out_ * Mathf.Min(deep, 0.16f);
            }
        }
        return boot;
    }

    private bool Free(Actor man, Vector3 stands, Vector3 off, float room)
    {
        if (_solids is null) return true;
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
        var Wide = Shoulders + (a.Crouched || b.Crouched ? 0.14f : 0);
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
            Add(x, -push, Turned(a, x, apart / close) * turned); Add(y, push, Turned(b, y, -apart / close) * turned);
            return;
        }

        var when = Mathf.Clamp(-apart.Dot(speed) / (pace * pace), 0, Ahead);
        var nearest = apart + speed * when;
        // The way they go past each other, and how wide of it.
        Vector3 along = speed / pace, across = new(-along.Z, 0, along.X);
        float lateral = apart.Dot(across), length = nearest.Dot(along);
        if (Mathf.Abs(lateral) >= Wide || Mathf.Abs(length) >= Wide) { if (apart.Length() > 1.6f) _sides.Remove(key); return; }
        if (!_sides.TryGetValue(key, out var side))
        {
            // Told by the rules on which side there is room; else the side he is on already, else to his right, as anybody would.
            var walker = x.Speed.Length() >= y.Speed.Length() ? a : b;
            var other = walker == a ? b : a;
            var way = _own[walker].Speed.Normalized();
            if (walker.Passes == other.Id) side = Mathf.Sign((walker == a ? 1 : -1) * across.Dot(way.Cross(Vector3.Up)) * (walker.PassesRight ? -1 : 1));
            else side = Mathf.Abs(lateral) > 0.12f ? Mathf.Sign(lateral) : Mathf.Sign((walker == a ? 1 : -1) * -across.Dot(way.Cross(Vector3.Up)));
            if (side == 0) side = 1;
            _sides[key] = side;
        }

        // Round a corner what was left of him may be right of him.
        if (lateral * side < -0.2f) _sides[key] = side = -side;

        // Round, not square: ahead of him and behind him less will do.
        var round = Mathf.Sqrt(Mathf.Max(0, 1 - length * length / (Wide * Wide)));
        float has = lateral * side, needs = Wide * round - has;
        if (needs <= 0) return;
        float ax = x.Speed.Length(), by = y.Speed.Length(), share = Mathf.Clamp(ax / Mathf.Max(ax + by, 0.01f), 0.38f, 0.62f);
        // Who takes aim or is up on something stays where he is.
        if (a.Aiming && !b.Aiming) share = 0.1f; else if (b.Aiming && !a.Aiming) share = 0.9f;
        float mine = Mathf.Min(needs * share, 0.36f), his = Mathf.Min(needs * (1 - share), 0.36f);
        var edge = Mathf.Clamp((Wide * round - has) / (Wide - Narrow), 0, 1);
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

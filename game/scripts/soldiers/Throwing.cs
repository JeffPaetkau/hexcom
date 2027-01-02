using System;
using System.Collections.Generic;
using Godot;

namespace Hexcom.Game.Soldiers;

/// <summary>How far and from where: over the arm with a step and all of him behind it, over the arm with both boots where they are, underhand.</summary>
internal enum ThrowKind { Long, Half, Toss }

/// <summary>A value that passes through its keys without stopping at them: its speed has no jump anywhere.</summary>
internal sealed class Track
{
    private readonly List<(float At, Vector3 To, bool Still)> _keys = new();

    /// <param name="still">It comes to rest there.</param>
    public Track Key(float at, Vector3 to, bool still = false) { _keys.Add((at, to, still)); return this; }

    public Track Key(float at, float x, float y, float z, bool still = false) => Key(at, new Vector3(x, y, z), still);

    public Vector3 At(float t)
    {
        int last = _keys.Count - 1;
        if (t <= _keys[0].At) return _keys[0].To;
        if (t >= _keys[last].At) return _keys[last].To;
        int i = 0;
        while (_keys[i + 1].At <= t) i++;
        float h = _keys[i + 1].At - _keys[i].At, s = (t - _keys[i].At) / h, s2 = s * s, s3 = s2 * s;
        return _keys[i].To * (2 * s3 - 3 * s2 + 1) + Goes(i) * ((s3 - 2 * s2 + s) * h) + _keys[i + 1].To * (3 * s2 - 2 * s3) + Goes(i + 1) * ((s3 - s2) * h);
    }

    /// <summary>How fast it goes through a key: between what comes before and what comes after, the nearer one counting more.</summary>
    private Vector3 Goes(int i)
    {
        if (i == 0 || i == _keys.Count - 1 || _keys[i].Still) return Vector3.Zero;
        float a = _keys[i].At - _keys[i - 1].At, b = _keys[i + 1].At - _keys[i].At;
        return ((_keys[i].To - _keys[i - 1].To) * (b / a) + (_keys[i + 1].To - _keys[i].To) * (a / b)) / (a + b);
    }
}

/// <summary>
/// An arm by its joints, in the chest's frame, and not by where its hand is: which way the upper arm points, which way the elbow bends and how far, where the palm
/// looks and how far the wrist is bent. The hand then goes in arcs as a hand does, and no wrist is ever bent further than is said here.
/// </summary>
internal sealed class ArmTrack
{
    private static readonly float Upper = Rig.Offset(Rig.LowerArmR).Length(), Lower = Rig.Offset(Rig.HandR).Length();

    private readonly bool _right;
    /// <summary>The last has the elbow (0 straight) and the wrist (above 0 to the palm), degrees, and how open the hand is.</summary>
    private readonly Track _upper = new(), _bend = new(), _palm = new(), _much = new();

    public ArmTrack(bool right) => _right = right;

    private Vector3 Shoulder => new(_right ? 0.2114f : -0.2114f, 0, 0);

    /// <summary>Where the shoulder is once it has gone along with a hand that far off.</summary>
    private Vector3 Along(Vector3 wrist)
    {
        Vector3 root = Rig.Rest[_right ? Rig.ClavicleR : Rig.ClavicleL] - Rig.Shoulders, bone = Shoulder - root;
        return root + PoseSolver.Shrugged(bone, wrist - Shoulder);
    }

    public ArmTrack Key(float at, Vector3 upper, Vector3 bend, Vector3 palm, float elbow, float wrist, float open, bool still = false)
    {
        upper = upper.Normalized();
        _upper.Key(at, upper, still); _bend.Key(at, (bend - upper * bend.Dot(upper)).Normalized(), still); _palm.Key(at, palm.Normalized(), still); _much.Key(at, new(elbow, wrist, open), still);
        return this;
    }

    /// <summary>The same for a place his palm is to be at.</summary>
    public ArmTrack Reach(float at, Vector3 place, Vector3 elbow, Vector3 palm, float wrist, float open, bool still = false)
    {
        Vector3 fore = (place - Shoulder).Normalized(), upper = fore;
        for (int i = 0; i < 12; i++)
        {
            Vector3 hand = place - Off(Turned(fore, palm, wrist)), line = hand - Along(hand);
            float d = Mathf.Clamp(line.Length(), 0.12f, (Upper + Lower) * 0.995f);
            line = line.Normalized();
            Vector3 pole = (elbow - line * elbow.Dot(line)).Normalized();
            float along = (Upper * Upper + d * d - Lower * Lower) / (2 * d);
            upper = line * along + pole * Mathf.Sqrt(Mathf.Max(0, Upper * Upper - along * along));
            fore = (line * d - upper).Normalized(); upper = upper.Normalized();
        }

        return Key(at, upper, fore - upper * fore.Dot(upper), palm, Mathf.RadToDeg(upper.AngleTo(fore)), wrist, open, still);
    }

    /// <summary>Where its parts point then, and how open the hand is.</summary>
    public (Recordings.Limb Limb, float Open) At(float t)
    {
        Vector3 upper = _upper.At(t).Normalized(), bend = _bend.At(t), much = _much.At(t);
        bend = (bend - upper * bend.Dot(upper)).Normalized();
        float elbow = Mathf.DegToRad(Mathf.Clamp(much.X, 4, 140));
        Vector3 fore = upper * Mathf.Cos(elbow) + bend * Mathf.Sin(elbow);
        Basis hand = new(Turned(fore, _palm.At(t), Mathf.Clamp(much.Y, -50, 50)));
        return (new(upper, fore, hand.X, hand.Z), Mathf.Clamp(much.Z, 0, 1));
    }

    /// <summary>An arm whose parts point like that: the hand is where that brings it, and no wrist is bent further than one goes.</summary>
    public void Put(in Recordings.Limb limb, float open, ref Pose p)
    {
        Vector3 fingers = limb.Fingers.Normalized(), fore = limb.Fore.Normalized();
        float bent = fore.AngleTo(fingers), most = Mathf.DegToRad(48);
        if (bent > most) fingers = fore.Slerp(fingers, most / bent);
        Quaternion turn = Pose.Palm(fingers, limb.Palm);
        // Once and not until it comes out even: across his chest that has two answers, and he would go from one to the other in a frame.
        Vector3 arm = limb.Upper * Upper + fore * Lower, from = Along(Shoulder + arm);
        Vector3 at = from + arm + Off(turn);
        if (_right) (p.RightHand, p.RightTurn, p.RightElbow, p.RightOpen) = (at, turn, limb.Upper, open);
        else (p.LeftHand, p.LeftTurn, p.LeftElbow, p.LeftOpen) = (at, turn, limb.Upper, open);
    }

    private static Quaternion Turned(Vector3 fore, Vector3 palm, float wrist)
    {
        float w = Mathf.DegToRad(wrist);
        palm = (palm - fore * palm.Dot(fore)).Normalized();
        return Pose.Palm(fore * Mathf.Cos(w) + palm * Mathf.Sin(w), palm * Mathf.Cos(w) - fore * Mathf.Sin(w));
    }

    /// <summary>From the wrist to the middle of the palm.</summary>
    private Vector3 Off(Quaternion turn)
    {
        Transform3D rest = _right ? Rig.PalmR : Rig.PalmL;
        return new Basis(turn) * rest.Basis.Transposed() * (rest.Origin - Rig.Rest[_right ? Rig.HandR : Rig.HandL]);
    }
}

/// <summary>
/// A grenade: the rifle down on its sling, the grenade out of its pouch, both hands together before his chest and the pin drawn as they part; from there to the end
/// of the follow-through it is a throw somebody made, <see cref="Recordings.Throws"/>; and both hands to the rifle again. What is a ball player's and no soldier's is
/// less here: how far he turns away from it, how long the step is, how deep he bends after it.
/// </summary>
internal sealed class Throwing : Motion
{
    private readonly ThrowKind _kind;
    private readonly Vector3 _toward;
    private readonly Color _shell;
    private readonly bool _kneels;
    private readonly float _rises;
    private readonly Vector3 _room;
    private readonly Recordings.Throw _thrown;
    private readonly ArmTrack _right = new(true), _left = new(false);
    private readonly Track _ready = new(), _look = new();
    private readonly List<(float At, Action<Soldier> Do)> _events = new();
    private int _fired;
    private float _rate;
    private readonly float _swing;

    /// <summary>When the recorded man takes over, and where in his time; until when he is followed.</summary>
    private const float From = 0.45f;
    private readonly float _since, _until;

    /// <summary>When it leaves his hand, and when he is done, in seconds.</summary>
    public float Leaves { get; }

    public float Over { get; }

    /// <param name="fast">How fast it has to leave his hand, m/s: the swing is as quick as that wants.</param>
    /// <param name="room">How far it is to whatever stands at his right, at his left and behind him, as high as his arms go.</param>
    /// <param name="over">What he kneels behind he throws over: he comes up off his heel for it.</param>
    public Throwing(ThrowKind kind, Vector3 toward, float fast, bool kneels, bool over, Vector3 room, Color shell)
    {
        // What is left of an arm's length beside the shoulder that has to stay out of the wall.
        _room = new Vector3(Of(room.X, 0.30f), Of(room.Y, 0.30f), Of(room.Z, 0.22f));
        static float Of(float far, float from) => far > 0.99f ? 1 : Mathf.Clamp((far - from) / 0.62f, 0.15f, 1);
        (_kind, _toward, _kneels, _shell, _rises) = (kind, toward, kneels, shell, over ? 0.15f : 0);
        (_thrown, _since, float after, float early) = kind switch
        {
            ThrowKind.Long => (Recordings.Throws.Far, 0, 0.44f, -0.055f), ThrowKind.Half => (Recordings.Throws.Half, 0.04f, 0.40f, -0.035f), _ => (Recordings.Throws.Under, 0.16f, 0.34f, 0),
        };
        Leaves = From + _thrown.Lets - early - _since; _until = Leaves + after; Over = _until + 0.44f;
        Hands();
        _swing = Mathf.Clamp(fast / (kind switch { ThrowKind.Long => 12f, ThrowKind.Half => 8f, _ => 6f }), 0.8f, 1.25f);
        On(0.28f, s => s.ShowGrenade(_shell));
        On(Leaves, s => { s.ShowGrenade(null); s.LetGo(_toward, 1); });
        if (!_kneels) Steps();
    }

    private void On(float at, Action<Soldier> what) => _events.Add((at, what));

    private static readonly Vector3 In = Vector3.Left;

    /// <summary>What no recording has: out of the pouch, up to his chest, a finger through the ring; and at the end to the rifle that hangs before him.</summary>
    private void Hands()
    {
        Vector3 outward = new(0.75f, -0.35f, 0.75f), low = new(0.55f, -0.95f, 0.15f), lowL = new(-0.6f, -0.9f, 0.1f);
        float back = _until + 0.10f;
        _right.Reach(0, new(0.225f, -0.40f, -0.13f), outward, In, 6, 0.5f)
            .Reach(0.23f, new(0.215f, -0.455f, -0.10f), outward, In, 14, 0.62f, true).Reach(0.30f, new(0.215f, -0.440f, -0.11f), outward, In, 18, 0.24f)
            .Reach(0.49f, new(0.045f, -0.185f, -0.335f), low, new(-0.85f, 0.15f, 0.5f), 12, 0.24f).Reach(0.66f, new(0.075f, -0.180f, -0.330f), low, new(-0.85f, 0.15f, 0.5f), 12, 0.24f, true)
            .Reach(back, new(0.10f, -0.27f, -0.27f), new(0.5f, -1, 0.3f), new(-0.8f, 0, 0.5f), 4, 0.35f, true);
        _left.Reach(0, new(-0.05f, -0.33f, -0.32f), lowL, new(0.7f, 0.1f, 0.7f), 5, 0.4f, true).Reach(0.26f, new(-0.05f, -0.33f, -0.32f), lowL, new(0.7f, 0.1f, 0.7f), 5, 0.4f)
            .Reach(0.47f, new(-0.045f, -0.135f, -0.350f), lowL, new(0.85f, -0.35f, 0.4f), 14, 0.35f, true).Reach(0.53f, new(-0.050f, -0.135f, -0.350f), lowL, new(0.85f, -0.35f, 0.4f), 14, 0.15f)
            .Reach(0.67f, new(-0.230f, -0.105f, -0.345f), lowL, new(0.85f, -0.35f, 0.4f), 6, 0.15f, true)
            .Reach(back, new(-0.05f, -0.28f, -0.34f), new(-0.6f, -0.9f, 0.1f), new(0.7f, 0.1f, 0.7f), 5, 0.4f, true);
        // His chest over what his hands do; and his eyes down at what he takes, at the pin, and then at the place and nowhere else.
        _ready.Key(0, 9, -5, 1).Key(0.27f, 14, -12, 3).Key(0.48f, 12, -14, 1).Key(0.70f, 9, -20, 1);
        _look.Key(0, 8, 0, 0).Key(0.20f, 20, -12, 0).Key(0.45f, 24, 0, 0).Key(0.55f, 20, 0, 0).Key(0.75f, 0, 0, 0);
    }

    /// <summary>When the boot of the recorded man is down, his weight is on it: it is lifted so much earlier here.</summary>
    private void Steps()
    {
        switch (_kind)
        {
            case ThrowKind.Long:
                Vector3 back = new(0.17f, -62, 0.14f), ahead = new(-0.13f, 2, -0.60f);
                On(0.30f, s => s.Brace = (new(-0.14f, -14, -0.14f), back, 0));
                On(Leaves - 0.44f, s => s.Brace = (ahead, back, 14));
                On(Leaves - 0.10f, s => s.Brace = (ahead, back, 46));
                // What is left of it he catches with the other boot, and comes back to where he stood.
                On(Leaves + 0.14f, s => s.Brace = (ahead, new(0.17f, -16, -0.34f), 6));
                break;
            case ThrowKind.Half:
                On(0.36f, s => s.Brace = (new(-0.15f, 0, -0.27f), new(0.18f, -42, 0.16f), 0));
                On(Leaves - 0.12f, s => s.Brace = (new(-0.15f, 0, -0.27f), new(0.18f, -42, 0.16f), 26));
                break;
            default:
                On(0.52f, s => s.Brace = (new(-0.15f, 3, -0.36f), new(0.18f, -30, 0.13f), 4));
                On(Leaves - 0.10f, s => s.Brace = (new(-0.15f, 3, -0.36f), new(0.18f, -30, 0.13f), 22));
                break;
        }

        On(_until + 0.06f, s => s.Brace = null);
    }

    public override bool Step(Soldier s, float dt)
    {
        if (_rate == 0) _rate = s.AboutOne(0.04f);
        // Only the swing is quicker or slower; the rest takes what it takes.
        Time += dt * _rate * Mathf.Lerp(1, _swing, Mathf.SmoothStep(Leaves - 0.34f, Leaves - 0.12f, Time) * (1 - Mathf.SmoothStep(Leaves + 0.04f, Leaves + 0.24f, Time)));
        while (_fired < _events.Count && Due() is var next && _events[next].At <= Time) { Action<Soldier> what = _events[next].Do; (_events[next], _events[_fired]) = (_events[_fired], _events[next]); _fired++; what(s); }
        return Time >= Over;
    }

    /// <summary>The earliest that has not been.</summary>
    private int Due()
    {
        int first = _fired;
        for (int i = _fired + 1; i < _events.Count; i++) if (_events[i].At < _events[first].At) first = i;
        return first;
    }

    public override void Shape(Soldier s, ref Pose p)
    {
        float t = Time, counts = Mathf.SmoothStep(0, 0.22f, t) * (1 - Mathf.SmoothStep(Over - 0.40f, Over, t));
        if (counts <= 0) return;
        Pose q = p;
        q.Aiming = 0; q.Slung = 0; q.LeftSlide = Vector3.Zero;
        float his = Mathf.SmoothStep(From + 0.02f, From + 0.30f, t), arms = Mathf.SmoothStep(From, From + 0.36f, t) * (1 - Mathf.SmoothStep(_until - 0.20f, _until + 0.12f, t));
        (BodyShift body, Recordings.Limb left, Recordings.Limb right) = _thrown.At(t - From + _since);
        BodyShift began = _thrown.Body[0];

        // How much of it is his. A grenade goes up and far, a ball goes down and flat: he leans back from it and his arm goes the higher way.
        bool far = _kind == ThrowKind.Long, under = _kind == ThrowKind.Toss;
        float knee = _kneels ? 0.55f : 1, hip = (far ? 0.62f : 0.9f) * knee, chest = (far ? 0.72f : 0.85f) * (_kneels ? 0.85f : 1);
        float near = Mathf.SmoothStep(Leaves - 0.34f, Leaves - 0.06f, t) * (1 - Mathf.SmoothStep(Leaves + 0.03f, Leaves + 0.26f, t)), after = Mathf.SmoothStep(Leaves, Leaves + 0.2f, t);
        float up = under ? 0 : near;
        Vector3 went = body.Place - began.Place;
        float deep = under ? -0.05f : far ? -0.06f : -0.05f, shifts = far || _kneels ? 0 : Mathf.Lerp(0.05f, -0.11f, Mathf.SmoothStep(Leaves - 0.32f, Leaves + 0.08f, t));
        q.Pelvis += new Vector3(went.X * (far ? 0.35f : 0.8f), (Mathf.Min(0, went.Y) * (far ? 0.9f : 1) + deep), went.Z * (far ? 0.56f : 0.8f) + shifts) * his * (_kneels ? 0.4f : 1) + Vector3.Up * (_rises * his);
        q.Hip = Vector3.Zero.Lerp(new(Mathf.Lerp(body.Hip.X * 0.6f, body.Hip.X * 0.5f, after), body.Hip.Y * hip, body.Hip.Z * 0.6f), his) + new Vector3(4, -6, 0) * (1 - his);
        Vector3 turned = new(body.Chest.X * Mathf.Lerp(1, far ? 0.6f : 0.9f, after) - 13 * up, body.Chest.Y * Mathf.Lerp(chest, chest * 0.7f, after), body.Chest.Z * (far ? 0.8f : 0.35f));
        q.Chest = _ready.At(t).Lerp(turned, his);
        q.Head = _look.At(t).Lerp(new(Mathf.Clamp(body.Head.X * 0.4f, -4, 10), body.Head.Y * 0.2f, body.Head.Z * 0.4f), his);
        Hangs(ref q);

        // The arm he points with points at the place still, though he turns less far from it.
        if (far) left = left.Turned(new Quaternion(Vector3.Back, Mathf.DegToRad(12)));
        left = left.Turned(new Quaternion(Vector3.Up, Mathf.DegToRad(body.Chest.Y - turned.Y) * 0.7f));
        right = right.Turned(new Quaternion(Vector3.Right, Mathf.DegToRad(18 * up)));
        // A glove for catching hangs from the recorded man's left hand, and his right has nothing heavy to let go of: it goes on after the grenade with the fingers first.
        left = left with { Fingers = left.Fingers.Lerp(left.Fore, 0.7f) };
        if (!under) right = right with { Fingers = right.Fingers.Lerp(right.Fore + right.Palm * 0.35f, 0.9f * Mathf.SmoothStep(Leaves - 0.03f, Leaves + 0.08f, t)) };
        if (_room != Vector3.One)
        {
            Basis faces = Rig.Turn(0, turned.Y, 0);
            left = Within(left, faces); right = Within(right, faces);
        }

        (Recordings.Limb r, float openR) = _right.At(t); (Recordings.Limb l, float openL) = _left.At(t);
        float lets = Mathf.SmoothStep(Leaves - 0.03f, Leaves + 0.06f, t);
        _right.Put(r.Towards(right, arms), Mathf.Lerp(openR, Mathf.Lerp(0.24f, 0.62f, lets), arms), ref q);
        _left.Put(l.Towards(left, arms), Mathf.Lerp(openL, 0.5f, arms), ref q);
        q.RightOn = 0; q.Supple = 1;
        // His left steadies the rifle until the other hand has what it went for.
        q.LeftOn = 1 - Mathf.SmoothStep(0.22f, 0.38f, t);
        p = Pose.Lerp(p, q, counts);
    }

    /// <summary>An arm that has a wall beside it or behind it goes up before the wall.</summary>
    private Recordings.Limb Within(in Recordings.Limb limb, Basis faces)
    {
        return new(Keep(limb.Upper), Keep(limb.Fore), limb.Fingers, limb.Palm);

        Vector3 Keep(Vector3 v)
        {
            v = faces * v;
            float x = Soft(v.X, v.X > 0 ? _room.X : _room.Y), z = v.Z > 0 ? Soft(v.Z, _room.Z) : v.Z;
            return faces.Transposed() * new Vector3(x, v.Y + Mathf.Abs(v.X - x) + v.Z - z, z).Normalized();
        }

        static float Soft(float v, float most) => most >= 1 ? v : most * (float)Math.Tanh(v / most);
    }

    /// <summary>On its sling: plumb from his shoulders whichever way he bends, and turning with him only half as far as his chest.</summary>
    private static void Hangs(ref Pose q)
    {
        float yaw = Mathf.Lerp(q.Hip.Y, q.Chest.Y, 0.5f), back = Mathf.Sin(Mathf.DegToRad(Mathf.Max(0, -q.Chest.X)));
        q.Hold(Rig.Turn(0, yaw, 0) * new Vector3(0.09f, -0.32f, -0.215f - 0.32f * back), yaw + 34, -56, 14);
    }

    public override void End(Soldier s) => s.ShowGrenade(null);
}

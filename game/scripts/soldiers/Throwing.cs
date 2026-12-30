using System;
using System.Collections.Generic;
using Godot;

namespace Hexcom.Game.Soldiers;

/// <summary>How far and from where: over the arm with all of him behind it, underhand, or from his knee.</summary>
internal enum ThrowKind { Long, Toss, Knee }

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

    public void Shape(float t, ref Pose p)
    {
        Vector3 upper = _upper.At(t).Normalized(), bend = _bend.At(t), much = _much.At(t);
        bend = (bend - upper * bend.Dot(upper)).Normalized();
        float elbow = Mathf.DegToRad(Mathf.Clamp(much.X, 4, 140));
        Vector3 fore = upper * Mathf.Cos(elbow) + bend * Mathf.Sin(elbow);
        Quaternion turn = Turned(fore, _palm.At(t), Mathf.Clamp(much.Y, -50, 50));
        Vector3 arm = upper * Upper + fore * Lower, from = Shoulder;
        for (int i = 0; i < 4; i++) from = Along(from + arm);
        Vector3 at = from + arm + Off(turn);
        if (_right) (p.RightHand, p.RightTurn, p.RightElbow, p.RightOpen) = (at, turn, upper, Mathf.Clamp(much.Z, 0, 1));
        else (p.LeftHand, p.LeftTurn, p.LeftElbow, p.LeftOpen) = (at, turn, upper, Mathf.Clamp(much.Z, 0, 1));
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
/// A grenade: the rifle down on its sling, the grenade out of its pouch, both hands together before his chest and the pin drawn, back over the rear boot with the
/// other arm out at the target, and through hip, chest, elbow and wrist one after another. He follows it by a step and goes down, both hands to the rifle again.
/// </summary>
internal sealed class Throwing : Motion
{
    private readonly ThrowKind _kind;
    private readonly Vector3 _toward;
    private readonly Color _shell;
    private readonly bool _kneels;
    private readonly Track _pelvis = new(), _hip = new(), _chest = new(), _head = new();
    private readonly ArmTrack _right = new(true), _left = new(false);
    private readonly List<(float At, Action<Soldier> Do)> _events = new();
    private int _fired;
    private float _rate;
    private readonly float _swing;

    /// <summary>When it leaves his hand, and when he is done, in seconds.</summary>
    public float Leaves { get; }

    public float Over { get; }

    /// <param name="fast">How fast it has to leave his hand, m/s: the swing is as quick as that wants.</param>
    /// <param name="over">What he kneels behind he throws over: he comes up off his heel for it.</param>
    public Throwing(ThrowKind kind, Vector3 toward, float fast, bool kneels, bool over, Color shell)
    {
        (_kind, _toward, _kneels, _shell) = (kind, toward, kneels, shell);
        (Leaves, Over) = kind == ThrowKind.Toss ? (1.32f, 2.05f) : (1.375f, 2.25f);
        Ready();
        if (kind == ThrowKind.Toss) Underhand(); else Overarm(over ? 0.15f : 0);
        _swing = Mathf.Clamp(fast / (kind == ThrowKind.Toss ? 7.3f : 13.2f), 0.6f, 1.3f);
        On(0.38f, s => s.ShowGrenade(_shell));
        On(Leaves, s => { s.ShowGrenade(null); s.LetGo(_toward, 1); });
    }

    private void On(float at, Action<Soldier> what) => _events.Add((at, what));

    private static readonly Vector3 In = Vector3.Left, Ahead = Vector3.Forward;

    /// <summary>What is the same for all: out of the pouch, up to his chest, the pin.</summary>
    private void Ready()
    {
        Vector3 outward = new(0.75f, -0.35f, 0.75f), low = new(0.55f, -0.95f, 0.15f), lowL = new(-0.6f, -0.9f, 0.1f);
        _right.Reach(0, new(0.225f, -0.40f, -0.13f), outward, In, 6, 0.5f)
            .Reach(0.28f, new(0.215f, -0.455f, -0.10f), outward, In, 14, 0.62f, true).Reach(0.40f, new(0.215f, -0.445f, -0.10f), outward, In, 18, 0.24f, true)
            .Reach(0.62f, new(0.045f, -0.185f, -0.335f), low, new(-0.85f, 0.15f, 0.5f), 12, 0.24f, true)
            .Reach(0.80f, new(0.075f, -0.180f, -0.330f), low, new(-0.85f, 0.15f, 0.5f), 12, 0.24f);
        _left.Reach(0, new(-0.05f, -0.33f, -0.32f), lowL, new(0.7f, 0.1f, 0.7f), 5, 0.4f, true).Reach(0.36f, new(-0.05f, -0.33f, -0.32f), lowL, new(0.7f, 0.1f, 0.7f), 5, 0.4f)
            .Reach(0.60f, new(-0.045f, -0.135f, -0.350f), lowL, new(0.85f, -0.35f, 0.4f), 14, 0.35f, true).Reach(0.68f, new(-0.045f, -0.135f, -0.350f), lowL, new(0.85f, -0.35f, 0.4f), 14, 0.15f, true)
            .Reach(0.82f, new(-0.250f, -0.095f, -0.345f), lowL, new(0.85f, -0.35f, 0.4f), 6, 0.15f);
        float k = _kneels ? 0.5f : 1;
        _pelvis.Key(0, 0, -0.01f, 0).Key(0.40f, 0.01f * k, -0.03f * k, 0.01f * k).Key(0.78f, 0.015f * k, -0.03f * k, 0.02f * k);
        _hip.Key(0, 4, -5, 0).Key(0.40f, 5, -8, 1).Key(0.78f, 4, -11, 1);
        _chest.Key(0, 9, -5, 1).Key(0.38f, 14, -10, 3).Key(0.62f, 12, -8, 1).Key(0.78f, 9, -13, 1);
        // Down at what he takes, at the pin, and then at the place and nowhere else.
        _head.Key(0, 8, 0, 0).Key(0.26f, 20, -12, 0).Key(0.58f, 25, 0, 0).Key(0.72f, 21, 0, 0).Key(0.92f, -1, 0, 0);
    }

    private void Overarm(float rises)
    {
        bool knee = _kneels;
        float turns = knee ? 0.8f : 1, down = knee ? 0.3f : 1, moves = knee ? 0.45f : 1;
        void Pelvis(float at, float x, float y, float z, float up = 0) => _pelvis.Key(at, x * moves, y * down + up * rises, z * moves);
        void Hip(float at, float fore, float left, float lean) => _hip.Key(at, fore, left * turns * (knee ? 0.7f : 1), lean);
        void Chest(float at, float fore, float left, float lean) => _chest.Key(at, fore, left * turns, lean);

        Pelvis(1.06f, 0.048f, -0.07f, 0.12f, 0.3f); Pelvis(1.18f, 0.045f, -0.095f, 0.063f, 0.8f); Pelvis(1.30f, -0.10f, -0.125f, -0.168f, 1); Pelvis(1.41f, -0.095f, -0.115f, -0.254f, 1);
        Pelvis(1.60f, -0.03f, -0.15f, -0.32f, 0.3f); Pelvis(1.86f, -0.01f, -0.25f, -0.20f); Pelvis(2.25f, 0, -0.14f, -0.02f);
        // The hip goes first, the chest after it, the arm last: that is where the speed comes from.
        Hip(1.02f, -2, -29, 4); Hip(1.14f, -3, -31, 4); Hip(1.24f, 0, -15, 3); Hip(1.33f, 6, 7, 1); Hip(1.42f, 12, 19, 0); Hip(1.60f, 18, 25, 0); Hip(1.86f, 15, 8, 0); Hip(2.25f, 9, 0, 0);
        Chest(1.04f, -10, -44, 8); Chest(1.18f, -12, -39, 9); Chest(1.28f, -16, -11, 7); Chest(1.35f, -22, 16, 3); Chest(1.42f, -7, 10, -2); Chest(1.60f, 33, 31, -6); Chest(1.86f, 32, 12, -2); Chest(2.25f, 18, 0, 0);
        _head.Key(1.18f, -4, 3, 0).Key(1.42f, 3, 0, 0).Key(1.62f, 8, 0, 0).Key(1.88f, 14, 0, 0).Key(2.25f, 8, 0, 0);

        // Worked out so that the hand gets faster all the way to the release, goes at the target there, and passes well clear of whoever looks over his shoulder.
        _right.Key(0.95f, new(0.43f, -0.88f, 0.22f), new(0.49f, 0.01f, -0.87f), new(-0.9f, 0.1f, -0.3f), 84, 4, 0.24f)
            .Key(1.08f, new(0.75f, -0.65f, 0.12f), new(0.62f, 0.62f, -0.49f), new(-0.45f, 0.1f, -0.9f), 91, -4, 0.24f)
            .Key(1.19f, new(0.74f, -0.64f, 0.21f), new(0.44f, 0.69f, 0.58f), new(-0.10f, 0.35f, -1), 101, -18, 0.24f)
            .Key(1.285f, new(0.98f, 0.18f, 0.04f), new(-0.09f, 0.26f, 0.96f), new(0, 0.90f, -0.40f), 92, -32, 0.24f)
            .Key(1.345f, new(0.87f, 0.47f, 0.12f), new(-0.44f, 0.68f, 0.58f), new(0, 0.50f, -0.87f), 72, -30, 0.36f)
            .Key(1.40f, new(0.79f, 0.50f, -0.36f), new(-0.32f, 0.84f, 0.44f), new(0, -0.10f, -0.99f), 37, -6, 0.55f)
            .Key(1.47f, new(0.54f, 0.10f, -0.84f), new(-0.74f, 0.53f, -0.41f), new(-0.25f, -0.95f, -0.10f), 20, 24, 0.80f)
            .Key(1.62f, new(-0.08f, -0.62f, -0.78f), new(-0.85f, -0.30f, 0.10f), new(-0.20f, -0.25f, 0.95f), 42, 16, 0.60f)
            .Key(1.84f, new(0.15f, -0.88f, -0.45f), new(-0.45f, 0.35f, -0.82f), new(-0.85f, -0.10f, 0.45f), 80, 6, 0.45f)
            .Reach(2.10f, new(0.10f, -0.27f, -0.27f), new(0.5f, -1, 0.3f), new(-0.8f, 0, 0.5f), 4, 0.35f);
        _left.Key(1.06f, new(-0.34f, -0.24f, -0.92f), new(0.2f, 0.7f, 0), new(0.35f, -0.92f, 0.1f), 16, -6, 0.8f).Key(1.20f, new(-0.38f, -0.22f, -0.91f), new(0.2f, 0.7f, 0), new(0.35f, -0.92f, 0.1f), 16, -4, 0.8f)
            .Key(1.32f, new(-0.66f, -0.38f, -0.64f), new(0.3f, 0.3f, -0.9f), new(0.7f, -0.7f, 0.1f), 72, 0, 0.6f)
            .Key(1.44f, new(-0.66f, -0.74f, -0.05f), new(0.4f, 0.2f, -0.9f), new(0.85f, -0.4f, 0.2f), 104, 4, 0.5f)
            .Key(1.70f, new(-0.50f, -0.85f, -0.05f), new(0.5f, 0.2f, -0.9f), new(0.8f, 0, 0.5f), 92, 4, 0.45f)
            .Reach(2.05f, new(-0.05f, -0.28f, -0.34f), new(-0.6f, -0.9f, 0.1f), new(0.7f, 0.1f, 0.7f), 5, 0.4f);
        if (_kneels) return;
        Vector3 back = new(0.19f, -50, 0.22f), ahead = new(-0.15f, 3, -0.58f);
        On(0.80f, s => s.Brace = (new(-0.16f, 4, -0.30f), back, 0));
        On(1.02f, s => s.Brace = (ahead, back, 12));
        On(1.34f, s => s.Brace = (ahead, back, 50));
        // One step after it, so as not to fall over it, and back to where he stood.
        On(1.50f, s => s.Brace = (ahead, new(0.16f, -14, -0.22f), 8));
        On(1.92f, s => s.Brace = null);
    }

    private void Underhand()
    {
        float down = _kneels ? 0.25f : 1, moves = _kneels ? 0.4f : 1;
        void Pelvis(float at, float x, float y, float z) => _pelvis.Key(at, x * moves, y * down, z * moves);
        Pelvis(1.03f, 0.03f, -0.09f, 0.05f); Pelvis(1.18f, 0.01f, -0.115f, -0.03f); Pelvis(1.32f, -0.01f, -0.104f, -0.12f); Pelvis(1.50f, -0.01f, -0.046f, -0.13f); Pelvis(2.05f, 0, -0.03f, 0);
        _hip.Key(1.03f, 8, -17, 2).Key(1.18f, 11, -7, 1).Key(1.32f, 9, 5, 0).Key(1.50f, 7, 8, 0).Key(2.05f, 4, 0, 0);
        _chest.Key(1.03f, 17, -23, 4).Key(1.18f, 22, -11, 3).Key(1.32f, 14, 5, 0).Key(1.50f, 7, 10, -1).Key(2.05f, 10, 0, 0);
        _head.Key(1.18f, 1, 0, 0).Key(1.32f, 0, 0, 0).Key(1.60f, 1, 0, 0).Key(2.05f, 4, 0, 0);
        // Worked out as the other: faster all the way from behind him to the release, and up there as steeply as a short lob goes.
        _right.Key(0.89f, new(0.34f, -0.92f, 0.18f), new(0.12f, -0.15f, -0.98f), new(-0.8f, 0, -0.6f), 50, 2, 0.24f)
            .Key(1.01f, new(0.22f, -0.91f, 0.36f), new(-0.18f, -0.40f, -0.90f), new(-0.35f, -0.35f, -0.85f), 30, -8, 0.24f)
            .Key(1.17f, new(0.01f, -1, -0.01f), new(0.18f, 0.01f, -0.98f), new(-0.20f, 0.05f, -1), 18, -18, 0.24f)
            .Key(1.26f, new(0.03f, -0.90f, -0.44f), new(-0.29f, 0.41f, -0.86f), new(-0.10f, 0.40f, -0.90f), 12, -14, 0.24f)
            .Key(1.32f, new(0.17f, -0.75f, -0.64f), new(-0.10f, 0.64f, -0.76f), new(-0.05f, 0.65f, -0.75f), 28, 0, 0.60f)
            .Key(1.40f, new(0.16f, -0.33f, -0.93f), new(0.19f, 0.93f, -0.30f), new(-0.10f, 0.92f, -0.35f), 41, 10, 0.80f)
            .Key(1.50f, new(0.03f, -0.22f, -0.98f), new(0, 0.98f, -0.22f), new(-0.20f, 0.95f, -0.20f), 42, 12, 0.75f)
            .Key(1.64f, new(0.15f, -0.62f, -0.77f), new(-0.31f, 0.71f, -0.63f), new(-0.6f, 0.5f, 0.3f), 66, 6, 0.50f)
            .Reach(1.90f, new(0.10f, -0.27f, -0.27f), new(0.5f, -1, 0.3f), new(-0.8f, 0, 0.5f), 4, 0.35f);
        _left.Key(1.05f, new(-0.42f, -0.62f, -0.66f), new(0.35f, 0.5f, -0.7f), new(0.7f, -0.6f, 0.2f), 62, 0, 0.55f)
            .Key(1.32f, new(-0.52f, -0.82f, -0.18f), new(0.45f, 0.3f, -0.85f), new(0.85f, -0.4f, 0.2f), 88, 2, 0.5f)
            .Reach(1.80f, new(-0.05f, -0.30f, -0.33f), new(-0.6f, -0.9f, 0.1f), new(0.7f, 0.1f, 0.7f), 5, 0.4f);
        if (_kneels) return;
        On(0.98f, s => s.Brace = (new(-0.15f, 3, -0.50f), new(0.19f, -30, 0.12f), 14));
        On(1.32f, s => s.Brace = (new(-0.15f, 3, -0.50f), new(0.19f, -30, 0.12f), 30));
        On(1.62f, s => s.Brace = null);
    }

    public override bool Step(Soldier s, float dt)
    {
        if (_rate == 0) _rate = s.AboutOne(0.04f);
        // Only the swing is quicker or slower; the rest takes what it takes.
        Time += dt * _rate * Mathf.Lerp(1, _swing, Mathf.SmoothStep(1.0f, 1.22f, Time) * (1 - Mathf.SmoothStep(Leaves + 0.04f, Leaves + 0.24f, Time)));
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
        float t = Time, counts = Mathf.SmoothStep(0, 0.24f, t) * (1 - Mathf.SmoothStep(Over - 0.42f, Over, t));
        if (counts <= 0) return;
        Pose q = p;
        q.Aiming = 0; q.Slung = 0; q.LeftSlide = Vector3.Zero;
        q.Pelvis += _pelvis.At(t); q.Hip = _hip.At(t); q.Chest = _chest.At(t); q.Head = _head.At(t);
        Hangs(ref q);
        _right.Shape(t, ref q); _left.Shape(t, ref q);
        q.RightOn = 0; q.Supple = 1;
        // His left steadies the rifle until the other hand has what it went for.
        q.LeftOn = 1 - Mathf.SmoothStep(0.30f, 0.48f, t);
        p = Pose.Lerp(p, q, counts);
    }

    /// <summary>On its sling: plumb from his shoulders whichever way he bends, and turning with him only half as far as his chest.</summary>
    private static void Hangs(ref Pose q)
    {
        float yaw = Mathf.Lerp(q.Hip.Y, q.Chest.Y, 0.5f), back = Mathf.Sin(Mathf.DegToRad(Mathf.Max(0, -q.Chest.X)));
        q.Hold(Rig.Turn(0, yaw, 0) * new Vector3(0.09f, -0.32f, -0.215f - 0.32f * back), yaw + 34, -56, 14);
    }

    public override void End(Soldier s) => s.ShowGrenade(null);
}

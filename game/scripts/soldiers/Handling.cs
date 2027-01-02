using System;
using Godot;

namespace Hexcom.Game.Soldiers;

/// <summary>
/// A pane broken with the butt: the rifle comes up across him, goes back a hand's breadth and is driven through the glass from the shoulder and the hips, his face
/// turned away from it. Then he draws it round the frame once and has both hands free for the sill.
/// </summary>
internal sealed class PaneBlow : Motion
{
    public const float Strikes = 0.50f, Sweeps = 0.72f, Swept = 1.04f, Over = 1.42f;
    private const float Left = 0.42f, Right = 0.30f;
    private readonly Vector3 _pane, _into;
    private readonly Action? _breaks;
    private readonly Action<Vector3>? _sweeps;
    private readonly float _sill;
    private int _cleared;
    private float _near, _waits;
    private bool _begun, _broke;

    public bool Begun => _begun;

    /// <param name="pane">Where the butt meets it, in the world; <paramref name="into"/> straight through it, away from him.</param>
    /// <param name="sill">The height of its lower edge, in the world.</param>
    public PaneBlow(Vector3 pane, Vector3 into, float sill, Action? breaks, Action<Vector3>? sweeps) => (_pane, _into, _sill, _breaks, _sweeps) = (pane, into, sill, breaks, sweeps);

    /// <summary>Along the lower edge from his right to his left, a share of it.</summary>
    private Vector3 Edge(float share) => (_pane + _into.Cross(Vector3.Up) * Mathf.Lerp(Right, -Left, share)) with { Y = _sill + 0.035f };

    public override bool AsInLife => true;

    public override void Begin(Soldier s) => s.WantsYaw = Route.Heading(_into);

    public override bool Step(Soldier s, float dt)
    {
        if (!_begun)
        {
            if ((_waits += dt) < 0.9f && (s.Walks || Mathf.Abs(Mathf.AngleDifference(s.Yaw, Route.Heading(_into))) > 0.15f)) return false;
            _begun = true;
            _near = Mathf.Clamp((_pane - s.GlobalPosition).Dot(_into) - 0.66f, -0.15f, 0.75f);
        }

        Time += dt;
        if (!_broke && Time >= Strikes) { _broke = true; _breaks?.Invoke(); s.Shy(_pane, 0.35f); }
        // A third of it at a time, as the butt comes along.
        while (_cleared < 4 && Time >= Mathf.Lerp(Sweeps, Swept, (_cleared + 0.5f) / 4)) _sweeps?.Invoke(Edge((_cleared++ + 0.5f) / 4));
        return Time >= Over;
    }

    public override void End(Soldier s)
    {
        if (!_broke) _breaks?.Invoke();
        while (_cleared < 4) _sweeps?.Invoke(Edge((_cleared++ + 0.5f) / 4));
    }

    public override void Shape(Soldier s, ref Pose p)
    {
        if (!_begun) return;
        float on = Mathf.SmoothStep(0, 0.24f, Time) * (1 - Mathf.SmoothStep(Swept + 0.02f, Over, Time));
        // Back slowly, forward in the twelfth of a second, and it gives: a little through, and out again.
        float back = Mathf.SmoothStep(0.14f, 0.38f, Time), blow = Mathf.Pow(Mathf.Clamp((Time - 0.40f) / (Strikes - 0.40f), 0, 1), 1.7f), out_ = Mathf.SmoothStep(Strikes + 0.04f, Strikes + 0.24f, Time);
        float gone = blow * (1 - 0.8f * out_), cocked = back * (1 - blow);
        // Down to the lower edge on his right, and along it to his left.
        float low = Mathf.SmoothStep(Strikes + 0.06f, Sweeps, Time), along = Mathf.SmoothStep(Sweeps - 0.03f, Swept + 0.02f, Time);
        Basis b = s.GlobalBasis.Orthonormalized();
        Vector3 fore = -b.Z, right = b.X;
        Pose q = p;
        q.Aiming = 0; q.RightOn = q.LeftOn = 1; q.Tense = 1; q.DownL = q.DownR = 0; q.LeftSlide = Vector3.Zero;
        q.Hip = new(4 + 6 * gone, -16 * cocked + 14 * gone, 0);
        q.Chest = new(3 + 12 * gone - 3 * cocked, -30 * cocked + 24 * gone + low * Mathf.Lerp(-4, 30, along), -3 * gone);
        q.Chest.X += 13 * low;
        // He looks where it goes until the last moment; then his face is down behind his left shoulder.
        float away = Mathf.SmoothStep(0.34f, 0.46f, Time) * (1 - Mathf.SmoothStep(Strikes + 0.10f, Sweeps, Time));
        q.Head = new(6 + 20 * away + 22 * low, 62 * away + low * Mathf.Lerp(-8, 14, along), -8 * away);
        float near = _near * Mathf.SmoothStep(0.05f, 0.46f, Time);
        q.Pelvis = new Vector3(0, 0.90f - 0.03f * gone - 0.05f * low, -near + 0.07f * cocked - 0.07f * gone);
        float steps = Time > 0.06f ? _near : 0;
        s.Brace = (new(-0.16f, 6, -0.20f - steps), new(0.18f, -34, 0.26f - steps), 14 + 22 * gone);

        // The butt first, straight at the glass; the muzzle up past his left shoulder.
        Vector3 butt = _pane + _into * (0.05f * gone - 0.30f * cocked - (1 - back) * 0.22f - 0.10f * (1 - blow)) - Vector3.Up * 0.04f * cocked;
        butt = butt.Lerp(Edge(along) + _into * 0.02f, low);
        Vector3 barrel = (fore * Mathf.Lerp(-0.34f, -0.66f, blow) + Vector3.Up * Mathf.Lerp(0.50f, 0.36f, blow) - right * Mathf.Lerp(0.80f, 0.64f, blow)).Normalized();
        Basis mine = b.Transposed(), chest = Rig.Turn(q.Chest).Transposed();
        Vector3 z = -(mine * barrel), x = (Vector3.Right * 0.9f + Vector3.Forward * 0.3f); x = (x - z * x.Dot(z)).Normalized();
        Basis turn = new(x, z.Cross(x), z);
        // Where his chest is this moment; what he steps this frame is not in it yet.
        Vector3 origin = s.ChestAt with { Z = s.ChestAt.Z };
        q.LeftElbow = new(-0.9f, -0.35f, -0.2f); q.RightElbow = new(0.8f, -0.45f, 0.5f);
        q.Butted = 0;
        q.Gun = chest * (s.ToLocal(butt) - turn * s.Weapon.Butt - origin);
        q.GunTurn = (chest * turn).GetRotationQuaternion();
        p = Pose.Lerp(p, q, on);
    }
}

/// <summary>
/// A hand on the leaf of a door: there before it moves, along with it as far as he reaches without going after it, and back to the rifle.
/// </summary>
internal sealed class DoorHand : Motion
{
    private const float There = 0.36f, Most = 0.42f, Back = 0.34f;
    private readonly Func<Vector3> _at;
    private readonly Vector3 _into;
    private readonly Action? _moves;
    private Vector3 _last;
    private float _near, _off, _waits;
    private bool _moved;

    /// <summary>How far the palm was from the leaf when it began to move, for checks; negative before that.</summary>
    public float Missed { get; private set; } = -1;

    /// <param name="at">Where on the leaf the hand is, in the world, and it goes with the leaf; <paramref name="into"/> straight through the door, away from him.</param>
    public DoorHand(Func<Vector3> at, Vector3 into, Action? moves) => (_at, _into, _moves) = (at, into, moves);

    public override void Begin(Soldier s)
    {
        _last = _at();
        s.WantsYaw = Route.Heading((_last - s.GlobalPosition) with { Y = 0 });
        _near = Mathf.Clamp(((_last - s.GlobalPosition) with { Y = 0 }).Length() - 0.58f, 0, 0.46f);
    }

    public override bool Step(Soldier s, float dt)
    {
        // His hand goes out as he turns to it, and is there when he is.
        float round = Mathf.Abs(Mathf.AngleDifference(s.Yaw, s.WantsYaw));
        if (Time < 0.12f ? round < 1.2f || (_waits += dt) > 0.6f : Time > There - 0.06f || round < 0.25f || (_waits += dt) > 0.6f) Time += dt;
        else Time += dt * 0.35f;
        // As it was drawn last, when he had done turning: the leaf has hardly begun to go.
        if (_moved && Missed < 0) Missed = s.At(Rig.HandL, Rig.PalmL.Origin - Rig.Rest[Rig.HandL]).DistanceTo(_last);
        if (!_moved && Time >= There)
        {
            _moved = true;
            _moves?.Invoke();
        }

        // He lets go when it has gone as far as he goes with it, and at once if he is off already.
        bool follows = _moved && !s.Walks && Time < There + Most;
        if (_moved && !follows) _off += dt * (s.Walks ? 1.8f : 1);
        if (!_moved || follows) _last = _at();
        return _off >= Back;
    }

    public override void End(Soldier s)
    {
        if (!_moved) { _moved = true; _moves?.Invoke(); }
        s.Brace = null;
    }

    private (float On, Vector3 Place, float Placed, float Open) _held;

    /// <summary>Whatever a wall has done to his chest and his rifle since, the palm is on the leaf.</summary>
    public void Keeps(ref Pose p) => (p.LeftOn, p.LeftPlace, p.LeftPlaced, p.LeftOpen) = _held;

    public override void Shape(Soldier s, ref Pose p)
    {
        float on = Mathf.SmoothStep(0.04f, There - 0.03f, Time) * (1 - Mathf.SmoothStep(0, Back, _off)), low = Mathf.SmoothStep(0, There, Time) * (1 - Mathf.SmoothStep(0, Back, _off));
        Basis mine = s.GlobalBasis.Orthonormalized().Transposed();
        Vector3 to = s.ToLocal(_last), into = mine * _into;
        float left = Mathf.RadToDeg(Mathf.Atan2(-to.X, -to.Z));
        Pose q = p;
        q.Aiming = 0; q.DownL = p.DownL; q.LeftSlide = Vector3.Zero;
        // His shoulder goes with the hand, and his eyes are on it until it moves.
        float turn = Mathf.Clamp(left, -60, 60);
        q.Hip += new Vector3(2 + 8 * _near, turn * 0.25f - 8 * _near, 0); q.Chest += new Vector3(5 + 22 * _near, turn * 0.5f - 14 - 18 * _near, 0);
        q.Head = new(Mathf.Lerp(18, 2, Mathf.SmoothStep(There - 0.05f, There + 0.2f, Time)), turn * 0.8f, 0);
        q.Hold(new(0.20f, -0.44f, -0.12f), 22, -54, 0);
        q.Pelvis += new Vector3(to.X, 0, to.Z).Normalized() * (_near * 0.62f) + Vector3.Down * (0.10f * _near);
        if (_near > 0.10f && p.DownR < 0.5f && p.DownL < 0.5f && !s.Walks) s.Brace = low > 0.05f && _off <= 0 ? (p.FootL + new Vector3(0, 0, -_near), p.FootR, p.HeelR + 50 * _near) : null;
        Basis chest = Rig.Turn(Pose.Lerp(p, q, low).Chest).Transposed();
        // The palm on the leaf, and the fingers along it the way his arm comes, a little up: no wrist goes further round than that.
        Vector3 palm = into * 0.95f, arm = (to - s.ToLocal(s.At(Rig.UpperArmL, Vector3.Zero))).Normalized(), fingers = Vector3.Up * 0.6f + arm * 0.9f;
        fingers -= into * (Mathf.Max(0, fingers.Dot(into)) * 0.55f);
        q.Left(chest * (to - into * 0.035f - s.ChestAt), chest * fingers, chest * palm);
        q.LeftElbow = chest * new Vector3(-0.7f, -0.8f, 0.1f); q.LeftOpen = 0.55f; q.Supple = 0.35f;
        Pose free = q; (free.LeftOn, free.LeftHand, free.LeftTurn, free.LeftElbow, free.LeftOpen) = (p.LeftOn, p.LeftHand, p.LeftTurn, p.LeftElbow, p.LeftOpen);
        p = Pose.Lerp(Pose.Lerp(p, free, low), Pose.Lerp(p, q, low), on);
        (p.LeftPlace, p.LeftPlaced) = (to - into * 0.035f, on);
        _held = (p.LeftOn, p.LeftPlace, on, p.LeftOpen);
    }
}

/// <summary>
/// The core out of its stand: he looks at how it sits, takes it low with both hands, and it comes only when his back does; against his belly, his weight behind it, round
/// under his right arm and onto his back, and he shrugs the straps into place.
/// </summary>
internal sealed class CoreLift : Motion
{
    public const float Grips = 0.55f, Free = 1.00f, Hugs = 1.38f, Round = 1.95f, On = 2.25f, Over = 2.95f;
    private readonly Vector3 _core;
    private readonly Action? _off;
    private bool _begun, _came, _sits;

    public bool Begun => _begun;
    private float _waits, _near, _high;

    /// <param name="core">The middle of it in its stand, in the world.</param>
    public CoreLift(Vector3 core, Action? off) => (_core, _off) = (core, off);

    public override bool AsInLife => true;

    public override void Begin(Soldier s) => s.WantsYaw = s.YawTo(_core);

    public override bool Step(Soldier s, float dt)
    {
        if (!_begun)
        {
            if ((_waits += dt) < 1.2f && (s.Walks || Mathf.Abs(Mathf.AngleDifference(s.Yaw, s.YawTo(_core))) > 0.12f)) return false;
            _begun = true;
            _near = Mathf.Clamp(Soldier.Flat(_core - s.GlobalPosition) - 0.50f, 0, 0.60f);
            _high = _core.Y - s.GlobalPosition.Y;
        }

        Time += dt;
        if (!_came && Time >= Grips + 0.06f) { _came = true; s.HoldCore(true); _off?.Invoke(); }
        if (!_sits && Time >= On) { _sits = true; s.HoldCore(false); s.SetCarrying(true); s.Say(SoldierCue.Used); }
        return Time >= Over;
    }

    /// <summary>For the tests: how far his palms are from its sides while he has it.</summary>
    public string Off(Soldier s) => !_came || _sits ? "" : $"{Time:0.00} s, left {s.Palm(0).DistanceTo(_left) * 100:0} cm, right {s.Palm(1).DistanceTo(_right) * 100:0} cm";

    private Vector3 _left, _right;

    /// <summary>Where his hands have it now that it is settled how he stands.</summary>
    public void Places(Soldier s) { if (_came && !_sits) s.PutCore(At(s), Turns(s)); }

    public override void End(Soldier s)
    {
        if (!_came) _off?.Invoke();
        s.HoldCore(false);
        s.SetCarrying(true);
    }

    private static float Ease(float a, float b, float t) => Mathf.SmoothStep(a, b, t);

    /// <summary>Where the middle of it is, in the world.</summary>
    private Vector3 At(Soldier s)
    {
        Vector3 free = _core + Vector3.Up * 0.26f;
        Vector3 hugged = s.ChestPoint(new(0.02f, -0.36f, -0.335f)), round = s.ChestPoint(new(0.31f, -0.33f, -0.09f)), behind = s.ChestPoint(new(0.25f, -0.22f, 0.31f)), seat = s.ChestPoint(Seat);
        Vector3 at = _core.Lerp(free, Ease(Grips + 0.05f, Free, Time)).Lerp(hugged, Ease(Free - 0.10f, Hugs, Time));
        at = at.Lerp(round, Ease(Hugs + 0.08f, Round - 0.18f, Time));
        at = at.Lerp(behind, Ease(Round - 0.28f, Round + 0.10f, Time));
        return at.Lerp(seat, Ease(Round, On, Time));
    }

    /// <summary>In the chest's frame, where it sits on his back.</summary>
    internal static readonly Vector3 Seat = new(0, -0.24f, 0.275f);

    private Basis Turns(Soldier s)
    {
        Basis stands = new(Vector3.Up, s.Yaw), on = s.ChestTurn;
        float leans = Ease(Free, Hugs, Time), tips = Ease(Hugs, Round - 0.1f, Time) * (1 - Ease(Round - 0.05f, On, Time));
        Quaternion q = stands.GetRotationQuaternion().Slerp(on.GetRotationQuaternion(), leans);
        return new Basis(q) * Rig.Turn(0, 0, -24 * tips);
    }

    public override void Shape(Soldier s, ref Pose p)
    {
        if (!_begun) return;
        float on = Ease(0, 0.30f, Time) * (1 - Ease(Over - 0.45f, Over, Time));
        float bends = Ease(0.05f, Grips, Time) * (1 - Ease(Grips + 0.12f, Free + 0.12f, Time)), heaves = Ease(Grips, Free, Time) * (1 - Ease(Free, Hugs, Time));
        float hugs = Ease(Free - 0.1f, Hugs, Time) * (1 - Ease(Round, On + 0.1f, Time)), swings = Ease(Hugs, Round, Time) * (1 - Ease(Round, On + 0.15f, Time));
        float wears = Ease(Round + 0.05f, On + 0.05f, Time), hitch = Mathf.Sin(Mathf.Clamp((Time - On) / 0.34f, 0, 1) * Mathf.Pi);
        float deep = Mathf.Clamp(1.30f - _high, 0, 0.6f);
        Pose q = p;
        q.Aiming = 0; q.RightOn = q.LeftOn = 0; q.DownL = q.DownR = 0; q.Tense = 0.35f + 0.65f * heaves;
        // On its sling, pushed round to his left where it is not in the way.
        q.Hold(new(-0.10f, -0.50f, -0.16f), 30, -74, 0);
        q.Hip = new(22 * bends + 8 * heaves - 6 * hugs + 9 * wears, -8 * swings, 3 * swings);
        q.Chest = new(44 * bends + 10 * heaves - 11 * hugs + 17 * wears - 5 * hitch, -22 * swings, 7 * swings);
        q.Head = new(34 * bends + 16 * heaves + 8 * hugs + 4 * wears, -30 * swings, 0);
        float back = 0.14f * Ease(Free, Hugs + 0.1f, Time);
        q.Pelvis = new Vector3(-0.05f * swings, 0.90f - (0.05f + 0.30f * deep) * bends - 0.07f * heaves - 0.035f * wears + 0.045f * hitch - 0.05f * swings, -_near * Ease(0.03f, 0.40f, Time) * (1 - 0.6f * Ease(Free, Hugs, Time)) + 0.10f * bends + back);
        float steps = (Time > 0.05f ? _near : 0) * (Time > Free + 0.06f ? 0.4f : 1), step2 = Time > Free + 0.06f ? 0.12f : 0;
        s.Brace = (new(-0.19f, 10, -0.16f - steps + step2), new(0.20f, -18, 0.10f - steps + 1.6f * step2), 6 + 8 * bends);

        // His palms on either side of it, low; once it is behind him they take the straps in front of his shoulders.
        Basis b = s.GlobalBasis.Orthonormalized();
        Vector3 at = Time < Grips + 0.06f ? _core : At(s);
        Basis turned = Time < Grips + 0.06f ? new Basis(Vector3.Up, s.Yaw) : Turns(s);
        float opens = 1 - Ease(0.25f, Grips, Time), wide = Width + 0.10f * opens;
        Vector3 left = at + turned * new Vector3(-wide, -0.05f, 0.02f), right = at + turned * new Vector3(wide - 0.03f * swings, -0.05f - 0.05f * swings, 0.02f - 0.07f * swings);
        Vector3 strapL = s.ChestPoint(new(-0.135f, -0.17f, -0.185f)), strapR = s.ChestPoint(new(0.135f, -0.17f, -0.185f));
        float letsL = Ease(Hugs + 0.14f, Hugs + 0.42f, Time), letsR = Ease(Round + 0.02f, On + 0.08f, Time);
        // Under it his right hand goes round with it, and over his belly the left one comes back.
        Vector3 pushes = s.ChestPoint(new(0.10f, -0.30f, -0.28f));
        left = left.Lerp(pushes, Mathf.Sin(Mathf.Clamp(letsL, 0, 1) * Mathf.Pi) * 0.5f).Lerp(strapL, letsL);
        Vector3 past = s.ChestPoint(new(0.37f, -0.28f, -0.08f));
        right = right.Lerp(past, Mathf.Sin(letsR * Mathf.Pi) * 0.6f).Lerp(strapR, letsR);
        (_left, _right) = (left, right);
        Vector3 upL = (b * new Vector3(0.05f, 0.35f, -0.95f)).Normalized(), upR = (b * new Vector3(-0.05f, 0.35f, -0.95f)).Normalized();
        s.Reaches(ref q, 0, left, upL.Lerp(b * new Vector3(0.45f, 0.88f, -0.1f), letsL).Normalized(), (turned.X).Lerp(b * new Vector3(0.1f, -0.1f, 1), letsL).Normalized());
        s.Reaches(ref q, 1, right, upR.Lerp(b * new Vector3(-0.45f, 0.88f, -0.1f), letsR).Normalized(), (-turned.X).Lerp(b * new Vector3(-0.1f, -0.1f, 1), letsR).Normalized());
        q.LeftElbow = new(-0.9f, -0.7f, 0.2f); q.RightElbow = new(0.9f - 0.5f * swings, -0.7f - 0.3f * swings, 0.2f + 0.5f * swings);
        q.LeftOpen = Mathf.Lerp(0.8f, 0.15f, letsL); q.RightOpen = Mathf.Lerp(0.8f, 0.15f, letsR);
        p = Pose.Lerp(p, q, on);
    }

    /// <summary>From its middle to a palm on its side.</summary>
    internal const float Width = 0.125f;
}

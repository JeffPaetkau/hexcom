using System;
using Godot;

namespace Hexcom.Game.Soldiers;

/// <summary>Where a boot is, in the soldier's space: the sole under the ball of the foot, its turn and its tilt.</summary>
public struct FootState
{
    public Vector3 Ball;
    /// <summary>Degrees to his left.</summary>
    public float Yaw;
    /// <summary>Degrees: above zero the heel is up and he stands on the ball; below, the toes are up and he stands on the heel.</summary>
    public float Pitch;
    /// <summary>1: the toes stay level while the heel is up; 0: they go with the boot.</summary>
    public float Flat;
    /// <summary>How the ground under it leans, in his own space; left out it is level.</summary>
    public Quaternion? Leans;
}

/// <summary>Turns a <see cref="Pose"/> and two boots into bone turns: hands reach the weapon and soles stay where they were put.</summary>
public sealed class PoseSolver
{
    /// <summary>Taking aim he has it higher, in the hollow inside the shoulder: about there, and exactly there for what he has on by <see cref="Fit"/>.</summary>
    public Vector3 ButtAt { get; private set; } = Hollow;
    public static readonly Vector3 Hollow = new(0.104f, 0.060f, -0.110f), Lower = new(0.100f, -0.030f, -0.130f), Lowest = new(0.090f, -0.080f, -0.130f);
    private Vector3[]? _pockets;

    public void Fits(Vector3[] pockets) => _pockets = pockets;

    private Vector3 Ready(Vector3 barrel) => _pockets == null ? ButtAt :
        _pockets[5].Lerp(_pockets[6], Mathf.Clamp((Mathf.RadToDeg(Mathf.Asin(Mathf.Clamp(barrel.Y, -1, 1))) - Fit.ReadyUp) / (Fit.WaryUp - Fit.ReadyUp), 0, 1));

    internal void Shift(Vector3 by) => ButtAt += by;

    private Vector3 Pocketed(Vector3 aim, float tilt)
    {
        if (_pockets == null) return ButtAt;
        float up = Mathf.RadToDeg(Mathf.Asin(Mathf.Clamp(aim.Y, -1, 1)));
        float[] at = Fit.Pitches;
        Vector3 there = up < at[1] ? _pockets[0].Lerp(_pockets[1], Mathf.Clamp((up - at[0]) / (at[1] - at[0]), 0, 1)) : _pockets[1].Lerp(_pockets[2], Mathf.Clamp((up - at[1]) / (at[2] - at[1]), 0, 1));
        return there + (_pockets[tilt > 0 ? 3 : 4] - _pockets[1]) * Mathf.Clamp((Mathf.Abs(tilt) - 1) / Fit.Tilt, 0, 1);
    }

    /// <summary>His right eye, from the joint of the head.</summary>
    public static readonly Vector3 Eye = new(0.033f, 0.0477f, -0.0978f);

    /// <summary>How near the sight his eye may be, and how far from it.</summary>
    private const float Nearest = 0.045f, Furthest = 0.150f;

    /// <summary>Degrees: his head over on the stock, and the right shoulder up behind the butt.</summary>
    private const float Over = 14, Shrug = 17, Bowed = 10;

    private static readonly Vector3 SlungAt = new(-0.04f, -0.22f, 0);

    /// <summary>How far behind his shoulders the weapon hangs on his back: past whatever pack he has on.</summary>
    public float Behind { get; set; } = 0.27f;

    public readonly Basis[] Turns = new Basis[Rig.Count];
    public readonly Vector3[] Joints = new Vector3[Rig.Count];

    /// <summary>The weapon, in the soldier's space.</summary>
    /// <summary>For checks: how far his hips had to come down because a leg does not reach.</summary>
    public float Pulled { get; private set; }

    public Transform3D Gun { get; private set; } = Transform3D.Identity;

    /// <summary>How open each hand is: 0 round a grip, 1 flat.</summary>
    /// <summary>How far the forefinger is on the trigger.</summary>
    public float Press { get; set; }
    public float OpenL { get; private set; }
    public float OpenR { get; private set; }

    /// <summary>The chest's frame, origin between the shoulders.</summary>
    public Transform3D ChestFrame { get; private set; } = Transform3D.Identity;

    public Transform3D PalmOf(bool right)
    {
        int bone = right ? Rig.HandR : Rig.HandL;
        Transform3D rest = right ? Rig.PalmR : Rig.PalmL;
        return new Transform3D(Turns[bone] * rest.Basis, Joints[bone] + Turns[bone] * (rest.Origin - Rig.Rest[bone]));
    }

    /// <param name="aim">Unit direction the barrel must point when aiming, in the soldier's space.</param>
    public void Solve(in Pose p, in FootState left, in FootState right, WeaponSpec weapon, Vector3 aim, Vector3 kick)
    {
        Basis hip = Rig.Turn(p.Hip), chest = Rig.Turn(p.Chest);
        Quaternion hipQ = hip.GetRotationQuaternion(), chestQ = chest.GetRotationQuaternion();
        WholeBody? body = p.Real > 0 ? p.Body : null;
        float real = p.Real;
        if (body != null)
        {
            hipQ = hipQ.Slerp(body.Hip, real); chestQ = chestQ.Slerp(body.Chest, real);
            hip = new Basis(hipQ); chest = new Basis(chestQ);
        }

        FootState l = left, r = right;
        Transform3D ankleL = Ankle(l), ankleR = Ankle(r);
        if (p.Loose > 0)
        {
            Basis pointL = hip * Rig.Turn(p.PointL, p.FootL.Y, 0), pointR = hip * Rig.Turn(p.PointR, p.FootR.Y, 0);
            ankleL = ankleL.InterpolateWith(new Transform3D(pointL, p.LooseL), p.Loose);
            ankleR = ankleR.InterpolateWith(new Transform3D(pointR, p.LooseR), p.Loose);
        }

        if (body != null)
        {
            ankleL = ankleL.InterpolateWith(new Transform3D(Sole(body, 0), body.Ankle[0]), real);
            ankleR = ankleR.InterpolateWith(new Transform3D(Sole(body, 1), body.Ankle[1]), real);
        }

        // The hips come down until both boots can be reached; a leg is never stretched.
        Vector3 pelvis = body != null ? p.Pelvis.Lerp(body.Pelvis, real) : p.Pelvis;
        float downL = 0, downR = 0;
        if (body == null && p.Loose <= 0) { Vector3 own = pelvis; downL = Kneels(ref pelvis, hip, ankleL, l, false, Lets(0, p.DownL)); downR = Kneels(ref pelvis, hip, ankleR, r, true, Lets(1, p.DownR)); _gives = _gave.MoveToward(pelvis - own, 0.03f * _swing); pelvis = own + _gives; }
        else { _gives = Vector3.Zero; _lets[0] = _lets[1] = 0; }
        float meant = pelvis.Y;
        if (body == null || real < 0.5f)
        pelvis.Y = Mathf.Min(pelvis.Y, Mathf.Min(Reachable(pelvis, hip, ankleL.Origin, false), Reachable(pelvis, hip, ankleR.Origin, true)));

        // A boot too far off for that comes off its ball instead: down to where it could be reached he would sit on the ground.
        if (body == null) pelvis.Y = Mathf.Max(pelvis.Y, meant - 0.17f);
        Pulled = meant - pelvis.Y;
        Joints[Rig.Pelvis] = pelvis; Turns[Rig.Pelvis] = hip;
        Turns[Rig.Spine] = new Basis(hipQ.Slerp(chestQ, 0.45f));
        Turns[Rig.Chest] = chest;
        Place(Rig.Spine); Place(Rig.Chest); Place(Rig.Neck);
        _sunk = new Vector3(0, -0.028f, -0.016f) * p.Tense; Joints[Rig.Neck] += chest * _sunk;

        Vector3 look = p.Head;
        look.Y = p.Chest.Y + Mathf.Clamp(look.Y - p.Chest.Y, -78, 78);
        look.X = p.Chest.X + Mathf.Clamp(look.X - p.Chest.X, -55, 45);
        Quaternion headQ = Rig.Turn(look).GetRotationQuaternion();
        if (body != null) headQ = headQ.Slerp(body.Head, real);
        Quaternion neckQ = chestQ.Slerp(headQ, 0.45f);
        // Four turns in a row are that little off being one that Slerp refuses to go on from it.
        if (p.Tense > 0) neckQ = (chestQ * Rig.Turn(13 * p.Tense, 0, 0).GetRotationQuaternion() * chestQ.Inverse() * neckQ).Normalized();

        Vector3 shoulders = Joints[Rig.Chest] + chest * (Rig.Shoulders - Rig.Rest[Rig.Chest]);
        ChestFrame = new Transform3D(chest, shoulders);
        Transform3D aimed = Transform3D.Identity;
        if (p.Aiming > 0)
        {
            Quaternion down, onto;
            ButtAt = Pocketed(aim, p.Chest.Z);
            (aimed, onto, down) = Aimed(chest, shoulders, weapon, aim);
            headQ = headQ.Slerp(down, p.Aiming); neckQ = neckQ.Slerp(onto, p.Aiming);
        }

        _shrug = Mathf.Max(Mathf.Max(p.Aiming, 0.4f * p.Butted) * Shrug, Hunch * p.Tense); _hunch = Hunch * p.Tense * (1 + 0.25f * p.Aiming);
        Turns[Rig.Neck] = new Basis(neckQ);
        Turns[Rig.Head] = new Basis(headQ);
        Place(Rig.Head);

        var gun = new Transform3D(chest * new Basis(p.GunTurn), shoulders + chest * p.Gun);
        if (p.Butted > 0) gun.Origin += chest * (Ready(-gun.Basis.Z) - Hollow) * p.Butted;
        if (p.Aiming > 0)
            gun = gun.InterpolateWith(aimed, p.Aiming);

        if (p.Slung > 0)
        {
            var back = new Transform3D(chest * new Basis(new Vector3(0.12f, 0.35f, 0.93f).Normalized(), Mathf.DegToRad(118)) , shoulders + chest * (SlungAt + new Vector3(0, 0, Behind)));
            back.Basis = chest * Rig.Turn(0, 90, 0) * Rig.Turn(62, 0, 0);
            gun = gun.InterpolateWith(back, p.Slung);
        }

        if (_handles > 0) gun = Tamed(gun, new Transform3D(chest, shoulders), p);
        if (kick != Vector3.Zero)
        {
            // x back along the barrel, y muzzle up, z muzzle to the right
            gun.Origin += gun.Basis.Z * kick.X;
            gun.Basis *= new Basis(Vector3.Right, Mathf.DegToRad(kick.Y)) * new Basis(Vector3.Up, -Mathf.DegToRad(kick.Z));
        }

        Gun = gun.Orthonormalized();

        OverIt(weapon, p.Slung);
        Transform3D gripR = Gun * weapon.GripRight;
        Transform3D gripL = Gun * weapon.GripLeft.Translated(p.LeftSlide);
        var freeR = new Transform3D(chest * new Basis(p.RightTurn), shoulders + chest * p.RightHand);
        var freeL = new Transform3D(chest * new Basis(p.LeftTurn), shoulders + chest * p.LeftHand);
        if (p.LeftPlaced > 0) freeL.Origin = freeL.Origin.Lerp(p.LeftPlace, p.LeftPlaced);
        (OpenL, OpenR) = (p.LeftOpen, p.RightOpen);
        Vector3 poleR = chest * p.RightElbow, poleL = chest * p.LeftElbow, kneeL = p.KneeL, kneeR = p.KneeR;
        if (body != null)
        {
            freeL = freeL.InterpolateWith(Hand(body, 0, shoulders), real * body.Arm[0]); freeR = freeR.InterpolateWith(Hand(body, 1, shoulders), real * body.Arm[1]);
            poleL = poleL.Lerp(body.Elbow[0] - shoulders + chest.X * (0.2114f * body.Exact), real * body.Arm[0]); poleR = poleR.Lerp(body.Elbow[1] - shoulders - chest.X * (0.2114f * body.Exact), real * body.Arm[1]);
            kneeL = kneeL.Lerp((body.Knee[0] - (body.Pelvis - hip.X * (0.1125f * body.Exact)).Lerp(body.Ankle[0], 0.5f)) * 3, real); kneeR = kneeR.Lerp((body.Knee[1] - (body.Pelvis + hip.X * (0.1125f * body.Exact)).Lerp(body.Ankle[1], 0.5f)) * 3, real);
        }

        _exact = body != null ? real * body.Exact : 0; _supple = p.Supple;
        Arm(true, Lifted(Between(1, freeR, gripR, Ease(p.RightOn)), p.RightOn), poleR, p.RightOpen, p.RightOn);
        Arm(false, Lifted(Between(0, freeL, gripL, Ease(p.LeftOn)), p.LeftOn), poleL, p.LeftOpen, p.LeftOn);

        float loose = Mathf.Max(p.Loose, body != null ? real : 0);
        if (downL > 0) kneeL = Onto(kneeL, ankleL, l, false, downL);
        if (downR > 0) kneeR = Onto(kneeR, ankleR, r, true, downR);
        Leg(false, ankleL, kneeL, l, loose);
        Leg(true, ankleR, kneeR, r, loose);
    }

    /// <summary>How much higher something of him has to be at a place in his own space, for what stands there.</summary>
    public Func<Vector3, float, float>? Lifts;

    private float _gunUp, _gunWasUp;

    /// <summary>On its way from his back or his knees to his hands the weapon goes over a table and not through it, and the hands on it with it.</summary>
    private void OverIt(WeaponSpec weapon, float slung)
    {
        float up = 0;
        if (Lifts != null && slung < 0.5f)
            for (int i = 0; i <= 6; i++) up = Mathf.Max(up, Lifts(Gun * (weapon.Butt with { Y = weapon.Muzzle.Y }).Lerp(weapon.Muzzle, i / 6f) - Vector3.Up * 0.025f, 9));
        up = Mathf.Min(up, 0.26f);
        _gunUp = _swing >= 10 ? up : Mathf.MoveToward(_gunWasUp, up, _handles * (up > _gunWasUp ? 6f : 0.9f));
        if (_gunUp > 0) Gun = Gun with { Origin = Gun.Origin + Vector3.Up * _gunUp };
    }

    /// <summary>A hand that holds nothing stays above whatever he reaches over: its heel, its palm and the tips of its fingers.</summary>
    private Transform3D Lifted(Transform3D palm, float on)
    {
        if (Lifts == null || on >= 1) return palm;
        float up = 0;
        for (int i = -1; i <= 1; i++) up = Mathf.Max(up, Lifts(palm.Origin + palm.Basis.X * (0.085f * i) - Vector3.Up * (i < 1 ? 0.032f : 0.014f), 2.5f));
        palm.Origin.Y += up * (1 - Ease(on));
        return palm;
    }

    /// <summary>The joint of a knee that is on the ground, pad and trousers and all.</summary>
    private const float KneeHigh = 0.064f;

    /// <summary>Where his knee is on the ground with the boot behind it standing so: a shin's length before the ankle, the way the boot points.</summary>
    internal static Vector3 Knee(in FootState foot) => Knee(Ankle(foot).Origin, foot);

    private static Vector3 Knee(Vector3 ankle, in FootState foot)
    {
        Quaternion lies = foot.Leans ?? Quaternion.Identity;
        Vector3 up = lies * Vector3.Up, fore = lies * (Rig.Turn(0, foot.Yaw, 0) * Vector3.Forward);
        float drop = (ankle - foot.Ball).Dot(up) - KneeHigh;
        return ankle - up * drop + fore * Mathf.Sqrt(Mathf.Max(0, ShinLength * ShinLength - drop * drop));
    }

    /// <summary>His hips stay a thigh's length from a knee that is on the ground, by the shortest way there. What lifts them far off that lifts the knee as well. Says how much of it stays down.</summary>
    private static float Kneels(ref Vector3 pelvis, Basis hip, Transform3D ankle, in FootState foot, bool right, float down)
    {
        if (down <= 0.01f) return 0;
        Vector3 off = pelvis + hip * Rig.Offset(right ? Rig.ThighR : Rig.ThighL) - Knee(ankle.Origin, foot);
        float far = off.Length(), over = far - ThighLength;
        down = Ease(down) * (1 - Mathf.SmoothStep(0.035f, 0.11f, over > 0 ? over : -0.5f * over)) * Mathf.SmoothStep(0.10f, 0.20f, off.Y);
        pelvis -= off / far * (over * down);
        return down;
    }

    private Vector3 Onto(Vector3 pole, Transform3D ankle, in FootState foot, bool right, float down)
    {
        Vector3 socket = Joints[Rig.Pelvis] + Turns[Rig.Pelvis] * Rig.Offset(right ? Rig.ThighR : Rig.ThighL);
        return pole.Normalized().Lerp((Knee(ankle.Origin, foot) - socket.Lerp(ankle.Origin, 0.5f)).Normalized(), down);
    }

    /// <summary>How fast a knee or an elbow may swing round the line from hip to ankle or shoulder to wrist, radians a second. Without this it is on the other side from one frame to the next when that line passes the way it points.</summary>
    private const float FastestSwing = 11;

    private readonly Vector3[] _bend = new Vector3[4], _bent = new Vector3[4], _line = new Vector3[4], _lined = new Vector3[4];
    private readonly float[] _twist = new float[2], _twisted = new float[2];
    private float _swing = 10, _exact;
    private readonly Quaternion?[] _palm = new Quaternion?[2], _palmed = new Quaternion?[2];

    /// <summary>Before the frame is solved: the seconds since the last.</summary>
    /// <param name="handles">The same for what he does with his hands, which goes as fast as the play.</param>
    public void Pace(float seconds, float handles = 0) { _swing = _free ? 10 : seconds * FastestSwing; _handles = handles; _free = false; }

    private bool _free;
    /// <summary>How far a knee on the ground holds his hips from where they would be.</summary>
    private Vector3 _gives, _gave;
    private readonly float[] _lets = new float[2], _letting = new float[2];

    /// <summary>Nobody drops on to a knee: a third of a second at least.</summary>
    private float Lets(int side, float down) => _lets[side] = Mathf.MoveToward(_letting[side], down, 0.28f * _swing);

    private (Transform3D At, float Goes, float Turns)? _held, _holds;
    private float _handles;

    /// <summary>
    /// His weapon has a weight: where it is goes on from where it was, and how fast it goes from how fast it went. Two ways of holding it that lie half a turn
    /// apart let it swing round in one frame.
    /// </summary>
    private Transform3D Tamed(Transform3D gun, Transform3D chest, in Pose p)
    {
        Transform3D to = chest.AffineInverse() * gun;
        if (p.Real > 0 || p.Slung > 0.01f || p.RightOn + p.LeftOn < 0.5f) { _holds = null; return gun; }
        if (_held is not { } was || _handles < 1e-4f) { _holds = (to, 9, 99); return gun; }
        Quaternion a = was.At.Basis.Orthonormalized().GetRotationQuaternion(), b = to.Basis.Orthonormalized().GetRotationQuaternion();
        float far = was.At.Origin.DistanceTo(to.Origin), turn = a.AngleTo(b), dt = _handles;
        float goes = Mathf.Min(far / dt, Mathf.Min(was.Goes + 45 * dt, 3.5f)), turns = Mathf.Min(turn / dt, Mathf.Min(was.Turns + 170 * dt, 12));
        if (goes * dt < far || turns * dt < turn)
            to = new Transform3D(new Basis(turn < 1e-4f ? b : a.Slerp(b, Mathf.Min(1, turns * dt / turn)).Normalized()), was.At.Origin.MoveToward(to.Origin, goes * dt));
        _holds = (to, goes, turns);
        return chest * to;
    }

    /// <summary>The frame stands as it has been solved: the next goes on from it.</summary>
    public void Settle()
    {
        _held = _holds; _gave = _gives; _gunWasUp = _gunUp; (_letting[0], _letting[1]) = (_lets[0], _lets[1]);
        for (int i = 0; i < 4; i++) (_bent[i], _lined[i]) = (_bend[i], _line[i]);
        for (int i = 0; i < 2; i++) { _palmed[i] = _palm[i]; _fisted[i] = _fist[i]; _twisted[i] = _twist[i]; _turned[i] = _turning[i]; }
    }

    /// <summary>He is somewhere else or somebody else: nothing to go on from.</summary>
    public void Forget() { _held = null; _fisted[0] = _fisted[1] = null; _palmed[0] = _palmed[1] = null; System.Array.Clear(_bent); System.Array.Clear(_turned); _free = true; }

    private readonly (Quaternion Free, Quaternion Grip, bool On)[] _turning = new (Quaternion, Quaternion, bool)[2], _turned = new (Quaternion, Quaternion, bool)[2];

    /// <summary>A hand on its way to the weapon or from it. When the two lie half a turn apart either way round is as short: it keeps to the one it has begun.</summary>
    private Transform3D Between(int side, Transform3D free, Transform3D grip, float on)
    {
        if (on <= 0 || on >= 1) { _turning[side] = default; return on <= 0 ? free : grip; }
        Quaternion a = free.Basis.Orthonormalized().GetRotationQuaternion(), b = grip.Basis.Orthonormalized().GetRotationQuaternion();
        (Quaternion lastA, Quaternion lastB, bool going) = _turned[side];
        if (going ? a.Dot(lastA) < 0 : a.Dot(b) < 0) a = -a;
        if (going && b.Dot(lastB) < 0) b = -b;
        _turning[side] = (a, b, true);
        return new Transform3D(new Basis(a.Slerpni(b, on).Normalized()), free.Origin.Lerp(grip.Origin, on));
    }

    private float _shrug, _hunch;
    /// <summary>His shoulders up towards his ears when it is serious, degrees; and how far his neck has gone down between them.</summary>
    private const float Hunch = 12;
    private Vector3 _sunk, _sank;

    /// <summary>He no longer moves himself: the bones are set from outside, and this is his weapon and how open his hands are.</summary>
    internal void Fall(Transform3D gun, float open)
    {
        Gun = gun; OpenL = Mathf.Max(OpenL, open); OpenR = Mathf.Max(OpenR, open); Press = 0;
        ChestFrame = new Transform3D(Turns[Rig.Chest], Joints[Rig.Chest] + Turns[Rig.Chest] * (Rig.Shoulders - Rig.Rest[Rig.Chest]));
    }

    /// <summary>
    /// Butt in the shoulder, cheek on the stock, eye behind the sights. The butt says where the weapon is; his head looks along it, a little over to it, and
    /// his neck goes the one way that brings his eye on to the line through ring and post. If it is too short for that the weapon comes the rest of the way.
    /// </summary>
    private (Transform3D Gun, Quaternion Neck, Quaternion Head) Aimed(Basis chest, Vector3 shoulders, WeaponSpec weapon, Vector3 aim)
    {
        Basis barrel = LookAlong(aim), head = barrel * Rig.Turn(Bowed, 0, Over);
        var gun = new Transform3D(barrel, shoulders + chest * ButtAt - barrel * weapon.Butt);
        Vector3 ring = gun * weapon.RearSight, back = (ring - gun * weapon.FrontSight).Normalized();
        Vector3 bone = Rig.Rest[Rig.Head] - Rig.Rest[Rig.Neck], from = Joints[Rig.Neck] + head * Eye;
        // The eye is a neck's length from `from`: where along the line of sight is that?
        float middle = (from - ring).Dot(back), length = bone.Length(), off = (ring + back * middle - from).Length();
        float half = off < length ? Mathf.Sqrt(length * length - off * off) : 0;
        float near = middle - half, far = middle + half;
        float at = Mathf.Clamp(Mathf.Abs(near - weapon.Relief) < Mathf.Abs(far - weapon.Relief) ? near : far, Nearest, Furthest);
        Vector3 way = (ring + back * at - from).Normalized();
        Basis usual = new(chest.GetRotationQuaternion().Slerp(head.GetRotationQuaternion(), 0.45f)), neck = Between(usual * bone, way) * usual;
        Vector3 eye = from + neck * bone, line = ring + back * (eye - ring).Dot(back);
        gun.Origin += eye - line;
        Short = (eye - line).Length();
        return (gun, neck.GetRotationQuaternion(), head.GetRotationQuaternion());
    }

    /// <summary>For checks: how far the weapon had to leave the shoulder for the eye.</summary>
    public float Short { get; private set; }

    private Vector3 Swung(int limb, Vector3 along, Vector3 bend)
    {
        Vector3 last = _bent[limb];
        // It goes with the limb first: only looked at from where that points now, a hand brought in past the shoulder threw the elbow over.
        if (last != Vector3.Zero && _lined[limb] != Vector3.Zero) last = Between(_lined[limb], along) * last;
        _line[limb] = along;
        last -= along * last.Dot(along);
        if (last.LengthSquared() > 1e-4f)
        {
            last = last.Normalized();
            float angle = Mathf.Atan2(along.Dot(last.Cross(bend)), last.Dot(bend));
            if (Mathf.Abs(angle) > _swing) bend = last.Rotated(along, Mathf.Sign(angle) * _swing);
        }

        return _bend[limb] = bend;
    }

    public void Write(Skeleton3D skeleton)
    {
        skeleton.SetBonePosePosition(0, Joints[0]);
        if (_written != skeleton || !_sunk.IsEqualApprox(_sank)) skeleton.SetBonePosePosition(Rig.Neck, Rig.Offset(Rig.Neck) + (_sank = _sunk));
        for (int i = 0; i < Rig.Count; i++)
        {
            int parent = Rig.Parents[i];
            Basis local = parent < 0 ? Turns[i] : Turns[parent].Transposed() * Turns[i];
            Quaternion turn = local.Orthonormalized().GetRotationQuaternion();
            if (_written == skeleton && Same(turn, _wrote[i])) continue;
            skeleton.SetBonePoseRotation(i, _wrote[i] = turn);
        }

        _written = skeleton;
    }

    // What the skeleton has already: telling the engine again costs more than working it out.
    private readonly Quaternion[] _wrote = new Quaternion[Rig.Count];
    private Skeleton3D? _written;

    /// <summary>Less than a hundredth of a degree apart.</summary>
    internal static bool Same(Quaternion a, Quaternion b) => Mathf.Abs(a.X - b.X) < 5e-5f && Mathf.Abs(a.Y - b.Y) < 5e-5f && Mathf.Abs(a.Z - b.Z) < 5e-5f && Mathf.Abs(a.W - b.W) < 5e-5f;

    /// <summary>A boot along the line from the ankle to the toes, the sole away from the knee.</summary>
    private static Basis Sole(WholeBody body, int side)
    {
        Vector3 fore = (body.Toe[side] - body.Ankle[side]).Normalized(), up = (body.Knee[side] - body.Ankle[side]).Normalized();
        Vector3 x = fore.Cross(up);
        if (x.LengthSquared() < 1e-4f) return new Basis(body.Hip);
        x = x.Normalized();
        // The foot joint looks a little downward to the toes when the sole is level.
        return new Basis(x, x.Cross(fore).Normalized(), -fore).Orthonormalized() * Rig.Turn(-18, 0, 0);
    }

    /// <summary>A hand hanging on at the end of its forearm.</summary>
    private static Transform3D Hand(WholeBody body, int side, Vector3 shoulders)
    {
        Vector3 fingers = (body.Hand[side] - body.Elbow[side]).Normalized();
        Vector3 palm = Vector3.Down - fingers * Vector3.Down.Dot(fingers);
        if (palm.LengthSquared() < 0.02f) palm = (body.Pelvis - shoulders).Cross(fingers);
        return new Transform3D(new Basis(Pose.Palm(fingers, palm)), body.Hand[side] + fingers * 0.08f);
    }

    public static Basis LookAlong(Vector3 direction)
    {
        Vector3 z = -direction.Normalized();
        Vector3 up = Mathf.Abs(z.Y) > 0.98f ? Vector3.Forward * Mathf.Sign(z.Y) : Vector3.Up;
        Vector3 x = up.Cross(z).Normalized();
        return new Basis(x, z.Cross(x), z);
    }

    private static float Ease(float t) => t * t * (3 - 2 * t);

    private void Place(int bone)
    {
        int parent = Rig.Parents[bone];
        Joints[bone] = Joints[parent] + Turns[parent] * Rig.Offset(bone);
    }

    private static Transform3D Ankle(in FootState f)
    {
        Basis yaw = Rig.Turn(0, f.Yaw, 0), tilt = Rig.Turn(f.Pitch, f.Yaw, 0);
        Vector3 pivot = f.Ball, arm;
        if (f.Pitch >= 0)
        {
            arm = new Vector3(0, Rig.AnkleHeight, Rig.BallAhead);
        }
        else
        {
            pivot += yaw * new Vector3(0, 0, Rig.BallAhead + Rig.HeelBehind);
            arm = new Vector3(0, Rig.AnkleHeight, -Rig.HeelBehind);
        }

        var on = new Transform3D(tilt, pivot + tilt * arm);
        return f.Leans is { } q ? new Transform3D(new Basis(q) * on.Basis, f.Ball + q * (on.Origin - f.Ball)) : on;
    }

    /// <summary>How high his hips may be for both boots to be reached.</summary>
    internal float Reaches(in Pose p, in FootState left, in FootState right)
    {
        Basis hip = Rig.Turn(p.Hip);
        return Mathf.Min(Reachable(p.Pelvis, hip, Ankle(left).Origin, false), Reachable(p.Pelvis, hip, Ankle(right).Origin, true));
    }

    /// <summary>Where the middle of his head and the weapon's grip are with a pose, from the hips up, with the hips at that height.</summary>
    internal static (Vector3 Head, Vector3 Gun) Above(in Pose p, float high)
    {
        Basis hip = Rig.Turn(p.Hip), chest = Rig.Turn(p.Chest);
        Quaternion chestQ = chest.GetRotationQuaternion(), headQ = Rig.Turn(p.Head).GetRotationQuaternion();
        Vector3 at = p.Pelvis with { Y = high };
        at += hip * Rig.Offset(Rig.Spine);
        at += new Basis(hip.GetRotationQuaternion().Slerp(chestQ, 0.45f)) * Rig.Offset(Rig.Chest);
        Vector3 shoulders = at + chest * (Rig.Shoulders - Rig.Rest[Rig.Chest]);
        at += chest * Rig.Offset(Rig.Neck);
        at += new Basis(chestQ.Slerp(headQ, 0.45f)) * Rig.Offset(Rig.Head);
        return (at + new Basis(headQ) * new Vector3(0, 0.15f, 0), shoulders + chest * p.Gun);
    }

    internal static readonly float ThighLength = (Rig.Rest[Rig.ShinR] - Rig.Rest[Rig.ThighR]).Length(), ShinLength = (Rig.Rest[Rig.FootR] - Rig.Rest[Rig.ShinR]).Length();

    private static float Reachable(Vector3 pelvis, Basis hip, Vector3 ankle, bool right)
    {
        Vector3 socket = pelvis + hip * (Rig.Rest[right ? Rig.ThighR : Rig.ThighL] - Rig.Rest[Rig.Pelvis]);
        float reach = (ThighLength + ShinLength) * 0.992f, across = new Vector2(socket.X - ankle.X, socket.Z - ankle.Z).Length();
        if (across >= reach) return pelvis.Y;
        return ankle.Y + Mathf.Sqrt(reach * reach - across * across) - (socket.Y - pelvis.Y);
    }

    private void Leg(bool right, Transform3D ankle, Vector3 pole, in FootState foot, float loose)
    {
        int thigh = right ? Rig.ThighR : Rig.ThighL, shin = thigh + 1, sole = thigh + 2, toes = thigh + 3;
        Place(thigh);
        TwoBones(right ? 1 : 0, thigh, shin, sole, ankle.Origin, pole, Vector3.Forward);
        Turns[sole] = ankle.Basis;
        Turns[toes] = foot.Pitch > 0 && loose < 0.5f && foot.Flat > 0.01f ? new Basis(ankle.Basis.GetRotationQuaternion().Slerp((foot.Leans ?? Quaternion.Identity) * Rig.Turn(0, foot.Yaw, 0).GetRotationQuaternion(), foot.Flat)) : ankle.Basis;
        Place(toes);
    }

    private static readonly float ArmLength = (Rig.Rest[Rig.LowerArmR] - Rig.Rest[Rig.UpperArmR]).Length() + (Rig.Rest[Rig.HandR] - Rig.Rest[Rig.LowerArmR]).Length();

    /// <summary>The collar bone turned after a hand that is that far from the shoulder.</summary>
    private static Vector3 Goes(Vector3 bone, Vector3 span, float up, float much)
    {
        float want = much * Mathf.Clamp((span.Length() - ArmLength * 0.80f) / ArmLength, 0, 0.35f) + much * 0.10f * Mathf.Clamp(up / ArmLength + 0.2f, 0, 1.2f);
        return bone.Slerp2(bone + span.Normalized() * want * ArmLength, Mathf.DegToRad(26));
    }

    /// <summary>The same in the chest's frame, for whoever plans an arm by its joints.</summary>
    internal static Vector3 Shrugged(Vector3 bone, Vector3 span) => Goes(bone, span, span.Y, 1);

    private float _supple;
    private readonly Quaternion?[] _fist = new Quaternion?[2], _fisted = new Quaternion?[2];

    /// <summary>Further than this (degrees) a hand that holds something is not bent from its forearm if the elbow can help it, and how far the elbow goes for that.</summary>
    private const float Easy = 56, Elbowed = 45;

    /// <summary>The elbow's way, turned about the line from shoulder to wrist no more than it takes for the wrist to be at ease: with the muzzle down it goes back and out.</summary>
    private static Vector3 Eased(Vector3 pole, Vector3 shoulder, Vector3 wrist, Vector3 fist, float l1, float l2, float much)
    {
        Vector3 line = wrist - shoulder, dir = line.Normalized(), bend = pole - dir * pole.Dot(dir), best = dir * fist.Dot(dir) - fist;
        float d = Mathf.Clamp(line.Length(), Mathf.Abs(l1 - l2) + 0.06f, (l1 + l2) * 0.9985f), along = (l1 * l1 + d * d - l2 * l2) / (2 * d), across = Mathf.Sqrt(Mathf.Max(0, l1 * l1 - along * along)), off = best.Length();
        if (bend.LengthSquared() < 1e-6f || off < 0.02f || across < 0.02f) return pole;
        bend = bend.Normalized(); best /= off;
        float round = Mathf.Atan2(dir.Dot(bend.Cross(best)), bend.Dot(best));
        float needs = (l2 * Mathf.Cos(Mathf.DegToRad(Easy)) - (d - along) * dir.Dot(fist)) / (across * off);
        float turn = Mathf.Min(Mathf.Abs(round) - Mathf.Acos(Mathf.Clamp(needs, -1, 1)), Mathf.DegToRad(Elbowed));
        // Where either way round is as far he leaves it.
        return turn <= 0 ? pole : bend.Rotated(dir, Mathf.Sign(round) * turn * much * (1 - Mathf.SmoothStep(2.6f, 3.1f, Mathf.Abs(round))));
    }

    private void Arm(bool right, Transform3D palm, Vector3 pole, float open, float on)
    {
        int clavicle = right ? Rig.ClavicleR : Rig.ClavicleL, upper = clavicle + 1, lower = clavicle + 2, hand = clavicle + 3, fingers = clavicle + 4;
        Transform3D rest = right ? Rig.PalmR : Rig.PalmL;
        int who = right ? 1 : 0;
        Quaternion wants = palm.Basis.Orthonormalized().GetRotationQuaternion();
        // Falling, a hand does not turn over between one frame and the next because its fingers happen to point at the sky.
        if (_exact > 0 && _palmed[who] is { } had && had.AngleTo(wants) is var round && round > _swing) { wants = had.Slerp(wants, _swing / round); palm.Basis = new Basis(wants); }
        _palm[who] = wants;
        Basis handTurn = palm.Basis * rest.Basis.Transposed();
        Vector3 wrist = palm.Origin - handTurn * (rest.Origin - Rig.Rest[hand]);

        // The shoulder goes with a far reach, as a man's does.
        float up = right ? -_shrug : _hunch;
        Basis bears = up != 0 ? Turns[Rig.Chest] * Rig.Turn(0, right ? _hunch * 0.5f : -_hunch * 0.5f, up) : Turns[Rig.Chest];
        Turns[clavicle] = bears;
        Place(clavicle); Place(upper);
        Vector3 span = wrist - Joints[upper];
        Vector3 bone = Joints[upper] - Joints[clavicle];
        Turns[clavicle] = Between(bone, Goes(bone, span, (Turns[Rig.Chest].Transposed() * span).Y, 1 - _exact)) * bears;
        Place(upper);

        Vector3 restPole = Rig.Rest[lower] - Rig.Rest[upper];
        // The left one is at ease as it is, and has a wall beside it.
        if (right && on > 0 && _exact <= 0) pole = Eased(pole, Joints[upper], wrist, (handTurn * (Rig.Rest[hand] - Rig.Rest[lower])).Normalized(), Rig.Offset(lower).Length(), Rig.Offset(hand).Length(), on);
        TwoBones(right ? 3 : 2, upper, lower, hand, wrist, pole, restPole);
        if (_supple > 0)
        {
            // Between one hold and another no wrist is bent further than it goes.
            Vector3 fore = Joints[hand] - Joints[lower], fist = handTurn * (Rig.Rest[hand] - Rig.Rest[lower]);
            float bent = fist.AngleTo(fore), most = Mathf.DegToRad(Mathf.Lerp(90, 50, _supple));
            if (bent > most) handTurn = Between(fist, fist.Slerp2(fore, bent - most)) * handTurn;
            // Nor does it turn over in one frame, though both ways round were as short.
            if (_fisted[right ? 1 : 0] is { } last)
            {
                Quaternion wanted = handTurn.Orthonormalized().GetRotationQuaternion();
                float by = last.AngleTo(wanted);
                if (by > 1.6f * _swing) handTurn = new Basis(last.Slerp(wanted, 1.6f * _swing / by).Normalized());
            }
        }

        // Half the hand's turn about the forearm is the forearm's own.
        Vector3 axis = (Rig.Rest[hand] - Rig.Rest[lower]).Normalized();
        Quaternion q = (Turns[lower].Transposed() * handTurn).GetRotationQuaternion();
        float twist = 2 * Mathf.Atan2(new Vector3(q.X, q.Y, q.Z).Dot(axis), q.W);
        twist = Mathf.Wrap(twist, -Mathf.Pi, Mathf.Pi);
        // Half a turn one way or the other is the same to the hand and not to the sleeve: he goes on the way he was going.
        int arm = right ? 1 : 0;
        float goes = _twisted[arm] + Mathf.Wrap(twist - _twisted[arm], -Mathf.Pi, Mathf.Pi);
        if (Mathf.Abs(goes) > 1.3f * Mathf.Pi) goes = twist;
        if (_bent[2 + arm] != Vector3.Zero) goes = Mathf.MoveToward(_twisted[arm], goes, 1.5f * _swing);
        _twist[arm] = twist = goes;
        Turns[lower] *= new Basis(axis, twist * 0.5f);
        Turns[hand] = handTurn; _fist[right ? 1 : 0] = handTurn.Orthonormalized().GetRotationQuaternion();
        Place(fingers);
        Turns[fingers] = handTurn * new Basis(rest.Basis.Y, (right ? 1 : 1) * Mathf.DegToRad(open * 55));
    }

    /// <summary>Two bones reaching for a point, bending towards the pole. Leaves the end joint placed.</summary>
    private void TwoBones(int limb, int upper, int lower, int end, Vector3 target, Vector3 pole, Vector3 restPole)
    {
        Vector3 a = Joints[upper];
        float l1 = Rig.Offset(lower).Length(), l2 = Rig.Offset(end).Length();
        Vector3 line = target - a;
        float d = Mathf.Clamp(line.Length(), Mathf.Abs(l1 - l2) + 0.06f, (l1 + l2) * 0.9985f);
        Vector3 dir = line.Normalized();
        Vector3 bend = (pole - dir * pole.Dot(dir)).Normalized();
        if (bend == Vector3.Zero) bend = dir.Cross(Vector3.Right).Normalized();
        bend = Swung(limb, dir, bend);
        float along = (l1 * l1 + d * d - l2 * l2) / (2 * d), across = Mathf.Sqrt(Mathf.Max(0, l1 * l1 - along * along));
        Vector3 mid = a + dir * along + bend * across, tip = a + dir * d;

        Vector3 restLine = (Rig.Rest[end] - Rig.Rest[upper]).Normalized();
        Vector3 restBend = (restPole - restLine * restPole.Dot(restLine)).Normalized();
        Vector3 restAxis = restLine.Cross(restBend), axis = dir.Cross(bend);
        Turns[upper] = Frame(mid - a, axis) * Frame(Rig.Offset(lower), restAxis).Transposed();
        Turns[lower] = Frame(tip - mid, axis) * Frame(Rig.Offset(end), restAxis).Transposed();
        Joints[lower] = mid; Joints[end] = tip;
    }

    private static Basis Frame(Vector3 along, Vector3 axis)
    {
        Vector3 x = along.Normalized();
        Vector3 z = (axis - x * axis.Dot(x)).Normalized();
        return new Basis(x, z.Cross(x), z);
    }

    public static Basis Between(Vector3 from, Vector3 to)
    {
        Vector3 a = from.Normalized(), b = to.Normalized(), axis = a.Cross(b);
        float s = axis.Length();
        return s < 1e-5f ? Basis.Identity : new Basis(axis / s, Mathf.Atan2(s, a.Dot(b)));
    }
}

internal static class VectorMore
{
    /// <summary><paramref name="from"/> turned towards <paramref name="to"/> by no more than an angle.</summary>
    public static Vector3 Slerp2(this Vector3 from, Vector3 to, float most)
    {
        float angle = from.AngleTo(to);
        Vector3 axis = from.Cross(to);
        float size = axis.Length();
        return angle < 1e-4f || size < 1e-7f ? from : from.Rotated((axis / size).Normalized(), Math.Min(angle, most));
    }
}

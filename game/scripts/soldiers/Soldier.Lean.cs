using Godot;

namespace Hexcom.Game.Soldiers;

// Leaning: out past a corner, or up over something low, to look and shoot, and back. The whole man is moved so that his weapon comes to lie on
// the line from the place his eye was sent to; what is left for the trunk is a tilt. His boots step after him, the inner one no further than it must.
public partial class Soldier
{
    /// <summary>Seconds out or back, at a speed of one.</summary>
    public const float LeanSeconds = 0.55f;

    /// <summary>How far the body goes before the inner boot has to follow, standing and kneeling.</summary>
    private const float Straddle = 0.34f, StraddleKneeling = 0.20f;

    private const float ArmRoom = 0.07f;

    /// <summary>Further than this is no lean, and whoever asked has him somewhere else than he is.</summary>
    private const float Furthest = 1.5f;

    /// <param name="Shift">What the ground under him moves by, in the world.</param>
    /// <param name="Rise">How much higher his hips are, metres in his own space.</param>
    /// <param name="Tilt">Degrees of his trunk to his right.</param>
    /// <param name="Inner">The boot that stays behind: 0 left, 1 right, or -1 for neither.</param>
    private sealed record Lean(Vector3 Eye, Vector3 Shift, float Yaw, float Rise, float Tilt, int Inner, float Slack);

    private readonly PoseSolver _trial = new();
    private Lean? _lean;
    private bool _leaning;
    private float _out;
    private Vector3 _shifted;

    /// <summary>He is leaning out, or on his way there.</summary>
    public bool Leaning => _leaning && _target != null;

    /// <summary>He is as far out as he was sent, turned to the target and the weapon is down on it.</summary>
    public bool LeanedOut => Leaning && _out >= 1 && Mathf.Abs(Mathf.AngleDifference(Yaw, WantsYaw)) < 0.05f && _pose.Aiming > 0.97f;

    /// <summary>
    /// Leans out until his eye is at a place, and takes aim from there. He stays until <see cref="LowerWeapon"/>, a walk or an aim taken from where
    /// he stands. False when the place is too far from him to be a lean.
    /// </summary>
    public bool LeanAt(Vector3 target, Vector3 eye)
    {
        if (Dead) return false;
        Lean lean = PlanLean(target, eye);
        if ((lean.Shift with { Y = 0 }).Length() > Furthest) return false;

        // Whatever turn or lowering was still to come would only take him back.
        foreach (Motion waiting in _queue) waiting.Done.TrySetResult();
        _queue.Clear();
        if (_motion is FaceMotion or WaitMotion) Cancel();
        // Sent from one place to another he goes back first only if he is hardly out; otherwise he slides over.
        if (_lean is { } was && _out > 0 && was.Eye.DistanceTo(lean.Eye) > 0.05f)
        {
            float gone = Ease(_out), far = lean.Shift.Length();
            _out = far < 0.01f ? _out : Mathf.Clamp(_shifted.Length() / far, 0, 1) * Mathf.Min(1, gone + 0.2f);
        }

        _lean = lean;
        _target = target;
        _leaning = true;
        return true;
    }

    /// <summary>Where the ground under him has to go for the weapon to lie on the line from the eye's place to the target.</summary>
    private Lean PlanLean(Vector3 target, Vector3 eye)
    {
        bool down = Stance == SoldierStance.Crouched;
        Vector3 feet = Ground0, along = target - eye, by = (eye - feet) with { Y = 0 };
        float yaw = (along with { Y = 0 }).LengthSquared() < 0.01f ? Yaw : Route.Heading(along), size = Scale.X;
        var facing = new Basis(Vector3.Up, yaw);
        Vector3 own = facing.Inverse() * by;
        float usual = down ? 1.10f : 1.65f, over = eye.Y - feet.Y - usual;
        bool above = over > 0.03f;
        float tilt = above ? 0 : Mathf.Clamp(own.X / 0.45f, -1, 1) * (down ? 13f : 15f);
        int inner = above || Mathf.Abs(own.X) < 0.05f ? -1 : own.X > 0 ? 0 : 1;
        var plan = new Lean(eye, Vector3.Zero, yaw, 0, tilt, inner, down ? StraddleKneeling : Straddle);

        Vector3 aim = (facing.Inverse() * along).Normalized();
        float up = Mathf.RadToDeg(Mathf.Asin(Mathf.Clamp(aim.Y, -1, 1)));
        Pose p = Postures.Aiming(down, Mathf.Clamp(up, -60, 65), _weapon);
        Tilted(ref p, plan, 1);
        _trial.Solve(p, On(p.FootL, p.HeelL), On(p.FootR, p.HeelR), _weapon, aim, Vector3.Zero);
        Vector3 head = _trial.Joints[Rig.Head] + _trial.Turns[Rig.Head] * EyeInHead, muzzle = _trial.Gun * _weapon.Muzzle;
        // Aside the weapon counts, so that the round leaves on the line the rules drew; along the line the eye does.
        // Out to the right his head and his left arm are on the wall's side of the weapon, and need a hand's breadth more.
        Vector3 from = facing * (new Vector3(muzzle.X - (inner == 0 ? ArmRoom : 0), 0, head.Z) * size);
        // Over the top the barrel has to clear it, hand and all, not only the eye.
        float rise = above ? Mathf.Max(0, (eye.Y + 0.05f - feet.Y) / size - (_trial.Gun * (_weapon.Muzzle with { Z = 0 })).Y) : 0;
        return plan with { Shift = by - from, Rise = rise };

        static FootState On(Vector3 foot, float heel) => new() { Ball = new Vector3(foot.X, 0, foot.Z), Yaw = foot.Y, Pitch = heel };
    }

    private static readonly Vector3 EyeInHead = new(0, 0.09f, -0.10f);

    private static float Ease(float t) => t * t * (3 - 2 * t);

    private void ForgetLean()
    {
        _lean = null; _leaning = false; _out = 0; _shifted = Vector3.Zero;
    }

    /// <summary>Where he is becomes his own ground: a man hit out there falls out there.</summary>
    private void StayOut()
    {
        _shifted = Vector3.Zero;
        if (_lean is { } l) _lean = l with { Shift = Vector3.Zero, Inner = -1 };
        _leaning = false;
    }

    /// <summary>Takes the lean off the place he is at, for whatever moves him over the ground.</summary>
    private void StepBack()
    {
        GlobalPosition -= _shifted;
        _shifted = Vector3.Zero;
    }

    private void LeanOn(float dt)
    {
        if (_lean is not { } lean) return;
        _out = Mathf.MoveToward(_out, Leaning ? 1 : 0, dt / (Dead ? 0.25f : LeanSeconds));
        if (_out <= 0 && !Leaning)
        {
            _lean = null; _leaning = false;
            return;
        }

        GlobalPosition -= _shifted;
        _shifted = lean.Shift * Ease(_out);
        GlobalPosition += _shifted;
        if (Leaning) WantsYaw = lean.Yaw;
    }

    private void LeanPose(ref Pose p)
    {
        if (_lean is not { } lean) return;
        float k = Ease(_out);
        Tilted(ref p, lean, k);
        LeanLegs(ref p, k);
        // The weapon stays upright against him until he is past the edge, and comes down on the target then.
        float raised = Mathf.SmoothStep(0, 0.2f, _out) * (1 - Mathf.SmoothStep(0.55f, 0.95f, _out));
        if (raised <= 0 || Dead) return;
        Pose q = p;
        q.Aiming = 0; q.RightOn = q.LeftOn = 1;
        q.Hold(new(0.09f, -0.20f, -0.22f), 12, 72, 0);
        p = Pose.Lerp(p, q, raised);
    }

    private static void Tilted(ref Pose p, Lean lean, float k)
    {
        p.Chest.Z += lean.Tilt * k;
        p.Hip.Z += lean.Tilt * 0.45f * k;
        p.Pelvis.Y += lean.Rise * k;
        // The elbow on the wall's side comes in under the weapon.
        if (lean.Inner == 0) p.LeftElbow = p.LeftElbow.Lerp(new(0.25f, -1, 0.10f), k);
        else if (lean.Inner == 1) p.RightElbow = p.RightElbow.Lerp(new(0.15f, -1, 0.15f), k);
    }

    /// <summary>Out to the right the right leg is the one in front, and kneeling the left knee is down: the leg that stays is then clear of the wall.</summary>
    private void LeanLegs(ref Pose p, float k)
    {
        if (_lean is not { } lean || k <= 0) return;
        if (lean.Inner == -1) p.FootL.Z += 0.08f * k;
        if (lean.Inner != 0) return;
        Pose q = p;
        q.FootL = new(-p.FootR.X, -p.FootR.Y, p.FootR.Z); q.FootR = new(-p.FootL.X, -p.FootL.Y, p.FootL.Z);
        (q.HeelL, q.HeelR) = (p.HeelR, p.HeelL);
        q.KneeL = p.KneeR with { X = -p.KneeR.X }; q.KneeR = p.KneeL with { X = -p.KneeL.X };
        p = Pose.Lerp(p, q, k);
    }

    private float LeanHurry => _lean == null ? 1 : 2.4f;

    /// <summary>How far a boot stays behind the rest of him: the inner one as long as his legs allow it, both when he only rises.</summary>
    private Vector3 LeanLag(int side)
    {
        if (_lean is not { } lean || _shifted == Vector3.Zero || lean.Inner >= 0 && side != lean.Inner) return Vector3.Zero;
        float far = _shifted.Length();
        return -_shifted * Mathf.Min(1, lean.Slack / far);
    }
}

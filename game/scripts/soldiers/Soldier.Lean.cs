using Godot;

namespace Hexcom.Game.Soldiers;

// Leaning: out past a corner, or up over something low, to look and shoot, and back. The whole man is moved so that his weapon comes to lie on
// the line from the place his eye was sent to; what is left for the trunk is a tilt. His boots step after him, the inner one no further than it must.
public partial class Soldier
{
    /// <summary>Seconds out or back, at a speed of one.</summary>
    public const float LeanSeconds = 0.65f;

    /// <summary>How far the body goes before the inner boot has to follow, standing and kneeling.</summary>
    private const float Straddle = 0.34f, StraddleKneeling = 0.20f;

    private const float ArmRoom = 0.07f;

    /// <summary>Further than this is no lean, and whoever asked has him somewhere else than he is.</summary>
    private const float Furthest = 1.5f;

    /// <param name="Shift">What the ground under him moves by, in the world.</param>
    /// <param name="Rise">How much higher his hips are, metres in his own space.</param>
    /// <param name="Tilt">Degrees of his trunk to his right.</param>
    /// <param name="Inner">The boot that stays behind: 0 left, 1 right, or -1 for neither.</param>
    /// <param name="Slack">How far it stays behind.</param>
    /// <param name="Mirror">The right leg is the one in front, and kneeling the left knee is down.</param>
    /// <param name="Back">How far both boots are drawn back from the wall.</param>
    /// <param name="Upright">He looks through a gap: his head goes there, and the weapon stays up against him.</param>
    private sealed record Lean(Vector3 Eye, Vector3 Shift, float Yaw, float Rise, float Tilt, int Inner, float Slack, bool Mirror, float Back, bool Upright)
    {
        /// <summary>How much of him would be in something out there.</summary>
        public float In { get; init; }
    }

    private readonly PoseSolver _trial = new();
    private Lean? _lean;
    private bool _leaning;
    private float _out;
    private Vector3 _shifted, _carry;
    private Lean? _next;

    /// <summary>He is leaning out, or on his way there.</summary>
    public bool Leaning => (_leaning || _next != null) && _target != null;

    /// <summary>He is as far out as he was sent, turned to the target, his hands are free of anything else and the weapon is down on it.</summary>
    public bool LeanedOut => Leaning && !_gait.Active && _motion == null && _queue.Count == 0 && _next == null && _out >= 1 && _carry.Length() < 0.02f && Mathf.Abs(Mathf.AngleDifference(Yaw, WantsYaw)) < 0.05f && _pose.Aiming > 0.97f;

    /// <summary>
    /// Leans out until his eye is at a place, and takes aim from there. He stays until <see cref="LowerWeapon"/>, a walk or an aim taken from where
    /// he stands. False when the place is too far from him to be a lean.
    /// </summary>
    /// <param name="upright">He only puts his eye there, close before something: the weapon stays up.</param>
    /// <param name="clear">Only if there is room for him out there.</param>
    public bool LeanAt(Vector3 target, Vector3 eye, bool upright = false, bool clear = false)
    {
        if (Dead) return false;
        Lean lean = PlanLean(target, eye, upright);
        if ((lean.Shift with { Y = 0 }).Length() > Furthest || clear && lean.In > 0.30f) return false;

        // Whatever turn or lowering was still to come would only take him back.
        foreach (Motion waiting in _queue) waiting.Done.TrySetResult();
        _queue.Clear();
        if (_motion is FaceMotion or WaitMotion) Cancel();
        _target = target;
        // The shot is at a time of its own: he is out a moment before it.
        _leanTakes = ShootsIn is { } soon ? Mathf.Clamp(soon - 0.12f, 0.38f, 1.2f) : LeanSeconds;
        _next = null;
        if (_lean is { } was && _out > 0)
        {
            Vector3 between = was.Shift - lean.Shift;
            if (between.Length() > 0.15f || was.Inner != lean.Inner)
            {
                // Out on one side already: he comes back in before he goes out on the other.
                _next = lean;
                _leaning = false;
                return true;
            }

            _carry = between * Ease(_out);
        }

        _lean = lean;
        _leaning = true;
        return true;
    }

    /// <summary>
    /// How deep a place in the world is inside something solid, metres; below zero, about how far off it is. With it he keeps his legs out of the
    /// walls he leans past and does not fall into one.
    /// </summary>
    public System.Func<Vector3, float>? Solid { get; set; }

    /// <summary>Where the ground under him has to go for the weapon to lie on the line from the eye's place to the target, and how he sets his feet.</summary>
    private Lean PlanLean(Vector3 target, Vector3 eye, bool upright)
    {
        bool down = Stance == SoldierStance.Crouched;
        Vector3 feet = Post, along = target - eye, by = (eye - feet) with { Y = 0 };
        float yaw = (along with { Y = 0 }).LengthSquared() < 0.01f ? Yaw : Route.Heading(along), size = Scale.X;
        var facing = new Basis(Vector3.Up, yaw);
        Vector3 own = facing.Inverse() * by, aim = (facing.Inverse() * along).Normalized();
        float usual = down ? 1.10f : 1.65f;
        bool above = eye.Y - feet.Y - usual > 0.03f;
        float tilt = above ? 0 : Mathf.Clamp(own.X / 0.45f, -1, 1) * (down ? 13f : 15f);
        int inner = above || Mathf.Abs(own.X) < 0.05f ? -1 : own.X > 0 ? 0 : 1;
        // Round a corner the barrel lies a little under the eye; over the top it has to clear that, hand and all, not only the eye.
        float barrel = (eye.Y - feet.Y + (above ? 0.05f : down ? -0.04f : -0.13f)) / size;
        float up = Mathf.Clamp(Mathf.RadToDeg(Mathf.Asin(Mathf.Clamp(aim.Y, -1, 1))), -60, 65);

        Lean? best = null;
        float least = float.MaxValue;
        // The way he would like to stand first, and others only as they keep his legs clear of what is there.
        for (int way = 0; way < (Solid == null ? 1 : 36); way++)
        {
            // Drawn back a little along the line of fire he is still on it.
            float draw = way / 12 * (above ? 0.13f : 0.08f), short_ = 0;
            var plan = new Lean(eye, Vector3.Zero, yaw, 0, tilt, inner, way % 4 >= 2 ? 0 : down ? StraddleKneeling : Straddle, inner == 0 ^ way % 2 == 1, way / 4 % 3 * 0.13f + (above ? 0.08f : 0), upright);
            for (int turn = 0; turn < 3; turn++)
            {
                Pose p = Postures.Aiming(down, up, _weapon);
                if (upright) Upright(ref p);
                Tilted(ref p, plan, 1);
                LeanLegs(ref p, plan, 1);
                Vector3 back = facing.Inverse() * plan.Shift / size;
                _trial.Solve(p, On(p.FootL, p.HeelL, 0), On(p.FootR, p.HeelR, 1), _weapon, aim, Vector3.Zero);
                Vector3 head = _trial.Joints[Rig.Head] + _trial.Turns[Rig.Head] * PoseSolver.Eye, muzzle = _trial.Gun * _weapon.Muzzle;
                // Aside the weapon counts, so that the round leaves on the line the rules drew; along the line the eye does. Out to the right his
                // head and his left arm are on the wall's side of the weapon, and need a hand's breadth more.
                Vector3 from = facing * (upright ? head with { Y = 0 } : new Vector3(muzzle.X - (inner == 0 ? ArmRoom : 0), 0, head.Z)) * size;
                float low = upright ? (eye.Y - feet.Y) / size - head.Y : barrel - (_trial.Gun * (_weapon.Muzzle with { Z = 0 })).Y, rise = plan.Rise + low;
                short_ = Mathf.Abs(low);
                plan = plan with { Shift = by - from + facing * new Vector3(0, 0, draw), Rise = above ? Mathf.Max(0, rise) : Mathf.Clamp(rise, -0.12f, 0.15f) };

                FootState On(Vector3 foot, float heel, int side)
                {
                    Vector3 lag = plan.Inner >= 0 && side != plan.Inner || back == Vector3.Zero ? Vector3.Zero : -back * Mathf.Min(1, plan.Slack / back.Length());
                    return new() { Ball = new Vector3(foot.X, 0, foot.Z) + lag, Yaw = foot.Y, Pitch = heel };
                }
            }

            float within = Within(new Transform3D(facing.Scaled(Scale), feet + plan.Shift)), bad = way % 12 * 0.004f + draw * 0.1f + short_ * 0.8f + within;
            if (bad >= least) continue;
            (best, least) = (plan with { In = within }, bad);
        }

        return best!;
    }

    /// <summary>How badly the body last tried would stand in something solid: the joints that are in it, or closer than they are thick, summed.</summary>
    private float Within(Transform3D at)
    {
        if (Solid is not { } solid) return 0;
        float sum = 0;
        for (int i = 0; i < Rig.Count; i++)
        {
            float thick = i <= Rig.Head ? 0.09f : 0.05f, deep = solid(at * _trial.Joints[i]) + thick;
            if (deep > 0) sum += deep * (i <= Rig.Head ? 2 : 1);
        }

        return sum;
    }

    private static float Ease(float t) => t * t * (3 - 2 * t);

    private void ForgetLean()
    {
        _lean = _next = null; _leaning = false; _out = 0; _shifted = _carry = Vector3.Zero;
    }

    /// <summary>Where he is becomes his own ground: a man hit out there falls out there.</summary>
    private void StayOut()
    {
        _shifted = Vector3.Zero;
        ForgetWalls(); _fresh = false;
        if (_lean is { } l) _lean = l with { Shift = Vector3.Zero, Inner = -1 };
        _leaning = false; _next = null; _carry = Vector3.Zero;
    }

    /// <summary>Takes the lean off the place he is at, for whatever moves him over the ground.</summary>
    private void StepBack()
    {
        GlobalPosition -= _shifted + _asideIn;
        _shifted = _asideIn = Vector3.Zero;
    }

    private void LeanOn(float dt)
    {
        if (_lean is not { } lean) return;
        if (_target == null) _next = null;
        bool out_ = _leaning && _target != null;
        // He goes no faster than his boots come along: with one left behind too far his hips were pulled down.
        float comes = Dead || Instant ? 1 : Mathf.Clamp(1 - (_solver.Pulled - 0.06f) / 0.09f, 0.08f, 1);
        _out = Mathf.MoveToward(_out, out_ ? 1 : 0, comes * dt / (Dead ? 0.25f : out_ ? _leanTakes : LeanSeconds));
        if (_out <= 0 && !out_)
        {
            (_lean, _next) = (_next, null);
            _leaning = _lean != null;
            _carry = Vector3.Zero;
            if (_lean == null) return;
            lean = _lean;
        }

        GlobalPosition -= _shifted;
        // Aside first and up to the edge after, so that he goes round the corner and not through it.
        var facing = new Basis(Vector3.Up, lean.Yaw);
        Vector3 own = facing.Inverse() * lean.Shift;
        _shifted = facing * new Vector3(own.X * Ease(Mathf.Min(1, _out / 0.85f)), 0, own.Z * Ease(own.Z < 0 ? Mathf.Max(0, _out - 0.42f) / 0.58f : Mathf.Min(1, _out / 0.7f)));
        _carry *= Mathf.Exp(-dt / 0.07f);
        _shifted += _carry;
        GlobalPosition += _shifted;
        if (Leaning) WantsYaw = lean.Yaw;
    }

    private void LeanPose(ref Pose p)
    {
        float raised = 0;
        if (_lean is { } lean)
        {
            float k = Ease(_out);
            Tilted(ref p, lean, k);
            LeanLegs(ref p, lean, k);
            // Back in, and out of cover, it is up before he goes: what he is behind is in front of the barrel.
            raised = Mathf.SmoothStep(0, _cover is { Kind: CoverKind.Half } ? 0.16f : 0.38f, _out) * (lean.Upright ? 1 : 1 - (_cover != null && _target == null ? Mathf.SmoothStep(0.86f, 1, _out) : Mathf.SmoothStep(0.55f, 0.95f, _out)));
        }

        // The weapon stays upright against him until he is past the edge, and comes down on the target then.
        if (raised <= 0 || Dead) return;
        Pose q = p;
        Upright(ref q);
        p = Pose.Lerp(p, q, raised);
    }

    private static void Upright(ref Pose p)
    {
        p.Aiming = 0; p.RightOn = p.LeftOn = 1;
        HoldUpright(ref p);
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
    private static void LeanLegs(ref Pose p, Lean lean, float k)
    {
        if (k <= 0) return;
        p.FootL.Z += lean.Back * k; p.FootR.Z += lean.Back * 0.5f * k;
        if (!lean.Mirror) return;
        Pose q = p;
        SwapLegs(ref q);
        p = Pose.Lerp(p, q, k);
    }

    private float LeanHurry => _lean == null ? 1 : _cover == null ? 1.9f : _target == null ? 1.15f : 1.4f;

    /// <summary>How far a boot stays behind the rest of him: the inner one as long as his legs allow it, both when he only rises.</summary>
    private Vector3 LeanLag(int side)
    {
        if (_lean is not { } lean || _shifted == Vector3.Zero || lean.Inner >= 0 && side != lean.Inner) return Vector3.Zero;
        if (_target == null) return Vector3.Zero;
        Vector3 goes = Leaning && _next == null ? lean.Shift : _shifted;
        return -goes * Mathf.Min(1, lean.Slack / Mathf.Max(0.01f, goes.Length()));
    }

    /// <summary>
    /// Where his boots are to carry him: leaning out and back they go ahead of him to where he will stand there, as far as his legs reach, and not in short steps after
    /// the rest of him; turning a long way they go ahead of it.
    /// </summary>
    private (Vector3 Ground, float Yaw, int Leads) WillBe()
    {
        float off = Mathf.AngleDifference(Yaw, WantsYaw);
        if (_lean is not { } lean || _next != null) return (GlobalPosition, _hold == null ? Yaw : Yaw + Mathf.Clamp(off, -0.6f, 0.6f), -1);
        Vector3 goes = (Leaning ? lean.Shift : _hold?.Aside ?? _asideWanted) with { Y = 0 }, far = ((Ground0 + goes + _offBy - GlobalPosition) with { Y = 0 }).LimitLength(0.40f), ground = GlobalPosition + far, way = new Basis(Vector3.Up, Yaw).Inverse() * far;
        return (ground, Yaw + Mathf.Clamp(off, -1.5f, 1.5f), Mathf.Abs(off) > 1 ? -1 : way.X < 0 ? 0 : 1);
    }
}

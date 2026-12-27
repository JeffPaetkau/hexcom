using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

namespace Hexcom.Game.Soldiers;

/// <summary>Moments inside an action other parts may want to answer: a sound, a flash, a grenade leaving the hand.</summary>
public enum SoldierCue { Shot, MagazineOut, MagazineIn, Cocked, Released, Step, Talk, Used, Fell }

/// <summary>
/// One soldier: his body, his weapon and everything he can be seen doing. Knows no rules.
/// </summary>
/// <remarks>
/// <para>
/// The node stands on the ground between his feet. Its forward is -Z. Actions are done one after another in the order
/// asked for, and each returns a task that ends with it; <see cref="Flinch"/> and <see cref="Die"/> do not wait their
/// turn. Two ways to walk him: <see cref="Walk"/> with a whole route, or <see cref="Move"/> every frame when somebody
/// else keeps the clock.
/// </para>
/// <para>
/// Everything is computed from a few postures and the ground he has covered, so any speed looks right and the boots
/// never slide.
/// </para>
/// </remarks>
public partial class Soldier : Node3D
{
    private readonly PoseSolver _solver = new();
    private readonly Feet _feet = new();
    private readonly Gait _gait;
    private readonly Queue<Motion> _queue = new();
    private readonly RandomNumberGenerator _luck = new();

    private SoldierLook _look = SoldierLook.Squad(SoldierRole.Leader);
    private WeaponSpec _weapon = WeaponSpec.Of(WeaponKind.EnergyCarbine);
    private SoldierBody? _body;
    private Motion? _motion;
    private Clip? _fallen;

    private Pose _slow, _pose, _shown;
    private bool _started;
    private float _crouch, _walking, _clock, _seed;
    private SoldierPace _pace = SoldierPace.Walk;
    private GaitStyle _style = GaitStyle.Of(false, SoldierPace.Walk);
    private Vector3 _kick, _kickSpeed, _jolt, _joltSpeed;
    private Vector3? _target;
    private float _aimUp;
    private float _turnSpeed;

    // The driven walk.
    private bool _driven, _drivenMoving;
    private float _drivenIdle;
    private Vector3 _drivenAt, _drivenDir;
    private float _drivenYaw;

    private bool _gunLoose;
    private Transform3D _gunAt = Transform3D.Identity;
    private Vector3 _gunSpeed, _gunSpin;

    public Soldier() => _gait = new Gait(_feet);

    /// <summary>A soldier ready to be added to the scene.</summary>
    public static Soldier Create(SoldierLook look)
    {
        var s = new Soldier { Name = $"{look.Faction}{look.Role}", _look = look, _weapon = Morgan.Plays(look) ? Morgan.Carbine : WeaponSpec.Of(look.WeaponOrDefault) };
        s._luck.Seed = (ulong)(look.Seed * 7919 + (int)look.Role * 31 + 17);
        s._seed = s._luck.RandfRange(0, 100);
        s.Scale = Vector3.One * Build(look.Role);
        s._body = new SoldierBody(s, look, s._weapon);
        s._feet.Landed += (_, at) => s.Cue?.Invoke(SoldierCue.Step, at);
        return s;
    }

    /// <summary>A little of each man's outline is his size.</summary>
    private static float Build(SoldierRole role) => role switch
    {
        SoldierRole.Gunner => 1.05f, SoldierRole.Sergeant => 1.03f, SoldierRole.Officer => 1.02f, SoldierRole.Scout => 0.97f, _ => 1.0f,
    };

    public SoldierLook Look => _look;

    /// <summary>Multiplies the pace of everything he does.</summary>
    public float Speed { get; set; } = 1f;

    /// <summary>Actions finish at once, in their final posture. For tests and for skipping.</summary>
    public bool Instant { get; set; }

    /// <summary>True: he moves only when <see cref="Advance"/> is called. For exact pictures.</summary>
    public bool ByHand { get; set; }

    /// <summary>The height of the ground at a place, if it is not flat between the points of a route.</summary>
    public Func<Vector3, float>? Ground { get; set; }

    /// <summary>A moment inside an action, with its place in the world.</summary>
    public event Action<SoldierCue, Vector3>? Cue;

    public SoldierStance Stance { get; private set; } = SoldierStance.Standing;
    public SoldierMood Mood { get; private set; } = SoldierMood.Relaxed;
    public bool Busy => _motion != null || _queue.Count > 0;
    public bool Dead => _fallen != null;
    public bool Aiming => _target != null;

    /// <summary>Compass bearing he faces, degrees clockwise from north (-Z).</summary>
    public float Bearing => Mathf.PosMod(-Mathf.RadToDeg(Yaw), 360);

    /// <summary>The end of the barrel, in the world.</summary>
    public Vector3 MuzzlePosition => ToGlobal(GunNow * _weapon.Muzzle);

    /// <summary>The way the barrel points, in the world.</summary>
    public Vector3 MuzzleDirection => (GlobalBasis * -GunNow.Basis.Z).Normalized();

    /// <summary>The right palm: where a grenade is held.</summary>
    public Vector3 HandPosition => ToGlobal(_solver.PalmOf(true).Origin);

    /// <summary>Just above the top of his head, for a tag.</summary>
    public Vector3 HeadTop => ToGlobal(_solver.Joints[Rig.Head] + _solver.Turns[Rig.Head] * new Vector3(0, 0.30f, 0));

    /// <summary>Between his eyes.</summary>
    public Vector3 EyePosition => ToGlobal(_solver.Joints[Rig.Head] + _solver.Turns[Rig.Head] * new Vector3(0, 0.09f, -0.10f));

    /// <summary>The middle of his chest, for hits.</summary>
    public Vector3 ChestPosition => ToGlobal(_solver.Joints[Rig.Chest] + _solver.Turns[Rig.Chest] * new Vector3(0, 0.12f, -0.08f));

    /// <summary>Metres a second for a pace, at a speed of one.</summary>
    public static float PaceOf(SoldierPace pace, SoldierStance stance) => stance == SoldierStance.Crouched ? 1.25f : pace switch
    {
        SoldierPace.Patrol => 1.25f,
        SoldierPace.Run => 3.6f,
        _ => 2.0f,
    };

    // ---- what he can be told to do -------------------------------------------------------------------------------

    /// <summary>Puts him somewhere at once, standing still.</summary>
    public void PlaceAt(Vector3 at, float bearingDegrees)
    {
        _target = null; _driven = false;
        ForgetLean();
        ForgetWalls();
        GlobalPosition = at;
        Yaw = WantsYaw = -Mathf.DegToRad(bearingDegrees);
        _gait.Stop(); _walking = 0; _started = false;
        Settle();
    }

    /// <summary>Along a route on foot, in the stance he is in. Points are on the ground; the first may be where he stands.</summary>
    public Task Walk(IReadOnlyList<Vector3> points, SoldierPace pace = SoldierPace.Walk) => points.Count == 0 ? Task.CompletedTask : Do(new WalkMotion(points, pace), lower: true);

    public Task Walk(IReadOnlyList<Vector3> points, SoldierStance stance, SoldierPace pace = SoldierPace.Walk)
    {
        SetStance(stance);
        return Walk(points, pace);
    }

    /// <summary>
    /// For a caller who keeps the clock: where his feet are this frame. Call it every frame while he is under way; the
    /// steps follow the ground really covered, so no speed makes them slide. Two frames without movement and he stands.
    /// </summary>
    public void Move(Vector3 feet, float bearingDegrees, float metresPerSecond, bool crouched)
    {
        _driven = true;
        _drivenAt = feet; _drivenYaw = -Mathf.DegToRad(bearingDegrees);
        _drivenMoving = metresPerSecond > 0.01f;
        _pace = metresPerSecond > 2.9f ? SoldierPace.Run : metresPerSecond < 1.5f ? SoldierPace.Patrol : SoldierPace.Walk;
        Stance = crouched ? SoldierStance.Crouched : SoldierStance.Standing;
        if (_drivenMoving && _target != null) _target = null;
    }

    /// <summary>
    /// The same for getting over something low: how far across he is this frame, 0 to 1. He is where the vault has him until it is done, whatever
    /// <see cref="Move"/> says meanwhile.
    /// </summary>
    /// <param name="middle">How far along the way the middle of the thing is, 0 to 1.</param>
    /// <param name="thick">How much of the way it takes up, metres.</param>
    /// <param name="clear">The height that is open above the top of it.</param>
    public void MoveOver(Vector3 to, float height, float middle, float thick, float clear, float share) => Carry(share, () => new VaultMotion(to, height, middle, thick, clear));

    /// <summary>The same for a ladder.</summary>
    public void MoveUp(Vector3 to, float share) => Carry(share, () => new ClimbMotion(to, null));

    private void Carry(float share, Func<Motion> make)
    {
        if (Dead) return;
        if (_motion is not { Share: not null } motion)
        {
            Cancel();
            _target = null;
            ForgetLean();
            _gait.Stop();
            _motion = motion = make();
            motion.Begin(this);
        }
        motion.Share = share;
    }

    /// <summary>Gives the walking back to <see cref="Walk"/> after <see cref="Move"/>.</summary>
    public void Release() => _driven = false;

    public Task Face(Vector3 direction) => Do(new FaceMotion(_ => Route.Heading(direction)), lower: true);

    public Task FaceBearing(float degrees) => Do(new FaceMotion(_ => -Mathf.DegToRad(degrees)), lower: true);

    /// <summary>Stands up or goes down on one knee.</summary>
    public Task SetStance(SoldierStance stance)
    {
        if (stance == Stance && !Busy) return Task.CompletedTask;
        return Do(new WaitMotion(0.5f, s => s.Stance = stance));
    }

    /// <summary>Changes how he carries himself, blending into it. Takes effect at once.</summary>
    public void SetMood(SoldierMood mood) => Mood = mood;

    /// <summary>Weapon up and on the target until <see cref="LowerWeapon"/>, a walk or a turn. Ends when it is there.</summary>
    public Task AimAt(Vector3 target) => Do(new FaceMotion(s => s.YawTo(target)), begin: s => { s._target = target; s._leaning = false; });

    public Task LowerWeapon() => Do(new WaitMotion(0.3f, s => s._target = null));

    /// <summary>One pull of the trigger: a shot, or a burst for the weapons that fire them. Each round is a <see cref="SoldierCue.Shot"/>.</summary>
    public Task Fire(int? rounds = null)
    {
        int n = rounds ?? _weapon.Burst;
        var clip = new Clip();
        for (int i = 0; i < n; i++) clip.On(0.04f + i * _weapon.Gap, s => s.Shoot());
        return Do(clip.Key(0.04f + (n - 1) * _weapon.Gap + 0.36f, null));
    }

    public Task Reload() => Do(Actions.Reload(_weapon));

    /// <summary>
    /// Throws something at a place. <see cref="SoldierCue.Released"/> is when it leaves the hand. Leaning out he throws from out there, and stays
    /// until he is told to come back.
    /// </summary>
    public Task Throw(Vector3 target)
    {
        if (!Leaning) Do(new FaceMotion(s => s.YawTo(target)), lower: true);
        return Do(Actions.Throw(target, 1));
    }

    /// <summary>Over something low, to a place on the far side.</summary>
    public Task Vault(Vector3 to, float height = 0.95f) => Do(new VaultMotion(to, height), lower: true);

    /// <summary>Up or down a ladder to a place at its other end. The bearing is the way he faces on it.</summary>
    public Task Climb(Vector3 to, float? bearingDegrees = null) => Do(new ClimbMotion(to, bearingDegrees is { } b ? -Mathf.DegToRad(b) : null), lower: true);

    /// <summary>Works a panel or a door at chest height in front of him.</summary>
    public Task Use() => Do(Actions.Use());

    public Task Radio() => Do(Actions.Radio());

    public Task Signal(SoldierSign sign = SoldierSign.Halt) => Do(Actions.Sign(sign));

    public Task LookAround() => Do(Actions.LookAround());

    /// <summary>A blow or a near miss from a place or direction in the world: he jerks away from it, whatever he is doing.</summary>
    public void Flinch(Vector3 from, float strength = 1)
    {
        if (Dead) return;
        Vector3 d = (GlobalBasis.Inverse() * from).Normalized();
        _joltSpeed += new Vector3(-d.X, -0.55f, -d.Z) * 4.2f * strength;
    }

    /// <summary>Falls, whatever he was doing, away from where the shot came from, and stays down.</summary>
    /// <param name="from">The direction to the shooter, in the world.</param>
    public Task Die(Vector3 from, int variant = 0)
    {
        if (_fallen != null) return _fallen.Done.Task;
        Cancel();
        _target = null; _driven = false; _gait.Stop();
        StayOut();
        Vector3 local = GlobalBasis.Inverse() * from; local.Y = 0;
        _fallen = FallClear(local.LengthSquared() < 1e-4f ? Vector3.Forward : local.Normalized(), variant);
        return Start(_fallen);
    }

    /// <summary>Gets a fallen man back on his feet at once: for a battle started again.</summary>
    public void Revive()
    {
        ForgetLean();
        _fallen = null; _motion = null; _gunLoose = false; _started = false; _walking = 0;
        Settle();
    }

    /// <summary>Drops whatever he is doing and all that was to follow. Their tasks end.</summary>
    public void Cancel()
    {
        var waiting = new List<Motion>(_queue);
        _queue.Clear();
        if (_motion is { } m) { _motion = null; m.End(this); m.Done.TrySetResult(); }
        foreach (Motion w in waiting) w.Done.TrySetResult();
    }

    /// <summary>How he is drawn; see <see cref="SoldierHighlight"/>. A ghost also stops moving.</summary>
    public void SetHighlight(SoldierHighlight mode, float seconds = 0) => _body?.Highlight(mode, seconds);

    /// <summary>Fades the whole man in or out, 0 to 1.</summary>
    public void Fade(float to, float seconds = 0.4f) => _body?.Fade(to, seconds);

    /// <summary>A thin bright edge round a solid man, for the cursor. Null for none.</summary>
    public void SetHover(Color? edge) => _body?.Hover(edge);

    /// <summary>Shows the data core on his back.</summary>
    public void SetCarrying(bool core) => _body?.Carry(core);

    /// <summary>A head-and-shoulders picture for the interface. One is drawn per look and then kept.</summary>
    public static Task<Texture2D> Portrait(Node anywhere, SoldierLook look, int size = 256) => Portraits.Of(anywhere, look, size);

    // ---- for the motions ---------------------------------------------------------------------------------------------

    internal float Yaw { get => Rotation.Y; set => Rotation = new Vector3(0, value, 0); }
    internal float WantsYaw { get; set; }
    internal bool FeetSettled => _feet.Settled;
    internal Vector3 Ground0 => GlobalPosition - _shifted - _asideIn;
    internal SoldierHighlight Shown => _body?.Mode ?? SoldierHighlight.None;

    internal float YawTo(Vector3 target)
    {
        Vector3 d = target - GlobalPosition; d.Y = 0;
        return d.LengthSquared() < 0.01f ? Yaw : Route.Heading(d);
    }

    internal void Place(Vector3 at) => GlobalPosition = at + _shifted + _asideIn;

    internal void Say(SoldierCue cue) => Cue?.Invoke(cue, cue == SoldierCue.Fell ? GlobalPosition : HandPosition);

    internal void LetGo(Vector3 toward, float strength) => Cue?.Invoke(SoldierCue.Released, HandPosition);

    internal void Shoot()
    {
        Vector3 k = _weapon.Kick;
        _kickSpeed += new Vector3(k.X * 34, k.Y * 30, k.Z * 30 * _luck.RandfRange(-1, 1));
        _joltSpeed += new Vector3(0, 0.05f, k.X * 14);
        _body?.Flash();
        Cue?.Invoke(SoldierCue.Shot, MuzzlePosition);
    }

    internal void Stride(Vector3 at, float covered, SoldierPace pace, Gait.Ahead ahead)
    {
        if (!_gait.Active)
        {
            // Whichever boot is further back goes first.
            Vector3 fore = -new Basis(Vector3.Up, WantsYaw).Z;
            int first = (_feet[0].At - _feet[1].At).Dot(fore) <= 0 ? 0 : 1;
            _feet.Drop(GroundAt(_feet[0].At), GroundAt(_feet[1].At));
            _gait.Start(first);
        }

        _pace = pace;
        _style = GaitStyle.Of(Stance == SoldierStance.Crouched, pace);
        GlobalPosition = at;
        _gait.Advance(covered, _style, ahead, GroundAt);
    }

    internal void StopWalking() => _gait.Stop();

    /// <summary>Both boots down where the posture wants them, after a leap.</summary>
    internal void PlantFeet()
    {
        Pose p = Wanted();
        _feet.Put(0, Spared(FootSpot(p.FootL)), Yaw + Mathf.DegToRad(p.FootL.Y));
        _feet.Put(1, Spared(FootSpot(p.FootR)), Yaw + Mathf.DegToRad(p.FootR.Y));
        Cue?.Invoke(SoldierCue.Step, GlobalPosition);
    }

    internal void DropGun()
    {
        if (_gunLoose) return;
        _gunLoose = true; _gunAt = GlobalTransform * _solver.Gun;
        _gunSpeed = GlobalBasis * new Vector3(_luck.RandfRange(-0.7f, 0.7f), 0.6f, _luck.RandfRange(-1.4f, -0.5f));
        _gunSpin = new Vector3(_luck.RandfRange(-2, 2), _luck.RandfRange(-3, 3), 3.5f);
    }

    // ---- the clock ---------------------------------------------------------------------------------------------------

    public override void _Ready()
    {
        WantsYaw = Yaw;
        Settle();
    }

    public override void _Process(double delta)
    {
        if (!ByHand) Advance((float)delta);
    }

    /// <summary>Moves him on by this many seconds, times <see cref="Speed"/>.</summary>
    public void Advance(float seconds)
    {
        _body?.Advance(seconds);
        if (Shown == SoldierHighlight.Ghost && _started) return;
        float dt = Mathf.Min(seconds * Speed, 2f);
        int steps = Mathf.Max(1, Mathf.CeilToInt(dt / 0.034f));
        Vector3 from = Ground0, to = _drivenAt;
        for (int i = 1; i <= steps; i++)
        {
            StepBack();
            if (_driven) Drive(from.Lerp(to, i / (float)steps), dt / steps);
            Tick(dt / steps);
        }

        Draw();
    }

    private Task Do(Motion m, bool lower = false, Action<Soldier>? begin = null)
    {
        if (Dead) return Task.CompletedTask;
        if (lower || begin != null)
        {
            _queue.Enqueue(new WaitMotion(0, s =>
            {
                if (lower) s._target = null;
                begin?.Invoke(s);
            }));
        }

        _queue.Enqueue(m);
        if (Instant && IsInsideTree())
        {
            for (int guard = 0; guard < 6000 && !m.Done.Task.IsCompleted; guard++) Tick(1 / 30f);
            for (int k = 0; k < 20; k++) Tick(1 / 30f);
            Draw();
        }

        return m.Done.Task;
    }

    private Task Start(Motion m)
    {
        _motion = m;
        m.Begin(this);
        if (Instant && IsInsideTree())
        {
            for (int guard = 0; guard < 600 && !m.Done.Task.IsCompleted; guard++) Tick(1 / 30f);
            for (int k = 0; k < 30; k++) Tick(1 / 30f);
            Draw();
        }

        return m.Done.Task;
    }

    private void Settle()
    {
        if (!IsInsideTree()) return;
        _slow = _pose = Wanted();
        _crouch = Stance == SoldierStance.Crouched ? 1 : 0;
        PlantFeet();
        _feet[0].Pitch = _pose.HeelL; _feet[1].Pitch = _pose.HeelR;
        _started = true;
        Tick(0.0001f);
        Draw();
    }

    private void Drive(Vector3 at, float dt)
    {
        if (_motion is { Share: not null })
        {
            StandOff(at, 0, dt);
            return;
        }

        Vector3 step = at - GlobalPosition, was = _aside;
        float covered = new Vector2(step.X, step.Z).Length();
        if (covered > 1 && !_drivenMoving)
        {
            // Not walked but set down there: he went while nobody was looking.
            ForgetWalls();
            was = Vector3.Zero;
        }

        StandOff(at, _drivenMoving && covered > 1e-4f ? covered : 0, dt);
        if (_drivenMoving && covered > 1e-4f)
        {
            _drivenIdle = 0;
            Vector3 way = step with { Y = 0 };
            _drivenDir = _drivenDir.Lerp(way.Normalized(), Mathf.Clamp(covered / 0.15f, 0.2f, 1)).Normalized();
            WantsYaw = _drivenYaw;
            float slope = covered > 1e-3f ? step.Y / covered : 0;
            Vector3 dir = _drivenDir, drawn = at + _aside;
            Stride(drawn, ((step + _aside - was) with { Y = 0 }).Length(), _pace, ahead => (Spared(drawn + dir * ahead + Vector3.Up * (slope * ahead)), Route.Heading(dir)));
            GlobalPosition = at;
            return;
        }

        GlobalPosition = at;
        if (!_drivenMoving) WantsYaw = _target is { } t ? YawTo(t) : _drivenYaw;
        _drivenIdle += dt;
        if (!_drivenMoving || _drivenIdle > 0.12f) _gait.Stop();
    }

    private float GroundAt(Vector3 at) => Ground?.Invoke(at) ?? GroundBetween(at);

    private float GroundBetween(Vector3 at) => _motion is WalkMotion || _driven ? at.Y : GlobalPosition.Y;

    /// <summary>Where an action wants his boots (left, right, and how far the right heel is up) instead of where he stands; gone when it ends.</summary>
    internal (Vector3 Left, Vector3 Right, float Heel)? Brace { get; set; }

    private Vector3 FootSpot(Vector3 foot)
    {
        Vector3 at = ToGlobal(new Vector3(foot.X, 0, foot.Z));
        if (Ground != null) at.Y = Ground(at);
        return at;
    }

    private Pose Wanted()
    {
        Pose still = Still(_leaning ? default : _rest);
        if (_walking <= 0.001f) return still;
        Pose walks = Postures.Walking(Stance == SoldierStance.Crouched, _pace, Mood, _weapon);
        return Pose.Lerp(still, walks, _walking);
    }

    private void Tick(float dt)
    {
        _clock += dt;
        while (_motion == null && _queue.Count > 0)
        {
            _motion = _queue.Dequeue();
            _motion.Begin(this);
            if (_motion is WaitMotion { Done: var done } && _motion.Step(this, 0)) { _motion = null; done.TrySetResult(); }
        }

        Motion? finished = null;
        if (_motion is { } m && m.Step(this, m.Share is { } share ? Mathf.Max(0, share * m.Whole - m.Time) : dt)) finished = m;

        if (!_driven && _fallen == null) StandOff(Ground0, 0, dt);
        PutAside();
        LeanOn(dt);
        SlideAsHeFalls(dt);
        MindTheWall(dt);

        // Turning: quick to start and gentle to stop; the boots follow by stepping.
        float off = Mathf.AngleDifference(Yaw, WantsYaw), quick = _gait.Active ? 9f : 6.5f;
        _turnSpeed = Mathf.MoveToward(_turnSpeed, Mathf.Clamp(off * quick, -6.5f, 6.5f), 45 * dt);
        if (_fallen == null) Yaw += Mathf.Abs(_turnSpeed * dt) > Mathf.Abs(off) ? off : _turnSpeed * dt;

        _walking = Mathf.MoveToward(_walking, _gait.Active ? 1 : 0, dt / (_gait.Active ? 0.22f : 0.30f));
        _crouch = Mathf.MoveToward(_crouch, Stance == SoldierStance.Crouched ? 1 : 0, dt / 0.45f);

        Vector3 aim = Vector3.Forward;
        if (_target is { } target)
        {
            Vector3 pocket = _solver.ChestFrame.Origin == Vector3.Zero ? new Vector3(0, Stance == SoldierStance.Crouched ? 1.0f : 1.45f, 0) : _solver.ChestFrame * PoseSolver.Cheek;
            aim = (ToLocal(target) - pocket).Normalized();
            _aimUp = Mathf.Clamp(Mathf.RadToDeg(Mathf.Asin(aim.Y)), -60, 65);
        }

        float k = 1 - Mathf.Exp(-dt / (_target != null ? 0.075f : 0.095f));
        Pose want = Wanted();
        _slow = Pose.Lerp(_slow, want, k);
        _pose = Pose.Lerp(_pose, _slow, k);
        Pose p = _pose;

        if (_fallen == null) Live(ref p, dt);
        if (_motion is { } now) now.Shape(this, ref p);
        else if (_fallen is { } f) f.Shape(this, ref p);
        Curb(ref p, dt);
        GuardWeapon(ref p, dt);
        LeanPose(ref p);
        Springs(ref p, dt);

        if (!_gait.Active && _fallen == null)
        {
            float hurry = 1 + Mathf.Min(Mathf.Abs(_turnSpeed) * 0.25f, 1.2f);
            if (_motion == null) Brace = null;
            Pose legs = _pose;
            if (_lean is { } lean) LeanLegs(ref legs, lean, Ease(_out));
            (Vector3 l, Vector3 r, float heel) = Brace ?? (legs.FootL, legs.FootR, legs.HeelR);
            hurry *= LeanHurry;
            _feet.Stand(dt, Spared(FootSpot(l) + LeanLag(0)), Yaw + Mathf.DegToRad(l.Y), legs.HeelL, Spared(FootSpot(r) + LeanLag(1)), Yaw + Mathf.DegToRad(r.Y), heel, hurry);
        }

        _solver.Solve(p, Boot(0), Boot(1), _weapon, aim, _kick);
        _shown = p;
        if (_gunLoose) GunFalls(dt);

        if (finished == null) return;
        if (_motion == finished) _motion = null;
        finished.End(this);
        finished.Done.TrySetResult();
    }

    /// <summary>Breath, shifting weight, wandering eyes, and the sway of a walk.</summary>
    private void Live(ref Pose p, float dt)
    {
        float t = _clock + _seed;
        float breath = Mathf.Sin(t * 1.55f), slow = Mathf.Sin(t * 0.37f) + 0.6f * Mathf.Sin(t * 0.23f + 1.3f);
        float still = 1 - _walking, easy = Mood == SoldierMood.Relaxed && _target == null ? 1 : Mood == SoldierMood.Wary && _target == null ? 0.6f : 0.15f;
        p.Chest += new Vector3(-0.7f * breath, slow * 1.2f * easy * still, slow * 0.7f * easy * still);
        p.Gun += new Vector3(0, 0.0035f * breath, 0) * still;
        p.Pelvis += new Vector3(slow * 0.018f * easy * still * (1 - _crouch), -0.002f * breath, 0);
        p.Hip.Z += slow * 1.1f * easy * still;
        // Eyes: he looks somewhere, stays on it, and looks elsewhere.
        float beat = t / (Mood == SoldierMood.Relaxed ? 3.4f : 2.3f), n = Mathf.Floor(beat), f = Mathf.SmoothStep(0.0f, 0.18f, beat - n);
        float yaw = Mathf.Lerp(Glance(n - 1), Glance(n), f);
        p.Head += new Vector3(Mathf.Lerp(Glance(n + 40), Glance(n + 41), f) * 0.12f, yaw * easy * (1 - 0.5f * _walking), 0);
        p.Chest.Y += yaw * 0.14f * easy * still;

        if (_walking <= 0) return;
        (Vector3 shift, Vector3 hip, Vector3 chest) = _gait.Body(_style, Mathf.SmoothStep(0, 1, _walking));
        p.Pelvis += shift; p.Hip += hip; p.Chest += chest;
        p.Gun += new Vector3(shift.X * -0.35f, -shift.Y * 0.35f, 0);
    }

    private float Glance(float n) => (Mathf.PosMod(Mathf.Sin((n + Mathf.Floor(_seed)) * 127.1f) * 43758.55f, 1) - 0.5f) * 74;

    private void Springs(ref Pose p, float dt)
    {
        // The recoil and the jolt of a blow: stiff springs that come to rest in a quarter of a second.
        _kickSpeed += (-_kick * 520 - _kickSpeed * 30) * dt; _kick += _kickSpeed * dt;
        _joltSpeed += (-_jolt * 210 - _joltSpeed * 17) * dt; _jolt += _joltSpeed * dt;
        if (_jolt.LengthSquared() < 1e-8f) return;
        Vector3 j = _jolt;
        p.Chest += new Vector3(-j.Z * 95, 0, j.X * 95);
        p.Head += new Vector3(-j.Z * 130, 0, j.X * 120);
        p.Hip += new Vector3(-j.Z * 28, 0, j.X * 28);
        p.Pelvis += new Vector3(j.X * 0.35f, j.Y * 0.35f, j.Z * 0.35f);
    }

    private FootState Boot(int side)
    {
        ref Feet.Boot b = ref _feet[side];
        return new FootState { Ball = ToLocal(b.At), Yaw = Mathf.RadToDeg(Mathf.AngleDifference(Yaw, b.Yaw)), Pitch = b.Pitch };
    }

    /// <summary>For checks: the joints of his body and points along the weapon, in the world.</summary>
    public IEnumerable<(string Part, Vector3 At)> Outline()
    {
        for (int i = 0; i < Rig.Count; i++) yield return (Rig.Names[i], ToGlobal(_solver.Joints[i]));
        yield return ("Eye", EyePosition);
        for (int i = 0; i <= 6; i++) yield return ("Weapon", ToGlobal(GunNow * (_weapon.Butt with { Y = _weapon.Muzzle.Y }).Lerp(_weapon.Muzzle, i / 6f)));
    }

    /// <summary>For the demo's checks: how far boots on the ground and hands on the weapon are from where they belong, and the sharpest bend of an ankle.</summary>
    internal (float Foot, float Hand, float Ankle) Errors()
    {
        float foot = 0, hand = 0, ankle = 0;
        for (int side = 0; side < 2; side++)
        {
            int bone = side == 0 ? Rig.FootL : Rig.FootR;
            Vector3 ball = _solver.Joints[bone] + _solver.Turns[bone] * new Vector3(0, -Rig.AnkleHeight, _feet[side].Pitch >= 0 ? -Rig.BallAhead : Rig.HeelBehind);
            FootState b = Boot(side);
            Vector3 want = b.Ball + (b.Pitch >= 0 ? Vector3.Zero : Rig.Turn(0, b.Yaw, 0) * new Vector3(0, 0, Rig.BallAhead + Rig.HeelBehind));
            foot = Mathf.Max(foot, (ball - want).Length() * (_shown.Loose > 0 ? 0 : 1));
            Vector3 shin = _solver.Turns[bone - 1] * (Rig.Rest[bone] - Rig.Rest[bone - 1]).Normalized();
            ankle = Mathf.Max(ankle, Mathf.RadToDeg(Mathf.Abs((_solver.Turns[bone] * Vector3.Down).AngleTo(shin))));
        }

        if (_shown.RightOn >= 0.999f) hand = (_solver.PalmOf(true).Origin - _solver.Gun * _weapon.GripRight.Origin).Length();
        if (_shown.LeftOn >= 0.999f) hand = Mathf.Max(hand, (_solver.PalmOf(false).Origin - _solver.Gun * (_weapon.GripLeft.Origin + _shown.LeftSlide)).Length());
        return (foot, hand, ankle);
    }

    private Transform3D GunNow => _gunLoose ? GlobalTransform.AffineInverse() * _gunAt : _solver.Gun;

    private void GunFalls(float dt)
    {
        float floor = GlobalPosition.Y + 0.035f;
        if (_gunAt.Origin.Y > floor)
        {
            _gunSpeed += Vector3.Down * 9.8f * dt;
            _gunAt.Origin += _gunSpeed * dt;
            Vector3 turn = _gunSpin * dt;
            if (turn.Length() > 1e-5f) _gunAt.Basis = new Basis(turn.Normalized(), turn.Length()) * _gunAt.Basis;
        }

        float near = Mathf.Clamp(1 - (_gunAt.Origin.Y - floor) / 0.35f, 0, 1);
        if (near <= 0) return;
        // It ends flat on its side.
        Vector3 along = -_gunAt.Basis.Z; along.Y = 0;
        if (along.LengthSquared() < 1e-3f) along = Vector3.Forward;
        Vector3 z = -along.Normalized(), x = Vector3.Up * (_gunAt.Basis.X.Y >= 0 ? 1 : -1);
        var flat = new Basis(x, z.Cross(x), z);
        _gunAt.Basis = _gunAt.Basis.Orthonormalized().Slerp(flat, 1 - Mathf.Exp(-dt * 26 * near)) * Basis.FromScale(Scale);
        if (_gunAt.Origin.Y < floor) { _gunAt.Origin.Y = floor; _gunSpeed = Vector3.Zero; }
    }

    private void Draw() => _body?.Write(_solver, GunNow, (FloorHeight - GlobalPosition.Y) / Scale.Y);

    /// <summary>The floor under him in the world: where he stands, or the ground below a ladder or a leap.</summary>
    private float FloorHeight => Ground?.Invoke(GlobalPosition) ?? GlobalPosition.Y;
}

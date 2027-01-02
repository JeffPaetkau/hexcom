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
/// How he holds himself comes from a few postures, how he moves from recordings of people (<see cref="Recordings"/>) driven by the ground he covers,
/// so any speed looks right and the boots never slide. Hands, boots, walls and leaning are worked out on top of that.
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
    internal SoldierBody? Body => _body;
    private Motion? _motion;
    private FallMotion? _fallen;

    private Pose _slow, _pose, _shown, _will;
    private bool _started;
    private float _crouch, _walking, _seed;
    private SoldierPace _pace = SoldierPace.Walk;
    private Vector3? _target;
    private float _aimUp;
    private float _turnSpeed;

    // The driven walk.
    private bool _driven, _drivenMoving;
    private float _drivenIdle;
    private Vector3 _drivenAt, _drivenDir;
    private float _drivenYaw, _drivenPace;

    public Soldier() => _gait = new Gait(_feet);

    /// <summary>A soldier ready to be added to the scene.</summary>
    public static Soldier Create(SoldierLook look)
    {
        var s = new Soldier { Name = $"{look.Faction}{look.Role}", _look = look, _weapon = WeaponSpec.Of(look.WeaponOrDefault) };
        s._luck.Seed = (ulong)(look.Seed * 7919 + (int)look.Role * 31 + 17);
        s._seed = s._luck.RandfRange(0, 100);
        s.Scale = Vector3.One * look.Stature;
        s._body = new SoldierBody(s, look, s._weapon);
        s._gait.Be(new Manner((int)(s._luck.Randi() % 100000), s._luck.RandfRange(0.95f, 1.05f), s._luck.RandfRange(0.8f, 1.2f), s._luck.RandfRange(-1.5f, 2.5f)));
        if (look.Faction == Faction.Enemy) s._solver.Behind = 0.185f;
        Vector3[] pockets = Fit.Pocket(look.Outfit, s._body, s._weapon);
        s._solver.Fits(pockets); s._trial.Fits(pockets);
        s._feet.Landed += (_, at) => s.Cue?.Invoke(SoldierCue.Step, at);
        return s;
    }

    /// <summary>
    /// Everything the first man in these clothes would have to wait for. From any thread, several at once: it makes no soldier, because the engine falls over
    /// when one thread lets go of the last of a class of ours while another makes the first.
    /// </summary>
    public static void Measure(SoldierLook look)
    {
        var stand = new Node3D();
        var weapon = WeaponSpec.Of(look.WeaponOrDefault);
        Fit.Pocket(look.Outfit, new SoldierBody(stand, look, weapon), weapon);
        stand.Free();
    }

    public SoldierLook Look => _look;

    /// <summary>Multiplies the pace of everything he does.</summary>
    public float Speed { get; set; } = 1f;

    /// <summary>Actions finish at once, in their final posture. For tests and for skipping.</summary>
    public bool Instant { get; set; }

    /// <summary>True: he moves only when <see cref="Advance"/> is called. For exact pictures.</summary>
    public bool ByHand { get; set; }

    /// <summary>The height of the ground at a place, if it is not flat between the points of a route.</summary>
    public Func<Vector3, float>? Ground { get; set; }

    /// <summary>How high the ground lies round him, for the dark beneath him to lie along it.</summary>
    public Func<Vector3, float>? Lie { get; set; }
    private Transform3D? _lay;

    /// <summary>A moment inside an action, with its place in the world.</summary>
    public event Action<SoldierCue, Vector3>? Cue;

    public SoldierStance Stance { get; private set; } = SoldierStance.Standing;
    public SoldierMood Mood { get; private set; } = SoldierMood.Relaxed;
    public bool Busy => _motion != null || _queue.Count > 0;
    public bool Dead => _fallen != null || _dying != null;
    public bool Aiming => _target != null;

    /// <summary>Compass bearing he faces, degrees clockwise from north (-Z).</summary>
    public float Bearing => Mathf.PosMod(-Mathf.RadToDeg(Yaw), 360);

    /// <summary>The end of the barrel, in the world.</summary>
    public Vector3 MuzzlePosition => ToGlobal(_solver.Gun * _weapon.Muzzle);

    /// <summary>The way the barrel points, in the world.</summary>
    public Vector3 MuzzleDirection => (GlobalBasis * -_solver.Gun.Basis.Z).Normalized();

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
        ForgetWay(at);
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
        _drivenPace = metresPerSecond * Speed;
        Stance = crouched || GetsDown && (!_drivenMoving || _arrive > 0.6f) ? SoldierStance.Crouched : SoldierStance.Standing;
        if (_drivenMoving && _target != null) _target = null;
    }

    /// <summary>
    /// The same for getting over something low: how far across he is this frame, 0 to 1. He is where the vault has him until it is done, whatever
    /// <see cref="Move"/> says meanwhile.
    /// </summary>
    /// <param name="middle">How far along the way the middle of the thing is, 0 to 1.</param>
    /// <param name="thick">How much of the way it takes up, metres.</param>
    /// <param name="clear">The height that is open above the top of it.</param>
    /// <param name="from">Where the way over begins: he may still be a step short of it.</param>
    public void MoveOver(Vector3 from, Vector3 to, float height, float middle, float thick, float clear, float share, Vector3? square = null, float slide = 0, bool climbs = false) => Carry(share, () => new VaultMotion(to, height, middle, thick, clear) { Start = from, Square = square, Slide = slide, Climbs = climbs });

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
    public void SetMood(SoldierMood mood)
    {
        SoldierMood was = Mood;
        Mood = mood;
        if (mood != was) Startle(was);
    }

    /// <summary>Weapon up and on the target until <see cref="LowerWeapon"/>, a walk or a turn. Ends when it is there.</summary>
    public Task AimAt(Vector3 target)
    {
        if (!Dead && !_gait.Active && WayOut(target) is { } eye && LeanAt(target, eye, clear: true)) return Task.CompletedTask;
        return Do(new FaceMotion(s => s.YawTo(target)), begin: s => { s._target = target; s._leaning = false; });
    }

    public Task LowerWeapon() => Do(new WaitMotion(0.3f, s => s._target = null));

    /// <summary>One pull of the trigger: a shot, or a burst for the weapons that fire them. Each round is a <see cref="SoldierCue.Shot"/>.</summary>
    public Task Fire(int? rounds = null)
    {
        int n = rounds ?? _weapon.Burst;
        var clip = new Clip { Timed = true };
        // His finger lies along the rifle until now.
        clip.On(0, s => s._firing = First + (n - 1) * _weapon.Gap + 0.18f);
        for (int i = 0; i < n; i++) clip.On(First + i * _weapon.Gap, s => s.Shoot());
        return Do(clip.Key(First + (n - 1) * _weapon.Gap + 0.36f, null));
    }

    /// <summary>From the order to the first round: as long as a finger needs to the trigger.</summary>
    private const float First = 0.12f;
    private float _firing;

    /// <param name="seconds">As long as the rules say that it takes.</param>
    public Task Reload(float seconds = 2.5f)
    {
        Magazine? what = _body == null || _weapon.Energy ? null : Magazine.Of(_weapon, _body.Gun.Mesh);
        string kind = Walks ? "walk" : Stance == SoldierStance.Crouched && what?.Middle.Z <= 0 ? "crouch" : "stand";
        return Do(what != null && ReloadTake.Of(kind) is { } take ? new Reloading(take, _weapon, what, seconds, Walks) : Actions.Reload(_weapon, what));
    }

    /// <summary>The magazine, while it is not in his weapon.</summary>
    internal MagazineChange Changes { get; } = new();

    internal MeshInstance3D? GunShown => _body?.Gun;

    private Transform3D LeftPalm => _solver.PalmOf(false);

    internal MagazineLook MagazineAt() => Changes.Look(GlobalTransform * _solver.Gun, GlobalTransform * LeftPalm);

    /// <summary>He is at his magazine.</summary>
    public bool Reloads => Changes.Out || _motion is Reloading or Clip { Reloads: true } || System.Linq.Enumerable.Any(_queue, m => m is Reloading or Clip { Reloads: true });

    /// <summary>
    /// Throws something at a place. <see cref="SoldierCue.Released"/> is when it leaves the hand. Leaning out he throws from out there, and stays
    /// until he is told to come back.
    /// </summary>
    /// <param name="shell">What it looks like in his hand.</param>
    /// <param name="peak">How far it rises above the straight line, in the middle.</param>
    public Task Throw(Vector3 target, Color? shell = null, float peak = 3)
    {
        if (!Leaning) Do(new FaceMotion(s => s.YawTo(target)), lower: true);
        bool kneels = Stance == SoldierStance.Crouched;
        bool over = kneels && BehindSomethingLow(target);
        float far = Flat(target - GlobalPosition);
        return Do(new Throwing(!over && far < TossUnder ? ThrowKind.Toss : kneels || far < StepsFrom || Tight(target) ? ThrowKind.Half : ThrowKind.Long, target, Fx.Lob.Leaves(GlobalPosition + Vector3.Up * 1.6f, target, peak).Length(), kneels, over, RoomAbout(target), shell ?? new Color(0.12f, 0.14f, 0.13f)));
    }

    /// <summary>Nearer than this he throws underhand.</summary>
    private const float TossUnder = 8;

    /// <summary>From here on he takes a step into it.</summary>
    private const float StepsFrom = 13;

    /// <summary>How far it is to what stands at his right, at his left and behind him when he faces a place, a metre at most.</summary>
    private Vector3 RoomAbout(Vector3 target)
    {
        if (Barrier is not { } barrier) return Vector3.One;
        Vector3 way = ((target - GlobalPosition) with { Y = 0 }).Normalized(), right = way.Cross(Vector3.Up);
        float low = Stance == SoldierStance.Crouched ? 0.85f : 1.15f;
        return new(Far(right), Far(-right), Far(-way));

        float Far(Vector3 to)
        {
            for (float off = 0.25f; off < 1; off += 0.05f)
                for (float up = low; up < low + 0.7f; up += 0.3f)
                    if (barrier(GlobalPosition + to * off + Vector3.Up * up) > -0.04f) return off;
            return 1;
        }
    }

    /// <summary>No room for a step and an arm right back behind him.</summary>
    private bool Tight(Vector3 target)
    {
        if (Barrier is not { } barrier) return false;
        Vector3 way = ((target - GlobalPosition) with { Y = 0 }).Normalized(), right = way.Cross(Vector3.Up);
        foreach (Vector3 off in new[] { way * 0.75f + Vector3.Up * 0.6f, way * 0.75f + Vector3.Up * 1.5f, right * 0.65f + Vector3.Up * 1.4f, right * 0.45f - way * 0.65f + Vector3.Up * 1.5f, -way * 0.55f + Vector3.Up * 0.8f })
            if (barrier(GlobalPosition + off) > -0.05f) return true;
        return false;
    }

    /// <summary>There is something between him and the place that he kneels behind and can throw over.</summary>
    private bool BehindSomethingLow(Vector3 target)
    {
        if (Barrier is not { } barrier) return false;
        Vector3 way = ((target - GlobalPosition) with { Y = 0 }).Normalized();
        bool low = false, high = false;
        for (float on = 0.35f; on < 1.3f; on += 0.15f)
        {
            low |= barrier(GlobalPosition + way * on + Vector3.Up * 0.6f) > 0;
            high |= barrier(GlobalPosition + way * on + Vector3.Up * 1.5f) > 0;
        }

        return low && !high;
    }

    /// <summary>Over something low, to a place on the far side.</summary>
    public Task Vault(Vector3 to, float height = 0.95f, float thick = 0.3f, float clear = 9) => Do(new VaultMotion(to, height, 0.5f, thick, clear), lower: true);

    /// <summary>Up or down a ladder to a place at its other end. The bearing is the way he faces on it.</summary>
    public Task Climb(Vector3 to, float? bearingDegrees = null) => Do(new ClimbMotion(to, bearingDegrees is { } b ? -Mathf.DegToRad(b) : null), lower: true);

    /// <summary>Works a panel or a door at chest height in front of him.</summary>
    public Task Use() => Do(Actions.Use());

    public Task Radio() => Do(Actions.Radio());

    public Task Signal(SoldierSign sign = SoldierSign.Halt) => Do(Actions.Sign(sign));

    public Task LookAround() => Do(Actions.LookAround());

    /// <summary>Falls, whatever he was doing, away from where the shot came from, and stays down.</summary>
    /// <param name="from">The direction to the shooter, in the world.</param>
    public Task Die(Vector3 from, int variant = 0) => Die(new Wound(GlobalPosition + (from.LengthSquared() < 1e-4f ? -GlobalBasis.Z : from.Normalized()) * 12 + Vector3.Up * 1.3f), variant);

    /// <summary>The same, knowing where he was hit. <see cref="Instant"/>: he lies there already.</summary>
    public Task Die(Wound wound, int variant = 0)
    {
        if (_fallen != null) return _fallen.Done.Task;
        if (_dying != null) return _died.Task;
        _died = new TaskCompletionSource();
        _luck.Seed = (ulong)(_seed * 1000) * 31 + (ulong)variant * 7919 + (ulong)Mathf.Abs(GlobalPosition.X * 97 + GlobalPosition.Z * 389);
        // One in four gets a step in first; not from a knee, on his way, or out round a corner, and not when it is his head.
        bool steps = !Instant && !wound.Faints && wound.Blast <= 0 && Stance == SoldierStance.Standing && !_gait.Active && _motion?.Share == null && !Leaning && !Seated && _close <= 0 && _luck.Randf() < 0.28f
            && (wound.At is not { } at || at.Y < ToGlobal(_solver.Joints[Rig.Neck]).Y && at.Y > ToGlobal(_solver.Joints[Rig.Pelvis]).Y - 0.05f);
        (_dying, _dies) = (wound, 0);
        if (steps)
        {
            Flinch(wound.From - GlobalPosition, 0.85f, wound.At);
            _dies = _luck.RandfRange(0.24f, 0.46f);
        }

        if (_dies <= 0) Collapses();
        if (Instant && _fallen is { } fallen) { fallen.Finish(this); fallen.Write(GlobalTransform, Scale.X, _solver); Draw(); End(fallen); }
        return _died.Task;
    }

    /// <summary>What the first man to fall would otherwise wait for, on whatever thread has the time.</summary>
    public static void Prepare() => Collapse.Prepare();

    /// <summary>What has to be read by the main thread before <see cref="Measure"/> is called on another.</summary>
    public static void Fetch() => Hands.Fetch();

    /// <summary>Whether those who are hit bleed at all.</summary>
    public static bool Blood { get => _blood; set { if (_blood == value) return; _blood = value; foreach (Soldier s in Ways.There) s._bled = -1; } }

    private static bool _blood = true;
    private readonly (int Bone, Vector3 In, float Wide, float Takes, float Age)[] _wounds = new (int, Vector3, float, float, float)[2];
    private int _bleeds;
    private float _bled = -1;

    /// <summary>A stain comes on his cloth where he was hit, and spreads.</summary>
    /// <param name="wide">How far it gets, metres, and in how many seconds.</param>
    public void Bleed(Vector3 from, Vector3? at, float wide, float seconds)
    {
        Vector3 place = at is { } known ? ToLocal(known) : _solver.Joints[Rig.Chest] + new Vector3(_luck.RandfRange(-0.12f, 0.12f), _luck.RandfRange(-0.15f, 0.12f), 0), side = ToLocal(from) - place;
        side.Y *= 0.3f;
        // On the nearest part of him, on the side it came from: where the rules have him hit is somewhere inside him.
        (int bone, float least, Vector3 on) = (Rig.Chest, float.MaxValue, _solver.Joints[Rig.Chest]);
        foreach (int i in Collapse.Bones)
        {
            if (i is Rig.Head or Rig.Neck or Rig.HandL or Rig.HandR or Rig.FootL or Rig.FootR) continue;
            Vector3 end = i == Rig.Chest ? _solver.Joints[Rig.Neck] : i == Rig.Pelvis ? _solver.Joints[Rig.Spine] : _solver.Joints[i + 1], near = Geometry3D.GetClosestPointToSegment(place, _solver.Joints[i], end);
            float far = near.DistanceTo(place) - (i <= Rig.Chest ? 0.13f : 0.06f);
            if (far < least) (bone, least, on) = (i, far, near);
        }

        Vector3 out_ = side - (on - place); out_ = side.LengthSquared() < 1e-4f ? Vector3.Forward : side.Normalized();
        Vector3 off = (place - on).LimitLength(bone <= Rig.Chest ? 0.09f : 0.02f);
        on += off + out_ * (bone <= Rig.Chest ? 0.12f : 0.06f);
        _wounds[_bleeds++ % 2] = (bone, _solver.Turns[bone].Transposed() * (on - _solver.Joints[bone]), wide, seconds, 0);
        _bled = -1;
    }

    /// <summary>He has fallen, and nothing of him moves any more.</summary>
    public bool LiesStill => _fallen is { Body.Asleep: true };

    /// <summary>Once he lies still, the place on the ground under his worst wound.</summary>
    public Vector3? Bleeds => _fallen is not { Body.Asleep: true } || _bleeds == 0 ? null : ToGlobal(Where(_wounds[(_bleeds - 1) % 2])) is var at && Lie is { } lie ? at with { Y = lie(at) } : at;

    private Vector3 Where((int Bone, Vector3 In, float, float, float) w) => _solver.Joints[w.Bone] + _solver.Turns[w.Bone] * w.In;

    /// <summary>The stains go where he goes, and spread a while.</summary>
    private void Soaks(float seconds)
    {
        if (_bleeds == 0 || _body == null || Dead && _bled > 20) return;
        _bled = Mathf.Max(0, _bled) + seconds;
        for (int i = 0; i < Mathf.Min(_bleeds, 2); i++)
        {
            ref var w = ref _wounds[i];
            w.Age += seconds;
            float much = w.Takes <= 0 ? 1 : 0.28f + 0.72f * (1 - Mathf.Exp(-3 * w.Age / w.Takes));
            Vector3 at = Where(w);
            _body.Soak(i, new Vector4(at.X, at.Y, at.Z, Blood ? w.Wide * much : 0));
        }
    }

    /// <summary>Falling, a part of him meets the ground: 0 his knees, 1 his trunk, 2 an arm or his head, 3 his weapon; where, and at how many metres a second.</summary>
    public Action<int, Vector3, float>? Lands { get; set; }

    /// <summary>For checks: his body as it falls.</summary>
    internal Collapse? Fell => _fallen?.Body;

    private Wound? _dying;
    private float _dies;
    private TaskCompletionSource _died = new();

    /// <summary>What stands near a place, for him to fall against.</summary>
    public Func<Vector3, IReadOnlyList<Block>>? Things { get; set; }

    // How he was a frame ago, to know how fast every part of him was going.
    private readonly Vector3[] _wasJoints = new Vector3[Rig.Count];
    private readonly Basis[] _wasTurns = new Basis[Rig.Count];
    private Transform3D _wasAt, _wasGun;
    private float _between;

    private void Remember(float dt)
    {
        Array.Copy(_solver.Joints, _wasJoints, Rig.Count); Array.Copy(_solver.Turns, _wasTurns, Rig.Count);
        (_wasAt, _wasGun, _between) = (GlobalTransform, _solver.Gun, dt);
    }

    /// <summary>From here on nothing holds him: whatever he was at ends where it is, in the pose and at the speed he has.</summary>
    private void Collapses()
    {
        Wound wound = _dying!.Value;
        Vector3[] joints = new Vector3[Rig.Count], before = new Vector3[Rig.Count];
        Quaternion[] turns = new Quaternion[Rig.Count], turned = new Quaternion[Rig.Count];
        Transform3D now = GlobalTransform, old = _wasAt;
        Quaternion q = now.Basis.Orthonormalized().GetRotationQuaternion(), o = old.Basis.Orthonormalized().GetRotationQuaternion();
        bool known = _between > 0 && !Instant && old.Origin.DistanceTo(now.Origin) < 0.5f;
        for (int i = 0; i < Rig.Count; i++)
        {
            (joints[i], turns[i]) = (now * _solver.Joints[i], q * _solver.Turns[i].Orthonormalized().GetRotationQuaternion());
            (before[i], turned[i]) = known ? (old * _wasJoints[i], o * _wasTurns[i].Orthonormalized().GetRotationQuaternion()) : (joints[i], turns[i]);
        }

        Transform3D gun = now * _solver.Gun, gunWas = known ? old * _wasGun : gun;
        float floor = Lie?.Invoke(joints[Rig.Pelvis]) ?? FloorHeight;
        Func<Vector3, float> ground = Lie ?? (_ => floor);
        IReadOnlyList<Block> things = Things?.Invoke(GlobalPosition) ?? Array.Empty<Block>();
        var body = new Collapse(joints, turns, before, turned, _between, gun, gunWas, _weapon, _shown.LeftOn > 0.5f, _shown.RightOn > 0.5f && _shown.Slung < 0.5f, Scale.X, (Look.Faction == Faction.Squad ? Collapse.Kit.Squad : 0) | (Morgan.Plays(Look) ? 0 : Collapse.Kit.Helmet), wound, ground, things, floor, _luck.Seed);

        Cancel();
        _target = null; _driven = false; _gait.Stop(); _dying = null;
        _fallen = new FallMotion(body, _solver);
        LeaveOff();
        _motion = null;
    }

    private void End(FallMotion fallen) { fallen.Done.TrySetResult(); _died.TrySetResult(); }

    /// <summary>Gets a fallen man back on his feet at once: for a battle started again.</summary>
    public void Revive()
    {
        ForgetLean();
        _gait.Limps(0, 0);
        _fallen = null; _dying = null; _motion = null; _started = false; _walking = 0;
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

    /// <summary>His outline where he is behind something, in this colour; nothing of it while he is in the open. Null for none.</summary>
    public void SetThrough(Color? tint) => _body?.Through(tint);

    internal (bool Any, bool Line, bool Fades) Over => _body?.Over ?? default;

    /// <summary>Shows the data core on his back.</summary>

    /// <summary>A head-and-shoulders picture for the interface. One is drawn per look and then kept.</summary>
    public static Task<Texture2D> Portrait(Node anywhere, SoldierLook look, int size = 256) => Portraits.Of(anywhere, look, size);

    // ---- for the motions ---------------------------------------------------------------------------------------------

    internal float Yaw { get => Rotation.Y; set => Rotation = new Vector3(0, value, 0); }
    internal float WantsYaw { get; set; }
    internal bool FeetSettled => _feet.Settled;
    /// <summary>The place that is his, though he may still be a step short of it.</summary>
    internal Vector3 Post => _driven ? _drivenAt : Ground0;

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

    /// <summary>Nobody does the same thing twice in the same time.</summary>
    internal float AboutOne(float by) => _luck.RandfRange(1 - by, 1 + by);

    /// <summary>Both boots down where the posture wants them, after a leap.</summary>
    internal void PlantFeet(bool heard = true)
    {
        Pose p = Wanted();
        _feet.Put(0, Footing(FootSpot(p.FootL), Yaw + Mathf.DegToRad(p.FootL.Y)), Yaw + Mathf.DegToRad(p.FootL.Y));
        _feet.Put(1, Footing(FootSpot(p.FootR), Yaw + Mathf.DegToRad(p.FootR.Y)), Yaw + Mathf.DegToRad(p.FootR.Y));
        if (heard) Cue?.Invoke(SoldierCue.Step, GlobalPosition);
    }

    /// <summary>Where his ankles are, standing, from himself: left, right.</summary>
    internal (Vector3 Left, Vector3 Right) Ankles() => (AnkleOver(Boot(0).Ball, Boot(0).Yaw), AnkleOver(Boot(1).Ball, Boot(1).Yaw));

    /// <summary>The same for where he will have them when he has done with what he is at.</summary>
    internal (Vector3 Left, Vector3 Right) WillStand() { Pose p = Wanted(); return (AnkleOver(p.FootL with { Y = 0 }, p.FootL.Y), AnkleOver(p.FootR with { Y = 0 }, p.FootR.Y)); }

    private static Vector3 AnkleOver(Vector3 ball, float yaw) => ball + Rig.Turn(0, yaw, 0) * new Vector3(0, 0, Rig.BallAhead);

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
        using var part = Stalls.Of("soldier");
        _body?.Advance(seconds);
        if (Shown == SoldierHighlight.Ghost && _started) return;
        float dt = Mathf.Min(seconds * Speed, 2f);
        int steps = Mathf.Max(1, Mathf.CeilToInt(dt / 0.034f));
        // What only he times goes on at the speed of life, and what he does with his hands a little faster when the play is.
        float life = Mathf.Min(seconds, dt) / steps, act = Speed <= 1 ? dt / steps : Mathf.Min(dt, seconds * (1 + (Speed - 1) * 0.35f)) / steps;
        Vector3 from = _fedAt, to = _drivenAt;
        _leapt = _driven && Flat(to - from) > (_drivenMoving ? Mathf.Max(1.2f, 3 * _drivenPace * seconds) : 1);
        if (_leapt) from = to;
        if (_fallen != null)
        {
            // Lying there he costs nothing.
            if (_fallen.Body.Asleep) { Soaks(seconds); return; }
            for (int i = 0; i < steps; i++) Tick(dt / steps, act, life);
            Draw();
            return;
        }

        for (int i = 1; i <= steps && _fallen == null; i++)
        {
            Remember(dt / steps);
            StepBack();
            if (_driven) Drive(from.Lerp(to, i / (float)steps), dt / steps, life);
            Tick(dt / steps, act, life);
            _leapt = false;
        }

        _fedAt = _driven ? _drivenAt : Ground0;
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
            for (int guard = 0; guard < 6000 && !m.Done.Task.IsCompleted; guard++) Tick(1 / 30f, 1 / 30f, 1 / 30f);
            for (int k = 0; k < 20; k++) Tick(1 / 30f, 1 / 30f, 1 / 30f);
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
            for (int guard = 0; guard < 600 && !m.Done.Task.IsCompleted; guard++) Tick(1 / 30f, 1 / 30f, 1 / 30f);
            for (int k = 0; k < 30; k++) Tick(1 / 30f, 1 / 30f, 1 / 30f);
            Draw();
        }

        return m.Done.Task;
    }

    private void Settle()
    {
        if (!IsInsideTree()) return;
        TakeAWay();
        _slow = _pose = Wanted();
        _crouch = Stance == SoldierStance.Crouched ? 1 : 0;
        PlantFeet();
        _feet[0].Pitch = _pose.HeelL; _feet[1].Pitch = _pose.HeelR;
        _started = true;
        Tick(0.0001f, 0.0001f, 0.0001f);
        Draw();
    }

    /// <summary>The same for whoever does something with another man, away from where he stands himself.</summary>
    internal float FloorAt(Vector3 at) => Ground?.Invoke(at) ?? Lie?.Invoke(at) ?? GlobalPosition.Y;

    private float GroundAt(Vector3 at) => Ground?.Invoke(at) ?? GroundBetween(at);

    private float GroundBetween(Vector3 at) => Under(at, _motion is WalkMotion || _driven ? at.Y : GlobalPosition.Y);

    /// <summary>The ground under a boot where that is known: on a slope the two stand at different heights. Past an edge, on a ladder and over something it is his own height.</summary>
    private float Under(Vector3 at, float own) => Lie != null && _motion is not (ClimbMotion or VaultMotion) && Lie(at) is var g && Mathf.Abs(g - own) < 0.45f ? g : own;

    /// <summary>Where an action wants his boots (left, right, and how far the right heel is up) instead of where he stands; gone when it ends.</summary>
    internal (Vector3 Left, Vector3 Right, float Heel)? Brace { get; set; }

    private Vector3 FootSpot(Vector3 foot) => FootSpot(foot, GlobalPosition, Yaw);

    private Vector3 FootSpot(Vector3 foot, Vector3 ground, float yaw)
    {
        Vector3 at = ground + new Basis(Vector3.Up, yaw) * (new Vector3(foot.X, 0, foot.Z) * Scale.X);
        if (Ground != null) at.Y = Ground(at);
        else if ((_motion is Takedown or Soldiers.Struggle or Resisting or PaneBlow or CoreLift) && Brace != null) at.Y = FloorAt(at);
        else at.Y = Under(at, at.Y);
        return at;
    }

    private Pose Wanted()
    {
        Pose still = Idly(StillNow(_leaning ? default : _rest));
        if (_walking <= 0.001f) return still;
        Pose walks = Postures.Walking(Stance == SoldierStance.Crouched, _pace, Mood, _weapon);
        if (_sprint > 0) Postures.Sprinting(ref walks, _sprint * (1 - _crouch));
        return Pose.Lerp(still, walks, _walking * (1 - 0.6f * _arrive));
    }

    private void Tick(float dt, float act, float life)
    {
        _clockOfLife += life;
        if (_dying != null && (_dies -= life) <= 0) Collapses();
        if (_fallen is { } fallen)
        {
            if (fallen.Body.Asleep) return;
            bool done = fallen.Step(this, life);
            fallen.Write(GlobalTransform, Scale.X, _solver);
            if (done) End(fallen);
            return;
        }

        FeelTheWall(life);
        _sprint = Mathf.MoveToward(_sprint, Sprints && _gait.Active ? 1 : 0, life / (Sprints ? 0.30f : 0.45f));
        TakeAWay();
        Idle(life);
        if (_close > 0 && act < dt) act = Mathf.Lerp(act, dt, _close);
        while (_motion == null && _queue.Count > 0)
        {
            _motion = _queue.Dequeue();
            _motion.Begin(this);
            if (_motion is WaitMotion { Done: var done } && _motion.Step(this, 0)) { _motion = null; done.TrySetResult(); }
        }

        Motion? finished = null;
        if (_motion is { } m && m.Step(this, m.Share is { } share ? Mathf.Max(0, share * m.Whole - m.Time) : m.AsInLife ? life : m.OnTheClock ? dt : act)) finished = m;

        if (!_driven && _fallen == null) StandOff(Ground0, 0, dt);
        PutAside();
        LeanOn(dt);
        MindTheWall(dt);
        KeepBehind();

        // Turning: quick to start and gentle to stop; the boots follow by stepping.
        // Going for his target he is as quick as the play; else no quicker than people turn.
        float turns = _target != null || _gait.Active ? dt : act;
        float off = Mathf.AngleDifference(Yaw, WantsYaw), quick = _gait.Active ? 9f : 5.5f, most = _gait.Active || _target != null ? 6.5f : 4.4f;
        (off, most) = TurnsClear(off, most);
        _turnSpeed = Mathf.MoveToward(_turnSpeed, Mathf.Clamp(off * quick, -most, most), (_gait.Active || _target != null ? 45 : 24) * turns);
        if (_fallen == null) Yaw += Mathf.Abs(_turnSpeed * turns) > Mathf.Abs(off) ? off : _turnSpeed * turns;

        _walking = Mathf.MoveToward(_walking, _gait.Active ? 1 : 0, act / (_gait.Active ? 0.24f : 0.36f));
        float low = Stance == SoldierStance.Crouched ? 1 : 0;
        if (low != _crouchedBy) { _crouchedBy = low; _down = 0; }
        _crouch = Mathf.MoveToward(_crouch, low, act / 0.45f);

        Vector3 aim = Vector3.Forward;
        if (_target is { } target)
        {
            Vector3 pocket = _solver.ChestFrame.Origin == Vector3.Zero ? new Vector3(0, Stance == SoldierStance.Crouched ? 1.0f : 1.45f, 0) : _solver.ChestFrame * _solver.ButtAt + Vector3.Up * (_weapon.Muzzle.Y - _weapon.Butt.Y);
            aim = (ToLocal(target) - pocket).Normalized();
            _aimUp = Mathf.Clamp(Mathf.RadToDeg(Mathf.Asin(aim.Y)), -60, 65);
        }

        float k = 1 - Mathf.Exp(-(_target != null ? dt : act) / (_target != null ? 0.075f : 0.095f));
        Pose want = Wanted();
        _slow = Pose.Lerp(_slow, want, k); _will = want;
        _pose = Pose.Lerp(_pose, _slow, k);
        Pose p = _pose;

        if (_fallen == null) Live(ref p, life);
        if (_fallen == null) CoverLife(ref p, life);
        if (_fallen == null) Moments(ref p, life);
        if (_fallen == null) Laden(ref p, life);
        if (_motion is { } now) now.Shape(this, ref p);
        TurnAShoulder(ref p);
        Curb(ref p, dt);
        GuardWeapon(ref p, dt);
        (_motion as DoorHand)?.Keeps(ref p);
        (_motion as Reloading)?.Keeps(ref p);
        LeanPose(ref p);
        Pose calm = p;
        Springs(ref p, act, life);
        Spare(calm, ref p, life);
        Steadies(ref p, life);

        if (!_gait.Active && _fallen == null)
        {
            float hurry = 1 + Mathf.Min(Mathf.Abs(_turnSpeed) * 0.25f, 1.2f);
            if (_motion == null) Brace = null;
            Pose legs = _pose;
            if (_lean is { } lean) LeanLegs(ref legs, lean, Leaning && _next == null ? 1 : _target == null ? 0 : Ease(_out));
            Vector3 reel = Reel;
            if (reel != Vector3.Zero)
            {
                // Whichever boot is on that side goes first, and further.
                bool left = reel.X < 0;
                legs.FootL += reel * (left ? 1.25f : 0.7f); legs.FootR += reel * (left ? 0.7f : 1.25f);
                hurry *= 1.5f;
            }

            if (_watches > 0.5f && _close <= 0 && _watching is { } about) { legs.FootL += about.Feet.Left; legs.FootR += about.Feet.Right; }
            (Vector3 l, Vector3 r, float heel) = Brace ?? (legs.FootL, legs.FootR, legs.HeelR);
            hurry *= LeanHurry;
            (Vector3 ground, float faces, int leads) = Brace == null ? WillBe() : (GlobalPosition, Yaw, -1);
            float yawL = faces + Mathf.DegToRad(l.Y), yawR = faces + Mathf.DegToRad(r.Y);
            _feet.Stand(_target != null || Leaning ? dt : act, Footing(FootSpot(l, ground, faces) + LeanLag(0), yawL), yawL, legs.HeelL, Footing(FootSpot(r, ground, faces) + LeanLag(1), yawR), yawR, heel, hurry, leads);
        }

        if (Instant) _solver.Forget();
        _solver.Pace(life, Mathf.Max(life, dt));
        _firing = Mathf.Max(0, _firing - life);
        _solver.Press = Mathf.MoveToward(_solver.Press, _firing > 0 ? 1 : 0, life / (_firing > 0 ? 0.09f : 0.2f));
        // Hips that a boot left behind has pulled down come up again when it is off the ground, and do not spring.
        _sags = Mathf.Max(0, _sags - 1.3f * dt); p.Pelvis.Y -= _sags;
        // Nobody has his weight on a knee whose boot is in the air.
        if (_feet[0].Moving) p.DownL = 0;
        if (_feet[1].Moving) p.DownR = 0;
        _solver.Lifts = Lift == null || _close <= 0 && !Seated || _fallen != null ? null : _lifted ??= Lifted;
        _solver.Solve(p, Boot(0), Boot(1), _weapon, aim, _kick);
        _sags = _motion?.Share == null ? Mathf.Min(0.2f, _sags + _solver.Pulled) : 0;
        if (Squeeze()) _solver.Solve(p, Boot(0), Boot(1), _weapon, aim, _kick);
        KeepsOff(p, aim, dt);
        _solver.Settle();
        (_motion as CoreLift)?.Places(this);
        if (Changes.Out)
        {
            // Called off half way: nobody goes on without one.
            if (_motion is not (Reloading or Clip { Reloads: true })) Changes.Seats();
            else Changes.Places(_solver.Gun, LeftPalm, GlobalTransform, dt);
        }
        _shown = p;

        if (finished == null) return;
        if (_motion == finished) _motion = null;
        finished.End(this);
        finished.Done.TrySetResult();
    }

    private float _sags;

    private FootState Boot(int side)
    {
        ref Feet.Boot b = ref _feet[side];
        return new FootState { Ball = ToLocal(b.At), Yaw = Mathf.RadToDeg(Mathf.AngleDifference(Yaw, b.Yaw)), Pitch = b.Pitch, Flat = b.Flat, Leans = Leans(b.At) };
    }

    /// <summary>The lean of the ground under a boot, in his space.</summary>
    private Quaternion? Leans(Vector3 at)
    {
        if (Lie == null || _motion is ClimbMotion or VaultMotion || _fallen != null) return null;
        const float by = 0.11f;
        float own = GlobalPosition.Y;
        Vector3 normal = new Vector3(Under(at - new Vector3(by, 0, 0), own) - Under(at + new Vector3(by, 0, 0), own), 2 * by, Under(at - new Vector3(0, 0, by), own) - Under(at + new Vector3(0, 0, by), own)).Normalized();
        if (normal.Y > 0.9997f) return null;
        Vector3 up = new Basis(Vector3.Up, Yaw).Inverse() * normal;
        float lean = Mathf.Min(Mathf.Acos(normal.Y), 0.5f);
        return new Quaternion(Vector3.Up.Cross(up).Normalized(), lean);
    }

    /// <summary>For checks: the joints of his body and points along the weapon, in the world.</summary>
    public IEnumerable<(string Part, Vector3 At)> Outline()
    {
        for (int i = 0; i < Rig.Count; i++) yield return (Rig.Names[i], ToGlobal(_solver.Joints[i]));
        yield return ("Eye", EyePosition);
        for (int i = 0; i <= 6; i++) yield return ("Weapon", ToGlobal(_solver.Gun * (_weapon.Butt with { Y = _weapon.Muzzle.Y }).Lerp(_weapon.Muzzle, i / 6f)));
    }

    /// <summary>For checks: the underside of each boot that bears on the ground, below the joint of the toes, as it is drawn.</summary>
    internal IEnumerable<Vector3> Soles()
    {
        for (int i = 0; i < 2; i++)
        {
            int toes = i == 0 ? Rig.ToesL : Rig.ToesR;
            if (_gait.Active ? !_gait.InAir(i) : !_feet[i].Moving) yield return ToGlobal(_solver.Joints[toes] + _solver.Turns[toes] * new Vector3(0, -Rig.Rest[toes].Y, 0));
        }
    }

    internal float BootYaw(int side) => _feet[side].Yaw;

    internal float Pulled => _solver.Pulled;

    internal string Held() => $"gun {_pose.Gun:0.00} L {_pose.LeftOn:0.00} R {_pose.RightOn:0.00} butted {_pose.Butted:0.00} idles {_idles:0.00} guard {_guard:0.00} walks {_walking:0.00}";

    internal string Mid() => $"down {_crouch:0.00} walks {_walking:0.00} {_gait.Mid} push {_push:0.0} tilt {_tilt:0.0}";

    internal Vector3? Sole(int side)
    {
        if (_gait.InAir(side) || !_gait.Active && _feet[side].Moving || _shown.Loose > 0 || _shown.Real > 0) return null;
        int bone = side == 0 ? Rig.FootL : Rig.FootR;
        return ToGlobal(_solver.Joints[bone] + _solver.Turns[bone] * new Vector3(0, -Rig.AnkleHeight, _feet[side].Pitch >= 0 ? -Rig.BallAhead : Rig.HeelBehind) + (_feet[side].Pitch >= 0 ? Vector3.Zero : Rig.Turn(0, Boot(side).Yaw, 0) * new Vector3(0, 0, -Rig.BallAhead - Rig.HeelBehind)));
    }

    /// <summary>For the demo's checks, in centimetres on the skin as it is drawn.</summary>
    internal string HowHeAims()
    {
        _body!.Write(_solver, _solver.Gun, 0);
        Transform3D gun = _solver.Gun;
        Vector3 eye = _solver.Joints[Rig.Head] + _solver.Turns[Rig.Head] * PoseSolver.Eye, ring = gun * _weapon.RearSight, back = (ring - gun * _weapon.FrontSight).Normalized();
        float relief = (eye - ring).Dot(back), off = (eye - ring - back * relief).Length();
        float? gap = Fit.Of(_body.Figure)?.About(gun * _weapon.Butt, 0.30f).Gap(gun, _weapon);
        float cheek = Fit.Of(_body.Face)?.Near(_body.Gun.Mesh, gun, at => at.Z > 0.02f && at.Y > 0.02f, bone => bone.Contains("head")) ?? 9;
        Vector3 neck = _solver.Turns[Rig.Chest].Transposed() * _solver.Turns[Rig.Neck] * Vector3.Up;
        return $"aiming {_pose.Aiming:0.00}  eye off the line {off * 100:0.00} cm, {relief * 100:0.0} behind the ring; butt off the shoulder {(gap ?? 9) * 100:0.0} cm (weapon gave way {_solver.Short * 100:0.0}); cheek to stock {cheek * 100:0.0} cm; neck bent {Mathf.RadToDeg(neck.AngleTo(Vector3.Up)):0}; pocket {_solver.ButtAt}";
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

    private void Draw()
    {
        Soaks((float)GetProcessDeltaTime());
        using var part = Stalls.Of("soldier.draw");
        if (_body is { } body && Lie is { } lie && (_lay is not { } was || was.Origin.DistanceSquaredTo(GlobalPosition) > 0.002f || was.Basis.Z.Dot(GlobalBasis.Z) < 0.995f))
        {
            _lay = GlobalTransform;
            Vector3 at = GlobalPosition, x = GlobalBasis.X.Normalized() * 0.6f, z = GlobalBasis.Z.Normalized() * 0.6f;
            body.Slope = new Vector2(lie(at + x) - lie(at - x), lie(at + z) - lie(at - z)).Clamp(-0.9f, 0.9f) / 1.2f;
        }
        _body?.Write(_solver, _solver.Gun, (FloorHeight - GlobalPosition.Y) / Scale.Y);
    }

    /// <summary>The floor under him in the world: where he stands, or the ground below a ladder or a leap.</summary>
    private float FloorHeight => Ground?.Invoke(GlobalPosition) ?? GlobalPosition.Y;
}

using System;
using System.Linq;
using Godot;

namespace Hexcom.Game.Soldiers;

// Close to something solid. The places he is sent to are nearer to walls than a man with a rifle is wide, so he is drawn a little to the side of
// them: walking he bends round what is nearer than a shoulder, standing or kneeling he settles off it and carries himself so that nothing of him is
// in it. The place he belongs to stays the one he was given; what is added to it is only ever in the picture.
public partial class Soldier
{
    /// <summary>How he keeps himself out of the way of what he stands beside.</summary>
    /// <param name="Aside">What he stands off his place, in the world.</param>
    /// <param name="Mirror">The right leg in front instead of the left, and kneeling the left knee down.</param>
    /// <param name="Upright">The weapon held close and down across him, where he would else have it in the wall; <paramref name="High"/>: upright.</param>
    /// <param name="Twist">Degrees his body is turned to his left of where he looks: a side to the wall.</param>
    /// <param name="Back">How far the boots are drawn in under him.</param>
    /// <param name="Rise">How much higher he kneels to take aim over what the barrel would else be in.</param>
    private readonly record struct Rest(Vector3 Aside, bool Mirror, bool Upright, float Twist, float Back, float Rise, bool High);

    private const float WalkRoom = 0.50f, BootRoom = 0.13f;

    private Rest _rest;
    private (Vector3 At, float Yaw, SoldierStance Stance, SoldierMood Mood, bool Aims) _restedFor = (Vector3.Inf, 0, 0, 0, false);
    private Vector3 _aside, _asideWanted, _asideIn, _squeeze;
    private float _stood, _probed, _guard, _guardAgain, _curbed;
    private bool _guarded, _fresh;

    /// <summary>
    /// How deep a place is in anything he cannot be drawn in, fences and panes included, which <see cref="Solid"/> leaves out because he can lean and
    /// shoot past those.
    /// </summary>
    public Func<Vector3, float>? Barrier { get; set; }

    /// <summary>Where to, from a place on the ground, for this much room all round; never further than he may stand off it.</summary>
    public Func<Vector3, float, Vector3>? Away { get; set; }

    /// <summary>What he gives way to another man, in the world; which shoulder he turns, 1 to his left; and how high whoever lies on his way makes him step.</summary>
    public Vector3 Berth { get; set; }
    public float Edge { get; set; }
    public float StepsHigh { get; set; }

    /// <summary>How near before his face somebody stands, 0 to 1.</summary>
    public float Crowded { get; set; }

    /// <summary>How deep a place is in another man, and a place for a boot beside whoever lies there.</summary>
    public Func<Vector3, float>? Others { get; set; }
    public IUnderfoot? Fallen { get => _feet.Fallen; set => _feet.Fallen = value; }

    internal bool Levels => _target != null;
    internal (Vector3 Hips, Vector3 Neck, Vector3 Eye) Trunk => (GlobalTransform * _solver.Joints[Rig.Pelvis], GlobalTransform * _solver.Joints[Rig.Neck], EyePosition);
    internal Vector3 OffPlace => _asideWanted == Vector3.Zero ? Vector3.Zero : _asideWanted - Berth;
    internal (Vector3 Butt, Vector3 Muzzle) Barrel => (GlobalTransform * (_solver.Gun * _weapon.Butt), GlobalTransform * (_solver.Gun * _weapon.Muzzle));

    /// <summary>He makes himself narrow for another: his chest away from him, his weapon up against himself.</summary>
    private void TurnAShoulder(ref Pose p)
    {
        if (_fallen != null || _motion?.Share != null || Seated) return;
        if (Crowded > 0.01f && !Leaning)
        {
            // Somebody right in his face: he leans into nothing, but back from him.
            float back = Ease(Crowded) * Mathf.Lerp(0.4f, 1, Mathf.Clamp(p.Aiming, 0, 1));
            p.Chest.X -= 26 * back; p.Hip.X -= 9 * back; p.Pelvis.Z += 0.10f * back;
            if (_target != null && p.Aiming > 0.5f) p.Shoulder(_weapon, 0, _aimUp);
        }

        if (Mathf.Abs(Edge) < 0.01f) return;
        float much = _target != null || Leaning ? 0.3f : 1, turn = Edge * much * (_gait.Active ? 42 : 34);
        p.Chest.Y += turn; p.Hip.Y += turn * 0.4f;
    }

    /// <summary>What he is drawn off the place he belongs to, leaning not counted.</summary>
    internal Vector3 Aside => _asideIn;

    /// <summary>Moves towards where he should stand off his place: with the ground covered when he walks, in a third of a second when he stands.</summary>
    private void StandOff(Vector3 ground, float covered, float dt)
    {
        // Two who have hold of each other make no room for each other, and who works at something stays where he is to it.
        if (_motion is Takedown { Begun: true } or Soldiers.Struggle { Begun: true } or Resisting or PaneBlow { Begun: true } or CoreLift { Begun: true } or DoorHand || _taken) { _drift = Vector3.Zero; return; }
        if (Away == null) { _asideWanted = Berth; }
        else if (_motion is VaultMotion over) { _aside += (over.Off(Away) - _aside).LimitLength(2.5f * dt); return; }
        else if (_motion is ClimbMotion) _asideWanted = Vector3.Zero;
        else if (_gait.Active || covered > 0)
        {
            // With his shoulder turned all the way he is between a friend and a wall: kept as far from it as else he was pushed back out of the door frame.
            float room = Mathf.Lerp(WalkRoom, 0.14f, Mathf.Min(1, Mathf.Abs(Edge)));
            if (_nears && _hold is { } hold && covered > 0)
            {
                // To his place behind it by and by, all the way there: taken at once it threw his body forward, and his boots stayed behind.
                _asideWanted = hold.Aside;
                _drift = (hold.Aside - _aside) / Mathf.Max(_stillTo + covered, 0.25f);
                _aside += _drift * covered;
                return;
            }

            if (_arrive > 0 && _hold is { } held) _asideWanted = held.Aside;
            else if (covered > 0 && _drivenDir.LengthSquared() > 0.5f) { if (Drift(ground + Berth, room, covered)) return; }
            if (_arrive <= 0 || _hold == null) _asideWanted = Away(ground + Berth, room) + Berth;
        }
        // Making room for somebody he does not stand as he would for himself: that drew him back into the way.
        else if (_lean == null) _asideWanted = _seat != null ? Vector3.Zero : Berth.LengthSquared() > 0.02f ? Berth : _rest.Aside + Given;
        float k = covered > 0 ? 1 - Mathf.Exp(-covered / 0.14f) : 1 - Mathf.Exp(-dt / 0.13f);
        Vector3 step = (_asideWanted - _aside) * k;
        float most = Mathf.Max(covered * 0.7f, (Berth.LengthSquared() > 0.02f ? 1.4f : 0.9f) * dt);
        _aside += step.LimitLength(most);
        _drift = covered > 1e-5f ? step.LimitLength(most) / covered : Vector3.Zero;
    }

    /// <summary>What he makes room by, but not into what he is behind.</summary>
    private Vector3 Given => _hold is { } hold && hold.Of.Kind != CoverKind.None ? Berth - hold.Wall * Mathf.Max(0, Berth.Dot(hold.Wall)) : Berth;

    /// <summary>
    /// Going past something he keeps off it to the side only, sets about it a step before he is there and does it by and by: thrown out by every corner,
    /// forward as well as aside, he went half as fast again past a crate and then half as fast.
    /// </summary>
    /// <returns>False where there is no more room than he needs: there he has to go as it lets him, and at once.</returns>
    private bool Drift(Vector3 ground, float room, float covered)
    {
        if (Away!(ground - Berth + _aside, 0.30f).LengthSquared() > 1e-4f) return false;
        Vector3 side = _drivenDir.Cross(Vector3.Up).Normalized();
        float now = Off(ground), want = now;
        for (int i = 1; i <= 3; i++)
        {
            float ahead = i * 0.22f, soon = Off(OnTrail(ahead) + Berth + _drivenDir * Mathf.Max(0, ahead - _behind)) * (1 - ahead / 0.88f);
            if (Mathf.Abs(soon) > Mathf.Abs(want) && soon * now >= 0) want = soon;
        }

        // Another man he gives way to with what lies across his way: to be thrown forward and back by him would be the same unevenness.
        float by = Berth.Dot(side);
        _asideWanted = side * (want + by) + (Berth - side * by) * 0.25f;
        // Past another man he has to be out of the way in time; back again there is no hurry.
        bool man = Berth.LengthSquared() > 1e-4f && _asideWanted.LengthSquared() > _aside.LengthSquared();
        float most = man ? Mathf.Lerp(0.5f, 1.1f, Mathf.Min(1, Mathf.Abs(Edge) * 2)) : 0.35f;
        Vector3 goes = ((_asideWanted - _aside) / 0.22f).LimitLength(most);
        // What lay across his way lies along it when he has turned: that he makes good so slowly that he goes no faster or slower for it.
        float on = goes.Dot(_drivenDir);
        if (!man) goes -= _drivenDir * (on - Mathf.Clamp(on, -0.10f, 0.10f));
        _drift = _drift.MoveToward(goes, (man ? 8 : 2.5f) * covered);
        _aside += _drift * covered;
        return true;

        float Off(Vector3 at)
        {
            float off = 0;
            for (int turn = 0; turn < 2; turn++) off += Away!(at + side * off, room).Dot(side);
            return Mathf.Clamp(off, -0.25f, 0.25f);
        }
    }

    /// <summary>How he moves aside, metres for each that he goes.</summary>
    private Vector3 _drift;

    /// <summary>Puts what he stands off into where he is drawn. Leaning out it goes as he gets there: the lean is reckoned from his place.</summary>
    private void PutAside()
    {
        float left = _lean == null ? 1 : 1 - Ease(Mathf.Clamp((_out - 0.42f) / 0.58f, 0, 1));
        Vector3 now = (_aside + _squeeze) * left + _offBy, from = GlobalPosition - _asideIn;
        // Beside his place on a slope he stands higher or lower.
        now.Y = Under(from + now, from.Y) - Under(from, from.Y);
        GlobalPosition += now - _asideIn;
        _asideIn = now;
    }

    /// <summary>Decides, when he has come to a stand or something about him has changed, how he is to stand there.</summary>
    private void MindTheWall(float dt)
    {
        if (Barrier == null || _fallen != null || _motion?.Share != null) return;
        if (_gait.Active)
        {
            _stood = 0; _fresh = false; _rest = default; _restedFor.At = Vector3.Inf;
            return;
        }

        if (((_stood += dt) < 0.04f || Leaning) && !_fresh) return;
        Vector3 at = Ground0;
        bool aims = _target != null;
        if (_cover != null && !aims)
        {
            Holds(at);
            _rest = new Rest { Aside = _hold!.Aside };
            _restedFor.At = Vector3.Inf;
            if (_fresh) Freshly();
            return;
        }

        if (at.DistanceTo(_restedFor.At) < 0.03f && Mathf.Abs(Mathf.AngleDifference(WantsYaw, _restedFor.Yaw)) < 0.12f
            && _restedFor.Stance == Stance && _restedFor.Mood == Mood && _restedFor.Aims == aims && _lying == (Fallen?.Count ?? 0)) return;
        if ((_probed -= dt) > 0 && !_fresh) return;
        _probed = 0.12f;
        _restedFor = (at, WantsYaw, Stance, Mood, aims);
        _lying = Fallen?.Count ?? 0;
        _rest = PlanRest(at, aims);
        if (!_fresh) return;

        Freshly();
    }

    /// <summary>Just put there: he stands like that already.</summary>
    private void Freshly()
    {
        _fresh = false;
        _aside = _asideWanted = _rest.Aside;
        PutAside();
        _slow = _pose = Wanted();
        _feet.Put(0, Footing(FootSpot(_pose.FootL), Yaw + Mathf.DegToRad(_pose.FootL.Y)), Yaw + Mathf.DegToRad(_pose.FootL.Y));
        _feet.Put(1, Footing(FootSpot(_pose.FootR), Yaw + Mathf.DegToRad(_pose.FootR.Y)), Yaw + Mathf.DegToRad(_pose.FootR.Y));
    }

    /// <summary>The easiest way of standing at a place that keeps him clear: one thing after another is tried on him, and what helps is kept.</summary>
    private Rest PlanRest(Vector3 at, bool aims)
    {
        using var part = Stalls.Of("soldier.rest");
        Rest best = new() { Aside = Away?.Invoke(at, 0.46f) ?? Vector3.Zero };
        float least = Tried(best, at, aims);
        if (least < 0.004f) return best;
        for (int round = 0; round < 2; round++)
        {
            float before = least;
            for (int i = 0; i < 4; i++) Try(best with { Aside = Away?.Invoke(at, 0.32f + 0.11f * i) ?? Vector3.Zero });
            if (!aims) { Try(best with { Upright = !best.Upright, High = false }); Try(best with { Upright = true, High = true }); }
            Try(best with { Mirror = !best.Mirror });
            Try(best with { Back = best.Back > 0 ? 0 : 0.14f });
            if (aims)
                for (int i = 1; i <= 4; i++) Try(best with { Rise = i * 0.07f });
            else
                for (int i = -2; i <= 2; i++) { Try(best with { Twist = i * 32 }); Try(best with { Twist = i * 32, Mirror = !best.Mirror }); }
            if (least < 0.02f || before - least < 0.005f) break;
        }

        // Somebody lies there: a place beside him, as near as may be, and the best way of standing at it.
        if (least > 0.02f && Fallen is { } fallen && fallen.Near(at))
            for (int round = 0; round < 3; round++)
            {
                Rest first = best;
                for (int i = 0; i < 16; i++) Try(first with { Aside = first.Aside + new Vector3(Mathf.Cos(i * Mathf.Tau / 8), 0, Mathf.Sin(i * Mathf.Tau / 8)) * (round == 1 ? i < 8 ? 0.10f : 0.42f : i < 8 ? 0.16f : 0.30f) });
                Try(best with { Mirror = !best.Mirror });
                if (!aims) for (int i = -2; i <= 2; i++) Try(best with { Twist = i * 32 });
                if (least < 0.02f) break;
            }

        return best;

        void Try(Rest rest)
        {
            float bad = Tried(rest, at, aims);
            if (bad >= least - 1e-4f || rest.Aside.Length() > 0.55f) return;
            (best, least) = (rest, bad);
        }
    }

    /// <summary>How badly he would stand there like that: what of him is in something or closer to it than it is thick, and what it costs in ease.</summary>
    private float Tried(Rest rest, Vector3 at, bool aims)
    {
        Pose p = Still(rest);
        var frame = new Transform3D(new Basis(Vector3.Up, WantsYaw).Scaled(Scale), at + rest.Aside);
        _trial.Solve(p, On(p.FootL, p.HeelL), On(p.FootR, p.HeelR), _weapon, Vector3.Forward, Vector3.Zero);
        float sum = (rest.Mirror ? 0.004f : 0) + (rest.Upright ? rest.High ? 0.025f : 0.012f : 0) + Mathf.Abs(rest.Twist) * 0.0004f + rest.Back * 0.03f + rest.Rise * 0.05f;
        for (int i = 0; i < Rig.Count; i++)
        {
            float deep = Barrier!(frame * _trial.Joints[i]) + (i <= Rig.Head ? 0.12f : i is Rig.FingersL or Rig.FingersR ? 0.03f : 0.06f);
            if (deep > 0) sum += deep * (i <= Rig.Head ? 2 : 1);
        }

        if (Fallen is { } fallen && fallen.Near(frame.Origin))
        {
            sum += rest.Aside.Length() * 0.05f;
            foreach (int i in LowParts)
                if (fallen.In(frame * _trial.Joints[i]) + (i is Rig.ToesL or Rig.ToesR ? 0.03f : 0.05f) is > 0 and var deep) sum += deep * 2;
            // A leg put out to the side so as to miss him looks as if it had been.
            sum += Footing(frame * (p.FootL with { Y = 0 }), WantsYaw + Mathf.DegToRad(p.FootL.Y)).DistanceTo(Spared(frame * (p.FootL with { Y = 0 }))) * 0.25f
                + Footing(frame * (p.FootR with { Y = 0 }), WantsYaw + Mathf.DegToRad(p.FootR.Y)).DistanceTo(Spared(frame * (p.FootR with { Y = 0 }))) * 0.25f;
        }

        // Taking aim he may have the barrel through a fence or a broken pane.
        Func<Vector3, float> stops = aims ? Solid ?? Barrier! : Barrier!;
        for (int i = 0; i <= 6; i++)
        {
            float deep = stops(frame * (_trial.Gun * (_weapon.Butt with { Y = _weapon.Muzzle.Y }).Lerp(_weapon.Muzzle, i / 6f))) + 0.06f;
            if (deep > 0) sum += deep;
        }

        return sum;

        FootState On(Vector3 foot, float heel) => new()
        {
            Ball = frame.AffineInverse() * Footing(frame * new Vector3(foot.X, 0, foot.Z), WantsYaw + Mathf.DegToRad(foot.Y)), Yaw = foot.Y, Pitch = heel,
        };
    }

    private int _lying;
    private static readonly int[] LowParts = { Rig.ShinL, Rig.ShinR, Rig.FootL, Rig.FootR, Rig.ToesL, Rig.ToesR };

    /// <summary>A place for a boot, moved off what it would be standing in.</summary>
    private Vector3 Footing(Vector3 boot, float yaw) => Fallen is { } fallen ? fallen.Beside(Spared(boot), yaw) : Spared(boot);

    /// <summary>The same for walls only.</summary>
    private Vector3 Spared(Vector3 boot) => Away == null ? boot : boot + Away(boot, BootRoom);

    private Pose _still;
    private (Rest, int, float, SoldierStance, SoldierMood, bool, Hold?)? _stillFor;

    /// <summary>The same, worked out only when something about it has changed.</summary>
    private Pose StillNow(Rest rest)
    {
        if (_target != null) return Still(rest);
        var now = (rest, Way, _here, Stance, Mood, _leaning || _lean != null, _hold);
        if (_stillFor != now) (_still, _stillFor) = (Still(rest), now);
        return _still;
    }

    /// <summary>His posture at rest or taking aim, as he keeps it where he is.</summary>
    private Pose Still(Rest rest)
    {
        if (_hold is { } hold && _target == null) return Held(hold);
        bool down = Stance == SoldierStance.Crouched;
        Pose p = _target != null ? Postures.Aiming(down, _aimUp, _weapon) : down ? Postures.Crouched(Carriage, _weapon) : Postures.Standing(Carriage, _weapon);
        if (!_leaning && _lean == null && Way < Ways.HowMany(down) && (down || Carriage != SoldierMood.Relaxed)) Ways.Take(ref p, Way, down, _weapon, _target != null, Carriage == SoldierMood.Relaxed, Carriage == SoldierMood.Combat);
        if (_target == null) Own(ref p, down);
        if (rest.Back > 0) { p.FootL.Z += rest.Back; p.FootR.Z -= down ? 0 : rest.Back * 0.3f; }
        p.Pelvis.Y += rest.Rise;
        if (rest.Mirror) SwapLegs(ref p);
        if (rest.Upright && _target == null) { if (rest.High) HoldUpright(ref p); else HoldLow(ref p); }
        if (rest.Twist == 0) return p;

        // Everything turns with him but where he looks.
        float turn = Mathf.DegToRad(rest.Twist);
        p.Hip.Y += rest.Twist; p.Chest.Y += rest.Twist;
        p.Pelvis = p.Pelvis.Rotated(Vector3.Up, turn);
        p.KneeL = p.KneeL.Rotated(Vector3.Up, turn); p.KneeR = p.KneeR.Rotated(Vector3.Up, turn);
        p.FootL = Turned(p.FootL); p.FootR = Turned(p.FootR);
        return p;

        Vector3 Turned(Vector3 foot)
        {
            Vector3 at = new Vector3(foot.X, 0, foot.Z).Rotated(Vector3.Up, turn);
            return new Vector3(at.X, foot.Y + rest.Twist, at.Z);
        }
    }

    /// <summary>
    /// Whatever he is at, a weapon that is about to come into something is lifted upright until it is past it. Looked for a moment ahead, so that it is
    /// up in time.
    /// </summary>
    private void GuardWeapon(ref Pose p, float dt)
    {
        _shot -= dt;
        PullIn(ref p, dt);
        // Getting up from a table, or down behind it, what counts is where he will have it: when it is in there it is too late.
        bool comes = _motion == null && !_gait.Active && (_pose.Gun.DistanceSquaredTo(_will.Gun) > 4e-4f || _pose.Pelvis.Y > _will.Pelvis.Y + 0.02f), rises = comes && Mood != SoldierMood.Relaxed && _will.RightOn > 0.5f;
        if (Barrier == null || _fallen != null || _motion is PaneBlow || _motion?.Share != null || Leaning || Seated && Mood == SoldierMood.Relaxed || !rises && (p.Slung > 0.05f || p.RightOn < 0.5f && p.LeftOn < 0.5f)
            || Behind && _keeps > 0.8f && _hold!.Of.Kind != CoverKind.None || (p.Aiming > 0.05f || _short > 0) && _target != null && Mathf.Abs(Mathf.AngleDifference(Yaw, WantsYaw)) < 0.15f && !WaitsForRoom(p))
        {
            _guard = Mathf.MoveToward(_guard, 0, dt / 0.15f);
            if (_guard <= 0 || _fallen != null) return;
        }
        else
        {
            // Standing quietly nothing about it changes from one frame to the next.
            bool quiet = !comes && !_gait.Active && _aside.DistanceSquaredTo(_asideWanted) < 1e-4f && Edge == 0 && (Others == null || Others(GlobalPosition + Vector3.Up) <= -0.59f && Others(GlobalPosition + Vector3.Up - GlobalBasis.Z * 0.5f) <= -0.59f) && _motion == null && _stood > 0.7f && Mathf.Abs(_turnSpeed) < 0.01f;
            if (!quiet || (_guardAgain -= dt) <= 0)
            {
                _guardAgain = 0.15f;
                _guarded = Mathf.Abs(Edge) > 0.35f && _target == null || InTheWay(p) || Hemmed || comes && InTheWay(_will);
            }

            _guard = Mathf.MoveToward(_guard, _guarded ? 1 : 0, dt / (_guarded ? 0.16f : 0.35f));
        }

        if (_guard <= 0) return;
        Pose q = p;
        q.Aiming = 0;
        (float right, float left) = (q.RightOn, q.LeftOn);
        HoldLow(ref q, Crowded);
        // Something low stands there: upright then.
        if (_guarded && (_highAgain -= dt) <= 0)
        {
            _highAgain = 0.15f;
            Pose up = p;
            up.Aiming = 0; HoldUpright(ref up);
            // Turning on the spot he keeps it down across him: the muzzle goes up before his face only for what it would really swing through.
            // Standing there with room all round he takes it down too.
            _high = Hemmed && (_gait.Active || _arrive > 0.04f && (_stood < 0.5f || _hold?.Of.Kind != CoverKind.None || Swings(q, true)) || Swings(q)) || Barrier != null && Held(q, false) is > -0.04f and var low && Held(up, true) < low - (_high ? 0 : 0.03f);
        }

        if (_guard < 0.1f && Hemmed && _high) _highs = 1;
        float Held(in Pose now, bool up)
        {
            float deep = Blocked(now);
            if (_motion != null || _gait.Active || _pose.Pelvis.Y <= _will.Pelvis.Y + 0.02f) return deep;
            Pose then = _will; then.Aiming = 0;
            if (up) HoldUpright(ref then); else HoldLow(ref then, 0);
            return Mathf.Max(deep, Blocked(then));
        }

        _highs = Mathf.MoveToward(_highs, _high ? 1 : 0, dt / 0.25f);
        if (_highs > 0) { Pose up = q; HoldUpright(ref up); q = Pose.Lerp(q, up, Ease(_highs)); }
        // The hand that has something else to do goes on with it.
        (q.RightOn, q.LeftOn) = (right, left);
        p = Pose.Lerp(p, q, Ease(_guard));
        // Going past a friend shoulder to shoulder, his elbows stand out a hand's breadth further than his shoulder: then straight down with them.
        if (Mathf.Abs(Edge) > 0.35f && _target == null)
        {
            float down = Ease(Mathf.Min(1, (Mathf.Abs(Edge) - 0.35f) / 0.4f)) * Ease(_guard);
            p.RightElbow = p.RightElbow.Lerp(new(0, -1, -0.12f), down); p.LeftElbow = p.LeftElbow.Lerp(new(0, -1, -0.12f), down);
        }
    }

    /// <summary>He turns, or comes to a stand, with something at his shoulder.</summary>
    private bool Hemmed => _beside is { } wall && Flat(GlobalPosition - wall.At) < 2.2f && (Mathf.Abs(Mathf.AngleDifference(Yaw, WantsYaw)) > 0.35f || _arrive > 0.04f || _gait.Active && _nears && Flat(GlobalPosition - wall.At) < 1.45f);

    private float _shot, _short, _highAgain, _highs;
    private bool _high;

    /// <summary>For checks: how he carries his weapon for want of room.</summary>
    internal string Room => $", raised {_guard:0.0} short {_short:0.0} crowded {Crowded:0.0}{(_shot > 0 ? $" shoots {_shot:0.0}" : "")}{(_target != null ? " on target" : "")}{(Leaning ? " leans" : "")}{(Seated ? " sits" : "")} {Doing}, muzzle {(Others is { } o ? o(Barrel.Muzzle) : 0) * 100:0} middle {(Others is { } m ? m(Barrel.Muzzle.Lerp(Barrel.Butt, 0.4f)) : 0) * 100:0} [{HowHeHolds} {Gives} out {_out:0.00}{(_lean is { } l ? $" eye {l.Eye - Post:0.00} shift {l.Shift:0.00} rise {l.Rise:0.00}" : "")}]";

    /// <summary>For checks: each boot, whether it is in the air, how deep in one who lies there, and how far it would have to go to be beside him.</summary>
    internal string Boots() => string.Join("; ", new[] { 0, 1 }.Select(i =>
    {
        Vector3 at = _feet[i].At;
        return $"{(i == 0 ? "L" : "R")} {(_gait.Active ? _gait.InAir(i) ? "air" : "down" : _feet[i].Moving ? "steps" : "stands")} {at.X:0.00},{at.Y:0.00},{at.Z:0.00} in {(Fallen?.In(at) ?? 0) * 100:0} beside {(Fallen?.Beside(at, _feet[i].Yaw).DistanceTo(at) ?? 0) * 100:0}";
    })) + $" high {StepsHigh:0.00} rest {_rest.Aside.Length() * 100:0} {_rest.Twist:0}{(_rest.Mirror ? " mirror" : "")}";

    internal bool WillShoot(float seconds) { _shot = seconds; return _guard > 0.1f; }


    /// <summary>He does not bring his barrel down through somebody, nor into the chest of whoever stands right before him: he holds it up until there is room, or until he shoots.</summary>
    private bool WaitsForRoom(in Pose p) => _shot <= 0 && Reaches(p);

    /// <summary>With somebody nearer than his barrel is long he shoots with the weapon pulled in under his arm.</summary>
    private void PullIn(ref Pose p, float dt)
    {
        bool aims = Others != null && _target != null && p.Aiming > 0.05f && _fallen == null && !Seated && _motion?.Share == null;
        // Not aiming, and his barrel would lie across somebody close to him: close across his body with it, muzzle down, until there is room again.
        bool across = !aims && _fallen == null && (_motion is null or Resisting or Soldiers.Struggle) && !_gait.Active && p.RightOn > 0.5f && Others != null && Reaches(p, _ports > 0 ? 0.24f : 0.17f);
        // Not where a bench or a wall is in the way of that.
        if (across)
        {
            Pose low = p;
            HoldLow(ref low);
            low.RightOn = low.LeftOn = 1;
            across = !InTheWay(low);
        }

        _ports = Mathf.MoveToward(_ports, across ? 1 : 0, dt / (across ? 0.16f : 0.4f));
        if (_ports > 0)
        {
            Pose up = p;
            up.Aiming = 0;
            HoldLow(ref up);
            up.RightOn = up.LeftOn = 1; up.LeftSlide = Vector3.Zero;
            p = Pose.Lerp(p, up, Ease(_ports));
        }

        if (!aims && _short <= 0) return;
        _short = Mathf.MoveToward(_short, aims && Reaches(p) ? 1 : 0, dt / (aims && _short < 1 && Reaches(p) ? 0.14f : 0.35f));
        if (_short <= 0) return;
        Pose q = p;
        Vector3 to = _target is { } target ? ToLocal(target) : Vector3.Forward;
        // The nearer, the further back: along his ribs in the end.
        q.Hold(new Vector3(0.15f, -0.25f, 0.02f).Lerp(new(0.215f, -0.32f, 0.22f), Ease(Crowded)), Mathf.Clamp(Mathf.RadToDeg(Mathf.Atan2(-to.X, -to.Z)), -40, 40), Mathf.Clamp(_aimUp, -30, 30));
        q.RightElbow = new(0.30f, -0.6f, 0.8f); q.LeftElbow = new(-0.35f, -1, 0.05f);
        // So far back his left hand does not reach it: he keeps it before his chest, between himself and the other.
        if (Crowded > 0.35f)
        {
            q.Left(new(-0.05f, -0.13f, -0.25f), new(0.45f, 0.75f, -0.35f), new(0.15f, 0.25f, -1));
            q.LeftElbow = new(-0.45f, -1, 0.15f);
        }

        q.Aiming = 0; q.Head = q.Head with { X = 4, Z = 0 };
        p = Pose.Lerp(p, q, Ease(_short));
    }

    /// <summary>Whether his barrel, held like this, comes to somebody.</summary>
    /// <param name="room">How far from him it has to stay.</param>
    private bool Reaches(in Pose p, float room = 0.05f)
    {
        if (Others is not { } others) return false;
        Vector3 chest = GlobalPosition + Vector3.Up * 1.1f;
        if (others(chest) <= -0.59f && others(chest - GlobalBasis.Z * 0.6f) <= -0.59f && others(chest - GlobalBasis.Z * 1.1f) <= -0.59f) return false;
        _trial.Solve(p, Boot(0), Boot(1), _weapon, Vector3.Forward, Vector3.Zero);
        for (int i = 2; i <= 7; i++)
            if (others(GlobalTransform * (_trial.Gun * (_weapon.Butt with { Y = _weapon.Muzzle.Y }).Lerp(_weapon.Muzzle, i / 6f))) > -room) return true;
        return false;
    }

    private Func<Vector3, float>? _stops;
    private float _room = 1, _ports;

    /// <summary>A man who is hit bends no further than what is in front of him lets his weapon go.</summary>
    private void Spare(in Pose calm, ref Pose p, float life)
    {
        bool struck = _close > 0 && !Behind && _fallen == null && (_shies > 0.05f || _jolt.LengthSquared() + _spin * _spin * 1e-4f > 1e-4f);
        bool blocked = struck && Barrier != null && p.Slung < 0.05f && InTheWay(p) && !InTheWay(calm);
        _room = Mathf.MoveToward(_room, blocked ? 0 : 1, life / (blocked ? 0.05f : 0.3f));
        if (_room < 1) p = Pose.Lerp(calm, p, Ease(_room));
    }

    /// <summary>What he does with his whole body, a throw above all, he does smaller where there is no room for it.</summary>
    private void Curb(ref Pose p, float dt)
    {
        bool cramped = false;
        if (Barrier is { } barrier && (_motion is Clip or Throwing) && _fallen == null && barrier(GlobalPosition + Vector3.Up * 0.9f) > -0.59f)
        {
            _trial.Solve(p, Boot(0), Boot(1), _weapon, Vector3.Forward, Vector3.Zero);
            foreach (int i in stackalloc[] { Rig.Head, Rig.Chest, Rig.HandL, Rig.HandR, Rig.FingersL, Rig.FingersR, Rig.ThighL, Rig.ThighR, Rig.ShinL, Rig.ShinR })
                cramped |= barrier(GlobalTransform * _trial.Joints[i]) > (i == Rig.Head ? -0.14f : -0.05f);
            if (!cramped)
            {
                // And where his arms are going to be in a moment: when they are in it already it is too late to draw them in.
                Pose soon = _pose;
                float now = _motion.Time;
                _motion.Time = now + 0.16f; _motion.Shape(this, ref soon); _motion.Time = now;
                _trial.Solve(soon, Boot(0), Boot(1), _weapon, Vector3.Forward, Vector3.Zero);
                foreach (int i in stackalloc[] { Rig.LowerArmL, Rig.LowerArmR, Rig.HandL, Rig.HandR, Rig.FingersL, Rig.FingersR })
                    cramped |= barrier(GlobalTransform * _trial.Joints[i]) > -0.05f;
            }
        }

        _curbed = Mathf.MoveToward(_curbed, cramped ? 1 : 0, dt / (cramped ? 0.12f : 0.5f));
        if (_curbed <= 0) return;
        Pose own = _pose;
        (own.RightOn, own.LeftOn, own.RightHand, own.LeftHand, own.RightTurn, own.LeftTurn) = (p.RightOn, p.LeftOn, p.RightHand, p.LeftHand, p.RightTurn, p.LeftTurn);
        // Hands in front of him or behind him come in to his shoulders.
        own.RightHand.Z *= 0.4f; own.LeftHand.Z *= 0.6f; own.RightHand.X *= 0.7f;
        p = Pose.Lerp(p, own, 0.85f * Ease(_curbed));
    }

    /// <summary>Close to him and across his body, the muzzle down past his left knee: out of his own sight, and pointing at nobody. Measured with <c>--falls --low</c>.</summary>
    internal static void HoldLow(ref Pose p, float near = 0)
    {
        float[] to = p.Pelvis.Y < 0.82f ? Low : High;
        p.Hold(new(to[0], to[1], to[2] + 0.06f * near), to[3], to[4], to[5]);
        p.RightElbow = new(0.20f, -1, 0.30f); p.LeftElbow = new(-0.16f, -1, 0.12f);
    }

    internal static float[] High = { 0.06f, -0.17f, -0.20f, 85, -50, 0 }, Low = { 0.06f, -0.11f, -0.20f, 88, -34, 0 };

    internal static void HoldUpright(ref Pose p)
    {
        p.Hold(new(0.09f, -0.21f, -0.21f), 12, 79, 0);
        p.RightElbow = new(0.22f, -1, 0.15f); p.LeftElbow = new(-0.18f, -1, 0.10f);
    }

    /// <summary>Whether the weapon, or a hand on it, is in something or will be in a moment, carried like this.</summary>
    private bool InTheWay(in Pose p) => Blocked(p) > -0.04f;

    /// <summary>Whether the weapon, carried like this, goes through a wall anywhere on the way round to where he wants to look; or whichever way he turned, with two hands' breadth to spare.</summary>
    private bool Swings(in Pose p, bool round = false)
    {
        if (Barrier is not { } barrier) return false;
        _trial.Solve(p, Boot(0), Boot(1), _weapon, Vector3.Forward, Vector3.Zero);
        (float turn, float spare, int steps) = round ? (Mathf.Tau, 0.20f, 12) : (Mathf.AngleDifference(Yaw, WantsYaw), 0.03f, 6);
        for (int k = 0; k <= steps; k++)
        {
            Transform3D then = new(new Basis(Vector3.Up, Yaw + turn * k / steps).Scaled(Scale), GlobalPosition);
            for (int i = 0; i <= 6; i++)
                if (barrier(then * (_trial.Gun * (_weapon.Butt with { Y = _weapon.Muzzle.Y }).Lerp(_weapon.Muzzle, i / 6f))) > -spare) return true;
        }

        return false;
    }

    /// <summary>How deep.</summary>
    private float Blocked(in Pose p)
    {
        float deepest = -1;
        Func<Vector3, float> barrier = Others == null ? Barrier! : _stops ??= at => Mathf.Max(Barrier!(at), Others!(at));
        Vector3 chest = GlobalPosition + Vector3.Up * 1.1f, fore = -GlobalBasis.Z * 0.5f;
        if (barrier(chest) <= -0.59f && barrier(chest + fore) <= -0.59f && barrier(chest - fore) <= -0.59f) return -1;
        _trial.Solve(p, Boot(0), Boot(1), _weapon, Vector3.Forward, Vector3.Zero);
        Transform3D now = GlobalTransform, soon = new(new Basis(Vector3.Up, WantsYaw).Scaled(Scale), GlobalPosition + (_gait.Active ? _drivenDir * 0.18f : Vector3.Zero));
        for (int i = 0; i <= 8; i++)
        {
            if (i > 6 && (i == 7 ? p.LeftOn : p.RightOn) < 0.5f) continue;
            Vector3 part = i <= 6 ? _trial.Gun * (_weapon.Butt with { Y = _weapon.Muzzle.Y }).Lerp(_weapon.Muzzle, i / 6f) : _trial.Joints[i == 7 ? Rig.FingersL : Rig.FingersR];
            deepest = Mathf.Max(deepest, Mathf.Max(barrier(now * part), barrier(soon * part)));
        }

        return deepest;
    }

    private static readonly int[] Squeezed = { Rig.Head, Rig.UpperArmL, Rig.UpperArmR, Rig.LowerArmL, Rig.LowerArmR, Rig.HandL, Rig.HandR, Rig.FingersL, Rig.FingersR, Rig.ShinL, Rig.ShinR, Rig.FootL, Rig.FootR };

    /// <summary>What of him came to be in something after all, a knee or an elbow going past, moves him aside by so much. His boots stay where they are.</summary>
    private bool Squeeze()
    {
        if (_beside != null || _close <= 0 || Barrier is not { } barrier || Away is not { } away || _lean != null || Seated || _target != null || _fallen != null || _motion?.Share != null) return false;
        Vector3 push = Vector3.Zero;
        foreach (int i in Squeezed) Out(_solver.Joints[i]);
        for (int i = 0; i <= 3; i++) Out(_solver.Gun * _weapon.Butt.Lerp(_weapon.Muzzle, i / 3f));
        if (push == Vector3.Zero) return false;
        push = (_squeeze + push.LimitLength(0.06f)).LimitLength(0.18f) - _squeeze;
        _squeeze += push; _asideIn += push; GlobalPosition += push;
        return true;

        void Out(Vector3 part)
        {
            Vector3 at = GlobalTransform * part;
            if (barrier(at) <= 0.01f) return;
            Vector3 way = away(at with { Y = GlobalPosition.Y }, 0.01f);
            if (way.LengthSquared() > push.LengthSquared()) push = way;
        }
    }

    private static void SwapLegs(ref Pose p)
    {
        (p.FootL, p.FootR) = (new(-p.FootR.X, -p.FootR.Y, p.FootR.Z), new(-p.FootL.X, -p.FootL.Y, p.FootL.Z));
        (p.HeelL, p.HeelR) = (p.HeelR, p.HeelL); (p.DownL, p.DownR) = (p.DownR, p.DownL);
        (p.KneeL, p.KneeR) = (p.KneeR with { X = -p.KneeR.X }, p.KneeL with { X = -p.KneeL.X });
    }

    private void ForgetWalls()
    {
        _rest = default; _restedFor.At = Vector3.Inf; _aside = _asideWanted = _asideIn = _squeeze = Vector3.Zero; _guard = 0; _fresh = true; _beside = null; _off = _offSpeed = 0; _offBy = Vector3.Zero;
    }
}

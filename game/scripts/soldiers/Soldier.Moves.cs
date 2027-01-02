using System;
using System.Collections.Generic;
using Godot;

namespace Hexcom.Game.Soldiers;

// What makes him look alive and heavy: he gathers way and brakes, sets off and settles, breathes, shifts his weight, looks before he turns, and a blow
// goes through all of him. Three clocks: what the battle times runs at the speed of play; what he does with his hands a little faster than life; and
// breath, weight and falling always at the speed of life.
public partial class Soldier
{
    // ---- on the way ----------------------------------------------------------------------------------------------------

    /// <summary>What the clock puts him at moves off and stops dead. He follows on the same line, no faster than legs can.</summary>
    private readonly List<Vector3> _trail = new();
    private Vector3 _fedAt;
    private float _behind, _going, _push;

    private const float MostBehind = 0.95f;

    /// <summary>For checks: how far he is behind where the clock has him, how fast he goes, and how fast the clock does.</summary>
    public (float Behind, float Going, float Clock) Gathers => (_behind, _going, _drivenMoving ? _drivenPace : 0);

    /// <summary>Walking he takes his time to set off and to stop, so that one step and the next are one walk; running he has to throw himself into it and against it.</summary>
    private float GathersWay => Mathf.Lerp(Mathf.Lerp(5.5f, 9, Hard), 6.5f, _sprint);
    private float Brakes => Mathf.Lerp(Mathf.Lerp(4.5f, 13, Hard), 9, _sprint);
    private float Hard => Mathf.SmoothStep(1.7f, 3.2f, _fast);
    private float _fast;

    /// <summary>Where he will face, degrees, when he is still turning to it; null: he faces that way already. Going another way he steps back or aside.</summary>
    public float? WillFace { get; set; }

    /// <summary>Where he will come to a stand, when that is known already; null: it goes on, or nobody knows. He sets his last boots down for it.</summary>
    public Vector3? WillStop { get; set; }

    /// <summary>Whether it is a run or a walk that he was told, however fast it is played; null: as it looks at that speed.</summary>
    public bool? Runs { get => _gait.Runs; set => _gait.Runs = value; }

    /// <summary>
    /// He runs as fast as he can: bent into it, his knees high, his elbows going, the weapon up across his chest. He needs three short steps to get going and as
    /// many to stop, and has to get his breath back.
    /// </summary>
    public bool Sprints { get; set; }

    /// <summary>
    /// What drives him gathers way and brakes by itself, as when a hand walks him: then he is where he is driven to. Behind it he would go on for half a metre
    /// after the key is let go.
    /// </summary>
    public bool Led { get; set; }

    /// <summary>How much of it he is in already, 0 to 1.</summary>
    private float _sprint;

    private void ForgetWay(Vector3 at)
    {
        _trail.Clear(); _trail.Add(at);
        _fedAt = at; _behind = 0; _going = 0;
    }

    /// <summary>Where he is drawn this moment, and how far he came.</summary>
    private (Vector3 At, float Covered) Follow(Vector3 to, float speed, float life)
    {
        if (_trail.Count == 0) ForgetWay(GlobalPosition);
        Vector3 last = _trail[^1];
        float more = Flat(to - last);
        if (more > 1e-4f)
        {
            _trail.Add(to); _behind += more;
            if (_trail.Count > 240) _trail.RemoveRange(0, 80);
        }
        else _trail[^1] = to;

        if (_behind <= 0) { _going = 0; return (to, 0); }
        if (Led)
        {
            // What he was behind from before, he makes good over his first steps.
            if (speed > 0.05f) _fast = speed;
            float lag = Mathf.Max(0, _behind - more), goes = more + Mathf.Min(lag, 0.6f * life);
            _push = life > 1e-5f ? (speed - _going) / life : 0;
            _going = speed;
            _behind = Mathf.Max(0, _behind - goes);
            return (OnTrail(0), goes);
        }
        // Under way he keeps so far behind that he can come to a stand on the spot without a jerk.
        if (speed > 0.05f) _fast = speed;
        float want = speed > 0.05f ? Mathf.Clamp(speed + (_behind - speed * speed / (2 * Brakes)) * 4f, 0.3f * speed, 1.35f * speed + 0.5f) : Mathf.Sqrt(2 * Brakes * _behind) + 0.05f;
        float was = _going;
        // At his pace already he makes good what he is ahead or behind so gently that nobody sees it: a frame that took too long is no reason to falter.
        bool even = speed > 0.05f && _going > 0.8f * speed && _going < 1.25f * speed;
        _going = Mathf.MoveToward(_going, want, even ? 1.2f * Mathf.Max(1, speed / 1.8f) * Mathf.Min(life, 0.034f) : (want > _going ? GathersWay : Brakes * 1.6f) * life);
        _push = life > 1e-5f ? (_going - was) / life : 0;
        float covered = Mathf.Min(_going * life, _behind);
        // Never so far behind that he is not where he is said to be, however fast it is played.
        float most = Mathf.Max(speed, was);
        covered = Mathf.Max(covered, _behind - Mathf.Min(Mathf.Lerp(MostBehind, 1.8f, _sprint), 0.25f + most * most / (2 * Brakes) * 1.4f));
        _behind -= covered;
        if (_behind < 0.003f) { covered += _behind; _behind = 0; }
        return (OnTrail(0), covered);
    }

    internal static float Flat(Vector3 v) => new Vector2(v.X, v.Z).Length();

    /// <summary>A place on the line he goes along, this far ahead of him.</summary>
    private Vector3 OnTrail(float ahead)
    {
        float left = _behind - ahead;
        if (left <= 0) return _trail[^1];
        for (int i = _trail.Count - 1; i > 0; i--)
        {
            float span = Flat(_trail[i] - _trail[i - 1]);
            if (left <= span) return _trail[i].Lerp(_trail[i - 1], left / Mathf.Max(span, 1e-5f));
            left -= span;
        }

        return _trail[0];
    }

    /// <summary>The clock has jumped since the last frame: he is further on than he can have gone in it.</summary>
    private bool _leapt;

    private void Drive(Vector3 to, float dt, float life)
    {
        if (_motion is { Share: not null })
        {
            StandOff(to, 0, dt);
            ForgetWay(to);
            return;
        }

        Vector3 was = _aside;
        if (_leapt)
        {
            // Not walked but set down there: he went while nobody was looking.
            ForgetWalls(); ForgetWay(to);
            was = Vector3.Zero;
            _gait.Stop(); _settle = null;
            GlobalPosition = to; Yaw = WantsYaw = _drivenYaw;
            PlantFeet(false);
        }

        (Vector3 at, float covered) = Follow(to, _drivenMoving ? _drivenPace : 0, life);
        StandOff(at, covered, dt);
        if (covered > 1e-5f)
        {
            Vector3 way = OnTrail(0.25f) - OnTrail(-0.12f), just = at + _asideIn - GlobalPosition;
            if (Led && Flat(just) > 0.002f)
            {
                // Led by hand he may turn about on the spot, and what he went just now says which way sooner than the line behind him.
                Vector3 now = (just with { Y = 0 }).Normalized();
                _drivenDir = _drivenDir.LengthSquared() < 0.5f || !_gait.Active || _drivenDir.AngleTo(now) > 1.6f ? now
                    : _drivenDir.Rotated(Vector3.Up, _drivenDir.SignedAngleTo(now, Vector3.Up) * (1 - Mathf.Exp(-life / 0.05f))).Normalized();
            }
            else if (!Led && !_gait.Active && Flat(way) > 5e-4f)
            {
                // Setting off, the first centimetre says which way; until he had gone two he took it for the way he went last, and began with a step backwards.
                _drivenDir = (way with { Y = 0 }).Normalized();
            }
            else if (!Led && Flat(way) > 0.02f)
            {
                // By the angle: between two opposite ways there is no middle, and he would go on planning his steps for the way he came.
                Vector3 now = (way with { Y = 0 }).Normalized();
                _drivenDir = _drivenDir.LengthSquared() < 0.5f ? now : _drivenDir.Rotated(Vector3.Up, _drivenDir.SignedAngleTo(now, Vector3.Up) * Mathf.Clamp(covered / 0.12f, 0.15f, 1)).Normalized();
            }
            // Round a bend he leans into it, as far as he goes fast and it is sharp.
            float round = _leansFrom.LengthSquared() > 0.5f && life > 1e-5f ? _leansFrom.SignedAngleTo(_drivenDir, Vector3.Up) / life * _going : 0;
            _leansFrom = _drivenDir;
            _bankWants = Led ? 0 : Mathf.Lerp(_bankWants, Mathf.Clamp(Mathf.RadToDeg(Mathf.Atan(round / 9.81f)), -12, 12), 1 - Mathf.Exp(-life / 0.09f));
            WantsYaw = Arrives ? _hold!.Yaw : _drivenYaw;
            float slope = Mathf.Clamp((OnTrail(0.2f).Y - OnTrail(-0.2f).Y) / 0.4f, -1, 1);
            Vector3 dir = _drivenDir, aside = _aside, end = _trail[^1];
            float left = Mathf.AngleDifference(WillFace is { } will ? -Mathf.DegToRad(will) : _drivenYaw, Route.Heading(dir)), feet = _gait.Goes(left);
            _setsOff = left;
            if (Led) _gait.Turns(at + aside, dir);
            // Turned by the mouse as he goes he is on a curve, and his next boot comes down on that and not straight on.
            float went = Flat(at - GlobalPosition);
            if (!Led || ends0() || _gait.Phase < 0.05f) _curve = 0;
            else if (went > 1e-3f && _curveFrom != Vector3.Zero) _curve = Mathf.Lerp(_curve, Mathf.Clamp(Mathf.AngleDifference(Route.Heading(_curveFrom), Route.Heading(dir)) / went, -1.1f, 1.1f), 1 - Mathf.Exp(-life / 0.10f));
            _curveFrom = dir;
            bool ends0() => !_drivenMoving;
            Vector3 goal = _drivenMoving && WillStop is { } stop && Flat(stop - _trail[^1]) < 1.6f ? stop : _trail[^1];
            bool ends = !_drivenMoving || WillStop is { } known && known == goal;
            float further = ends ? Flat(goal - end) : 0;
            _gait.Ends = null;
            // Into cover he brakes straight to where he will be behind it, and is half down before he is there.
            bool behind = _nears = ends && _cover != null && _behind + further < 2.1f;
            if (behind) Holds(goal);
            _stillTo = behind ? _behind + further : 0;
            _arrive = behind ? 1 - Mathf.SmoothStep(0.10f, 1.25f, _behind + further) : 0;
            if (ends)
            {
                Pose stands = StillNow(default);
                Vector3 place = goal + (behind ? _hold!.Aside : aside);
                float faces = behind ? _drivenYaw + Mathf.Clamp(Mathf.AngleDifference(_drivenYaw, _hold!.Yaw), -0.9f, 0.9f) : _drivenYaw;
                // With what he still has to go to be behind it: that is more than to the middle of his place, and his boots count by it.
                float more = behind ? Mathf.Max(0, (_hold!.Aside - aside).Dot(_drivenDir)) : 0;
                _gait.Ends = (_behind + further + more, side =>
                {
                    Vector3 foot = side == 0 ? stands.FootL : stands.FootR;
                    float yaw = faces + Mathf.DegToRad(foot.Y);
                    return (Footing(place + new Basis(Vector3.Up, faces) * new Vector3(foot.X, 0, foot.Z), yaw), yaw);
                });
            }
            Stride(at + aside, Flat(at - GlobalPosition + aside - was), life, ahead =>
            {
                Vector3 there;
                if (ahead <= _behind) there = OnTrail(ahead);
                else
                {
                    // Further than anybody has told him yet: straight on, but not into a wall. He turns off before it, or stops.
                    float on1 = ends ? Mathf.Min(further, ahead - _behind) : ahead - _behind;
                    for (int tries = 0; tries < 4 && Barrier is { } wall && wall(end + dir * on1 + Vector3.Up * 0.35f) > -0.22f; tries++) on1 *= 0.6f;
                    float bends = Mathf.Clamp(_curve * Steadied * on1, -1.2f, 1.2f);
                    Vector3 arc = Mathf.Abs(bends) < 0.01f ? dir * on1 : dir.Rotated(Vector3.Up, bends / 2) * (on1 * Mathf.Sin(bends / 2) / (bends / 2));
                    there = end + arc + Vector3.Up * (slope * on1);
                }

                Vector3 on = ahead < 0.05f ? dir : (there - at) with { Y = 0 };
                return (Spared(there + aside), Route.Heading(Flat(on) > 0.05f ? on : dir) + feet);
            });
            GlobalPosition = at;
            return;
        }

        GlobalPosition = at;
        if (!_drivenMoving) WantsYaw = _target is { } t ? YawTo(t) : _drivenYaw;
        _drivenIdle = covered > 0 ? 0 : _drivenIdle + dt;
        if (!_drivenMoving || _drivenIdle > 0.12f) StopWalking();
    }

    private float _seen, _setsOff, _curve, _bank, _bankWants, _bankSpeed;
    private Vector3 _leansFrom;
    private Vector3 _curveFrom;

    internal void Stride(Vector3 at, float covered, float life, Gait.Ahead ahead)
    {
        if (!_gait.Active)
        {
            // Whichever boot is further back goes first.
            Vector3 fore = -new Basis(Vector3.Up, WantsYaw).Z;
            // Backwards it is the one further forward, and aside the one on that side.
            float left = _driven ? _setsOff : 0;
            if (Mathf.Abs(left) > Mathf.DegToRad(105)) fore = -fore;
            int first = Mathf.Abs(left) is > 0.9f and < 1.84f ? left > 0 ? 0 : 1 : (_feet[0].At - _feet[1].At).Dot(fore) <= 0 ? 0 : 1;
            _feet.Drop(GroundAt(_feet[0].At), GroundAt(_feet[1].At));
            _gait.Start(first);
            _seen = 0; _settle = null;
        }

        float now = life > 1e-5f ? covered / life : _seen;
        _seen = Mathf.Lerp(_seen, now, 1 - Mathf.Exp(-life / 0.07f));
        // The gait he will need: at the first step he knows how fast he means to go.
        float means = _driven && _drivenMoving ? Mathf.Max(_seen, _drivenPace * 0.8f) : _seen;
        _pace = Runs is { } runs ? runs ? SoldierPace.Run : _seen < 1.5f ? SoldierPace.Patrol : SoldierPace.Walk : _seen > (_pace == SoldierPace.Run ? 1.95f : 2.3f) ? SoldierPace.Run : _seen < 1.5f ? SoldierPace.Patrol : SoldierPace.Walk;
        // Out of a stand his first steps are short and quick: they grow with his speed.
        if (_sprint > 0) means = Mathf.Lerp(means, Mathf.Max(2.8f, _seen + 0.6f), _sprint);
        GlobalPosition = at;
        _gait.Sprint = _sprint; _gait.Led = Led;
        _gait.High = StepsHigh; _gait.Beside = Fallen is { } fallen ? fallen.Beside : null;
        _gait.Advance(covered, life, means, _crouch, ahead, GroundAt, _close > 0 ? Spared : null);
        _effort = Mathf.MoveToward(_effort, Mathf.Clamp((_seen - 1.6f) / 2.5f, 0, 1), life / Mathf.Lerp(12, 4, _sprint));
    }

    /// <summary>He is on his way, by his legs.</summary>
    internal bool Walks => _gait.Active;

    internal void StopWalking()
    {
        if (!_gait.Active) return;
        _gait.Stop();
        int i = (int)(_luck.Randi() % (uint)Recordings.Stops.Length);
        _settle = Recordings.Stops[i]; _settled = 0; _settleBy = Mathf.Clamp(_seen / 1.1f, 0.35f, 1.3f); _settleLeft = _gait.Last == 0;
    }

    // ---- his body ------------------------------------------------------------------------------------------------------

    private Recordings.Piece? _settle;
    private float _settled, _settleBy, _effort, _breath, _tilt, _tiltSpeed, _lead, _leadSpeed, _down = 9, _crouchedBy;
    private bool _settleLeft;
    private int _idle = -1, _idleNext;
    /// <summary>How far to his right he holds his head, degrees, while somebody sees with him; null: where he likes.</summary>
    public float? Looks { get; set; }

    private float _looks, _follows;

    private float _idleAt, _idleNextAt, _idleTurn = 1;
    private bool _idleMirror, _idleNextMirror;

    /// <summary>For the falls: how high his hips are.</summary>
    internal float PelvisHeight => _solver.Joints[Rig.Pelvis].Y;

    /// <summary>Breath, weight and wandering eyes standing; the recorded stride walking; setting off, braking and settling between the two.</summary>
    private void Live(ref Pose p, float life)
    {
        float walks = Mathf.SmoothStep(0, 1, _walking), still = 1 - walks;
        float easy = Mood == SoldierMood.Relaxed && _target == null ? 1 : Mood == SoldierMood.Wary && _target == null ? 0.65f : _target == null ? 0.38f : 0.12f;

        // Breath: slow at rest, deep and quick after a run, and it is the shoulders that show it.
        if (!_gait.Active) _effort = Mathf.MoveToward(_effort, 0, life / 25);
        _breath += life * Mathf.Lerp(1.5f, 4.2f, _effort) * (0.88f + 0.24f * Mathf.PosMod(_seed * 7.7f, 1));
        float air = Mathf.Sin(_breath + _seed) + 0.25f * Mathf.Sin(2 * _breath + _seed), deep = Mathf.Lerp(1, 3.2f, _effort) * Mathf.Lerp(1, 0.35f, _pose.Aiming);
        p.Chest.X -= 0.55f * air * deep; p.Head.X += 0.25f * air * deep;
        p.Pelvis.Y -= 0.0012f * air * deep;
        p.Gun += new Vector3(0, 0.0028f, -0.0012f) * air * deep;

        // Beside something he has no room to sway about in.
        float room = 1 - 0.75f * _close;
        // Busy with his hands he shifts about under them, whatever is going on.
        if (_motion is Clip or Throwing) easy = Mathf.Max(easy, 0.75f);
        easy *= room * (1 - _idles);
        // Neither stops from one moment to the next because he has had an idea.
        _easy = Mathf.Lerp(_easy, easy, 1 - Mathf.Exp(-life / 0.16f)); easy = _easy;
        if (still > 0.001f) Waiting(life).Times(easy * still * (1 - 0.45f * _crouch)).AddTo(ref p);
        ShiftsWeight(ref p, life, room);

        // Eyes: he looks somewhere, stays on it, and looks elsewhere. The chest goes a little with them, later.
        float beat = (_clockOfLife + _seed) / (Mood == SoldierMood.Relaxed ? 3.4f : 2.1f), n = Mathf.Floor(beat), f = Mathf.SmoothStep(0.0f, 0.13f, beat - n), g = Mathf.SmoothStep(0.06f, 0.34f, beat - n);
        float eyes = Mood == SoldierMood.Relaxed ? 1 - 0.85f * _idles : _target == null ? 0.7f : 0.05f;
        eyes *= 1 - Ease(_watches);
        if (Looks is not null) eyes = 0;
        _looks = Mathf.Lerp(_looks, Looks ?? 0, 1 - Mathf.Exp(-life / 0.08f));
        // The neck does it alone as far as it likes to; beyond that the shoulders come round, and a little of the hips, later and slower than the head.
        float beyond = Mathf.Sign(_looks) * Mathf.Max(0, Mathf.Abs(_looks) - 38);
        _follows = Mathf.Lerp(_follows, _target != null ? 0 : _looks * 0.12f + beyond * 0.75f, 1 - Mathf.Exp(-life / 0.22f));
        p.Head.Y -= _looks; p.Chest.Y -= _follows; p.Hip.Y -= _follows * 0.35f;
        _eyes = Mathf.Lerp(_eyes, eyes, 1 - Mathf.Exp(-life / 0.10f)); eyes = _eyes;
        if (Looks is null) Watch(ref p, life);
        p.Head.Y += Mathf.Lerp(Glance(n - 1), Glance(n), f) * eyes * (1 - 0.45f * walks);
        p.Head.X += Mathf.Lerp(Glance(n + 40), Glance(n + 41), f) * 0.12f * eyes;
        p.Chest.Y += Mathf.Lerp(Glance(n - 1), Glance(n), g) * 0.16f * eyes * still * room;

        // Looking first, then the shoulders, and the hips last: they are what the rest of him stands on.
        float turn = Mathf.RadToDeg(Mathf.AngleDifference(Yaw, WantsYaw));
        float ahead = Mathf.Clamp(turn, -70, 70);
        _leadSpeed += ((ahead - _lead) * 260 - _leadSpeed * 30) * life; _lead += _leadSpeed * life;
        if (_target == null) { p.Head.Y += _lead * 0.85f; p.Chest.Y += _lead * 0.42f * room; }

        // Down on a knee and up again: he bends to it, and unbends last.
        // Told to go while he is at it he leaves it off by and by, and not with a jerk of the shoulders.
        _bends = Mathf.MoveToward(_bends, _gait.Active ? 0 : 1, life / 0.2f);
        var stoops = new BodyShift();
        if (_down < 2 && _bends > 0)
        {
            _down += life;
            Recordings.Piece way = _crouchedBy > 0 ? Recordings.Downs[(int)_seed % Recordings.Downs.Length] : Recordings.Up;
            float at = Mathf.Min(1, _down / (way.Seconds * 0.85f));
            BodyShift all = way.At(1), now = way.At(at);
            float gone = Mathf.Clamp(Mathf.Abs(all.Place.Y) > 0.05f ? now.Place.Y / all.Place.Y : at, 0, 1);
            BodyShift bend = now.Plus(all.Times(-gone));
            bend.Place = new(0, 0, Mathf.Clamp(bend.Place.Z, -0.06f, 0.06f)); bend.Head *= 0.4f;
            stoops = bend.Times(Mathf.SmoothStep(0, 1, _bends) * Mathf.SmoothStep(0, 0.12f, at) * (1 - Mathf.SmoothStep(0.75f, 1, at)));
        }

        // Up again before he was quite down, the one passes into the other.
        _stoops = BodyShift.Lerp(_stoops, stoops, 1 - Mathf.Exp(-life / 0.05f));
        _stoops.AddTo(ref p);

        // Stepping about on the spot he first gets off the boot he means to move.
        if (!_gait.Active && _feet.Lifted is { Side: >= 0 } lifted)
        {
            float w = Mathf.Sin(lifted.Share * Mathf.Pi);
            float side = lifted.Side == 0 ? 1 : -1;
            p.Pelvis += new Vector3(0.028f * side, -0.008f, 0) * w; p.Hip.Z -= 2.2f * side * w; p.Chest.Z += 1.4f * side * w;
        }

        // On a knee he first gets his weight off it.
        _gets = Mathf.Lerp(_gets, !_gait.Active && _feet.Lifted is { Side: >= 0 } up ? Mathf.Sin(up.Share * Mathf.Pi) : 0, 1 - Mathf.Exp(-life / 0.07f));
        if (_gets > 0.001f) { p.Pelvis += new Vector3(0, 0.06f, -0.02f) * _gets * _crouch; p.Chest.X += 4 * _gets * _crouch; }

        if (_settle is { } settle)
        {
            _settled += life;
            BodyShift rest = settle.At(_settled / settle.Seconds);
            if (!_settleLeft) rest = rest.Mirrored();
            rest.Place *= 0.7f; rest.Head *= 0.5f;
            rest.Times(_settleBy * still).AddTo(ref p);
            if (_settled > settle.Seconds) _settle = null;
        }

        // Gathering way he leans into it, braking he leans back against it and sinks.
        // That is along the way he goes, and he may face another.
        float along = _drivenDir.LengthSquared() > 0.5f ? _drivenDir.Dot(-GlobalBasis.Z.Normalized()) : 1;
        float lean = _gait.Active || _walking > 0.1f ? Mathf.Clamp(_push * Mathf.Lerp(1.5f, 2.2f, _sprint), Mathf.Lerp(-13, -19, _sprint), Mathf.Lerp(11, 16, _sprint)) * along : 0;
        // Let go of the key a tenth of a second after it was pressed he leans one way and the other: he gathers and loses that, too.
        float soft = Mathf.Min(life, 0.03f);
        _tiltSpeed += ((lean - _tilt) * 484 - _tiltSpeed * 44) * soft / (1 + 44 * soft); _tilt += _tiltSpeed * soft;
        _push *= Mathf.Exp(-life / 0.05f);
        if (Mathf.Abs(_tilt) > 0.05f)
        {
            p.Hip.X += _tilt * 0.55f; p.Chest.X += _tilt; p.Head.X += _tilt * 0.25f;
            p.Pelvis += new Vector3(0, -0.0035f * Mathf.Abs(_tilt), -0.0035f * _tilt);
        }

        if (!_gait.Active) { _bankWants = 0; _leansFrom = Vector3.Zero; }
        _bankSpeed += ((_bankWants - _bank) * 120 - _bankSpeed * 20) * soft; _bank += _bankSpeed * soft;
        if (Mathf.Abs(_bank) > 0.05f)
        {
            // All of him from the boots up, his head least.
            float lie = Mathf.DegToRad(_bank) * walks;
            p.Pelvis += new Vector3(-0.85f * Mathf.Sin(lie), -0.02f * Mathf.Abs(Mathf.Sin(lie)), 0);
            p.Hip.Z -= _bank * walks; p.Chest.Z -= _bank * 1.1f * walks; p.Head.Z -= _bank * 0.35f * walks;
        }

        // Hurt he bends over it and keeps off that leg, standing or going.
        if (_gait.Hurt > 0)
        {
            float bad = _gait.BadLeg == 0 ? 1 : -1, hurt = _gait.Hurt * (1 - 0.8f * _pose.Aiming);
            p.Chest += new Vector3(7, 0, 3.5f * bad) * hurt; p.Hip.X += 3 * hurt; p.Pelvis += new Vector3(0.022f * bad, -0.014f, 0) * hurt * (1 - _crouch);
        }

        _strides = walks;
        if (walks <= 0) return;
        // His hips open to the way he goes; his chest stays with what is before him.
        _opens = Mathf.Lerp(_opens, _gait.Active ? Mathf.RadToDeg(_gait.Turned0) : 0, 1 - Mathf.Exp(-life / 0.12f));
        p.Hip.Y += _opens * 0.62f * walks;
        BodyShift stride = _gait.Body().Times(walks);
        stride.AddTo(ref p);
        _stride = stride;
        // Two hands on it and a sling: the weapon goes with the chest, late, and does not follow the hips at all.
        p.Gun += new Vector3(stride.Place.X * -0.30f, stride.Place.Y * -0.30f, 0);
        float swings = Mathf.Max(_sprint, 0.7f * _gait.Running * (1 - _crouch) * (1 - p.Aiming));
        if (swings <= 0) return;
        // Both hands are on it, so his arms can only swing together: his shoulders go round with every step, the weapon goes across to the side of the boot that is
        // down, and the elbow on the other side drives back.
        float swing = Mathf.Sin(Mathf.Pi * (_gait.Phase + 0.12f)) * (_gait.First == 0 ? -1 : 1) * swings * walks, twice = Mathf.Cos(Mathf.Tau * (_gait.Phase + 0.05f)) * swings * walks;
        p.Chest.Y += 9 * swing; p.Chest.Z += 2.5f * swing; p.Hip.Y -= 3 * swing; p.Head.Y -= 1.5f * swing;
        p.Gun += new Vector3(0.028f * swing, -0.010f * twice, 0.008f * twice);
        p.RightElbow.Z += 0.30f * swing; p.LeftElbow.Z -= 0.30f * swing;
    }

    private BodyShift _stoops;
    /// <summary>How far he still has to go to his cover.</summary>
    private float _stillTo;
    private float _bends = 1, _clockOfLife, _close, _closeAgain, _opens;

    /// <summary>How near something solid is to him, 0 to 1. There he is quick about getting himself out of its way.</summary>
    private void FeelTheWall(float life)
    {
        if (_gait.Active || _close <= 0) _squeeze = _squeeze.MoveToward(Vector3.Zero, 0.6f * life);
        if (Barrier == null || (_closeAgain -= life) > 0) return;
        _closeAgain = 0.08f;
        _close = Mathf.Clamp((Barrier(GlobalPosition + Vector3.Up * 1.0f) + 1.0f) / 0.3f, 0, 1);
    }

    private Vector3 _weight, _weightTo, _weightSpeed;
    private float _weightLasts = 3, _gets;

    /// <summary>Down for long a knee hurts and a leg goes to sleep: now and then he takes his weight off the one and puts it on the other, back on his heel or forward.</summary>
    private void ShiftsWeight(ref Pose p, float life, float room)
    {
        float much = Leaning ? 0 : _bends * _crouch * room * (1 - 0.7f * p.Aiming);
        if (much <= 0 && _weight == Vector3.Zero) return;
        if ((_weightLasts -= life) <= 0)
        {
            _weightLasts = _luck.RandfRange(4, 11);
            bool back = _weightTo.Z <= 0.01f;
            _weightTo = new(_luck.RandfRange(-0.028f, 0.028f), back ? _luck.RandfRange(-0.028f, -0.008f) : _luck.RandfRange(0, 0.018f), back ? _luck.RandfRange(0.020f, 0.048f) : _luck.RandfRange(-0.030f, 0));
        }

        _weightSpeed += ((_weightTo * (much > 0 ? 1 : 0) - _weight) * 22 - _weightSpeed * 8.5f) * life; _weight += _weightSpeed * life;
        if (much <= 0 && _weight.LengthSquared() < 1e-7f) { _weight = _weightSpeed = Vector3.Zero; return; }
        // He lifts himself a little to do it, and his head stays where it was.
        float lift = Mathf.Min(0.022f, _weightSpeed.Length() * 0.22f);
        p.Pelvis += (_weight + Vector3.Up * lift) * much;
        p.Hip += new Vector3(_weight.Z * 60, 0, _weight.X * -70) * much; p.Chest += new Vector3(_weight.Z * 85, 0, _weight.X * 90) * much;
    }

    /// <summary>What a man does who only stands there: one recorded stretch after another, each man's own.</summary>
    private BodyShift Waiting(float life)
    {
        Recordings.Piece[] all = Recordings.Stands;
        if (_idle < 0)
        {
            _idle = (int)(_luck.Randi() % (uint)all.Length); _idleNext = (_idle + 1) % all.Length;
            _idleAt = _luck.RandfRange(0, all[_idle].Seconds - 2.5f); _idleMirror = _luck.Randf() < 0.5f; _idleNextMirror = !_idleMirror; _idleTurn = _luck.RandfRange(0.85f, 1.1f);
        }

        _idleAt += life * _idleTurn;
        BodyShift now = all[_idle].At(_idleAt / all[_idle].Seconds);
        if (_idleMirror) now = now.Mirrored();
        float over = Mathf.Clamp((_idleAt - all[_idle].Seconds + 1.6f) / 1.6f, 0, 1);
        if (over > 0)
        {
            _idleNextAt += life * _idleTurn;
            BodyShift next = all[_idleNext].At(_idleNextAt / all[_idleNext].Seconds);
            if (_idleNextMirror) next = next.Mirrored();
            now = BodyShift.Lerp(now, next, over * over * (3 - 2 * over));
        }

        if (over >= 1)
        {
            (_idle, _idleAt, _idleMirror) = (_idleNext, _idleNextAt, _idleNextMirror);
            _idleNext = (_idle + 1 + (int)(_luck.Randi() % (uint)(all.Length - 1))) % all.Length; _idleNextAt = 0; _idleNextMirror = _luck.Randf() < 0.5f;
        }

        now.Place = now.Place.Clamp(new Vector3(-0.045f, -0.02f, -0.04f), new Vector3(0.045f, 0.02f, 0.04f)); now.Head *= 0.6f;
        return now;
    }

    private float Glance(float n) => (Mathf.PosMod(Mathf.Sin((n + Mathf.Floor(_seed)) * 127.1f) * 43758.55f, 1) - 0.5f) * 74;

    // ---- blows ---------------------------------------------------------------------------------------------------------

    private Vector3 _kick, _kickSpeed, _jolt, _joltSpeed, _late, _head, _headSpeed;

    /// <summary>
    /// A round has hit him, or a blow, from a direction in the world. What it hit gives way, on that side and by a little: a shoulder goes back, a knee gives, he
    /// folds over his belly. He holds it a moment and is himself again.
    /// </summary>
    /// <param name="at">Where on him, in the world, if anybody knows.</param>
    public void Flinch(Vector3 from, float strength = 1, Vector3? at = null)
    {
        if (Dead && _dying == null) return;
        Vector3 d = GlobalBasis.Inverse() * from; d.Y = 0;
        d = d.LengthSquared() < 1e-4f ? Vector3.Forward : d.Normalized();
        Vector3 hit = at is { } place ? ToLocal(place) : new Vector3(_luck.RandfRange(-0.2f, 0.2f), _solver.Joints[Rig.Chest].Y + _luck.RandfRange(-0.25f, 0.15f), 0);
        // Sideways of the line it came along: which half of him it took.
        float wide = (hit - _solver.Joints[Rig.Pelvis] with { Y = hit.Y }).Dot(new Vector3(-d.Z, 0, d.X)), side = Mathf.Abs(wide) > 0.02f ? Mathf.Sign(wide) : _luck.Randf() < 0.5f ? -1 : 1;
        float hips = _solver.Joints[Rig.Pelvis].Y, steady = (1 - 0.4f * _crouch) * (1 - (Behind ? 0.15f : 0.6f) * _close), his = hit.X < _solver.Joints[Rig.Pelvis].X ? 1 : -1;
        _blow += new Vector3(-d.X, -0.15f, -d.Z) * 4.2f * strength;
        // Behind something he lets himself go down behind it, and that can be seen from above.
        _ached = 0; _aches = strength * (Behind ? 1.7f : 1);
        if (hit.Y < hips - 0.10f)
        {
            // The leg: that knee gives and he catches himself on the other.
            (_acheHip, _acheChest, _achePelvis) = (new Vector3(5, 0, -7 * his), new Vector3(9, 0, 6 * his), new Vector3(0.05f * his, -0.09f * steady, 0));
            return;
        }

        if (hit.Y < _solver.Joints[Rig.Chest].Y + 0.02f)
        {
            (_acheHip, _acheChest, _achePelvis) = (new Vector3(7, 0, 0), new Vector3(17, 5 * his, -5 * his), new Vector3(0, -0.05f * steady, 0.05f * steady));
            _blowSpin += side * _luck.RandfRange(90, 170) * strength * steady;
        }
        else
        {
            // One shoulder goes with it, and he draws it in.
            (_acheHip, _acheChest, _achePelvis) = (new Vector3(2, 0, 0), new Vector3(8, 7 * his, -7 * his), new Vector3(0, -0.03f * steady, 0));
            _blowSpin += side * _luck.RandfRange(260, 420) * strength * steady;
        }

        if (strength < 0.6f || _crouch > 0.5f) return;
        _reel = new Vector3(-d.X, 0, -d.Z) * (0.13f * strength * (1 - _close));
        _reeling = 0;
    }

    private float _ached = 9, _aches;
    private Vector3 _acheHip, _acheChest, _achePelvis;

    private void Ache(ref Pose p, float life)
    {
        if (_ached > 1.5f) return;
        _ached += life;
        float much = _aches * Mathf.SmoothStep(0.02f, 0.13f, _ached) * (1 - Mathf.SmoothStep(0.30f, 1.25f, _ached));
        p.Hip += _acheHip * much; p.Chest += _acheChest * much; p.Pelvis += _achePelvis * much; p.Head += new Vector3(0.4f * _acheChest.X, 0, 0) * much;
        if (Behind) { p.Pelvis += new Vector3(0, -0.055f, 0.05f) * much; p.Hip.X += 3 * much; p.Chest.X += 7 * much; p.Head.X += 7 * much; }
    }

    /// <summary>He has been hit, and goes on hurt: on foot he favours a leg.</summary>
    public void Wounded(float hurt)
    {
        if (hurt <= _gait.Hurt) return;
        _gait.Limps(Mathf.Clamp(hurt, 0, 1), _gait.Hurt > 0 ? _gait.BadLeg : (int)(_luck.Randi() % 2));
    }

    /// <summary>
    /// A round goes past him or something bursts near by: down and small before he has thought about it, his head between his shoulders and away from it, and
    /// up again by and by with his eyes on where it came from. <paramref name="strength"/> 0 to 1.
    /// </summary>
    public void Shy(Vector3 from, float strength)
    {
        if (Dead || strength <= 0.05f) return;
        strength = Mathf.Min(strength, 1) * (_target != null || Leaning ? 0.5f : 1);
        if (strength <= _shy && _shyFor > 0) return;
        Vector3 d = GlobalBasis.Inverse() * (from - GlobalPosition); d.Y = 0;
        _shyLeft = d.LengthSquared() < 0.01f ? _shyLeft : Mathf.RadToDeg(Mathf.Atan2(-d.X, -d.Z));
        (_shy, _shyFor) = (strength, _luck.RandfRange(0.10f, 0.22f) + strength * _luck.RandfRange(0.25f, 0.65f));
        _joltSpeed += new Vector3(0, -0.5f, 0) * strength;
    }

    private float _shy, _shyFor, _shyly, _shies, _shyLeft;
    private static readonly BodyShift Ducked = Deepest(Recordings.Duck);

    private static BodyShift Deepest(Recordings.Piece duck)
    {
        BodyShift down = duck.Body[0];
        foreach (BodyShift at in duck.Body) if (at.Place.Y < down.Place.Y) down = at;
        down.Place = new(0, Mathf.Max(down.Place.Y, -0.22f), 0); down.Hip.Y = down.Chest.Y = down.Head.Y = 0; down.Hip.Z = down.Chest.Z = down.Head.Z = 0;
        return down;
    }

    /// <summary>How small he makes himself just now, laid over whatever he is at.</summary>
    private void Cower(ref Pose p, float life)
    {
        if (_shyFor <= 0 && _shies < 0.002f) { _shies = _shyly = 0; return; }
        bool was = _shyFor > 0;
        _shyFor -= life;
        if (was && _shyFor <= 0) { _watching?.Look(_shyLeft, _luck.RandfRange(0.9f, 1.8f)); _shy = 0; }
        float quick = 1 - Mathf.Exp(-life / (_shy > _shies ? 0.05f : 0.20f));
        _shyly = Mathf.Lerp(_shyly, _shy, quick); _shies = Mathf.Lerp(_shies, _shyly, quick);
        float low = _shies * (1 - 0.62f * _crouch), away = -Mathf.Sign(_shyLeft) * Mathf.SmoothStep(5, 60, Mathf.Abs(_shyLeft));
        Ducked.Times(low).AddTo(ref p);
        p.Pelvis.Y -= 0.05f * low;
        // Behind something low his head was over it: under it now.
        if (_hold is { Of.Kind: CoverKind.Half } && _target == null) { bool near = _hold.Faces; p.Pelvis += new Vector3(0, -0.085f, near ? 0.085f : 0) * _shies; p.Hip.X += 6 * _shies; p.Chest.X += (near ? 7 : 13) * _shies; }
        p.Hip.X += 5 * low; p.Chest += new Vector3(11 * _shies, 9 * away * _shies, -4 * away * _shies); p.Head += new Vector3(15 * _shies, 14 * away * _shies, 0);
        // The weapon stays before him and does not go into the ground with his chest.
        Vector3 butt = p.Gun + p.GunTurn * _weapon.Butt;
        p.GunTurn = (Rig.Turn(-20 * _shies * (1 - p.Aiming) * (1 - 0.5f * _crouch), 0, 0) * new Basis(p.GunTurn)).GetRotationQuaternion();
        p.Gun = p.Gun.Lerp(butt - p.GunTurn * _weapon.Butt, p.Butted) + new Vector3(0, 0.02f, 0.015f) * _shies * (1 - p.Aiming);
        if (_hold is not { Faces: true } || _target != null || p.RightOn < 0.5f) return;
        // Down with his face to the wall he takes it in to himself, or its muzzle would be in the wall.
        Pose up = p;
        HoldUpright(ref up); up.Butted = p.Butted;
        float in_ = Ease(Mathf.Min(1, _shies * 1.5f));
        (p.Gun, p.GunTurn) = (p.Gun.Lerp(up.Gun, in_), p.GunTurn.Normalized().Slerp(up.GunTurn.Normalized(), in_));
    }

    private float _easy = 1, _eyes = 1, _blowSpin;
    private Vector3 _blow;

    private float _spin, _spinSpeed, _spinLate, _reeling = 9;
    private Vector3 _reel;

    /// <summary>How far he has staggered from where he stands: out in a step, and back when he has himself in hand again.</summary>
    private Vector3 Reel => _reeling > 1.6f ? Vector3.Zero : _reel * (Mathf.SmoothStep(0.02f, 0.22f, _reeling) * (1 - Mathf.SmoothStep(0.75f, 1.35f, _reeling)));

    private void Springs(ref Pose p, float act, float life)
    {
        // The recoil: a stiff spring at rest again in a quarter of a second. The shoulder behind the butt gives way to it, and the head nods.
        _kickSpeed += (-_kick * 520 - _kickSpeed * 30) * act; _kick += _kickSpeed * act;
        if (_kick != Vector3.Zero)
        {
            p.Chest += new Vector3(-_kick.X * 60, -_kick.X * 95, 0); p.Hip.X -= _kick.X * 22; p.Head += new Vector3(-_kick.X * 45, _kick.X * 30, 0); p.Pelvis.Z += _kick.X * 0.18f;
        }

        // The blow itself lasts three or four frames.
        float struck = Mathf.Min(1, life / 0.04f);
        _joltSpeed += _blow * struck; _spinSpeed += _blowSpin * struck; _blow *= 1 - struck; _blowSpin *= 1 - struck;
        if (_blow.LengthSquared() < 1e-3f) { _joltSpeed += _blow; _spinSpeed += _blowSpin; _blow = Vector3.Zero; _blowSpin = 0; }
        _joltSpeed += (-_jolt * 120 - _joltSpeed * 13) * life; _jolt += _joltSpeed * life;
        _late = _late.Lerp(_jolt, 1 - Mathf.Exp(-life / 0.075f));
        // The head stays where it was when the chest is knocked away, and then goes further than it.
        _headSpeed += ((_jolt - _head) * 190 - _headSpeed * 11) * life; _head += _headSpeed * life;
        if (_jolt.LengthSquared() + _late.LengthSquared() + _head.LengthSquared() > 1e-8f)
        {
            Vector3 j = _jolt, l = _late, h = _head;
            p.Chest += new Vector3(-j.Z * 62, -j.X * 48, j.X * 52);
            p.Hip += new Vector3(-l.Z * 26, -l.X * 20, l.X * 20);
            p.Head += new Vector3(-(2 * h.Z - j.Z) * 62, -h.X * 40, (2 * h.X - j.X) * 52);
            p.Pelvis += new Vector3(l.X * 0.30f, Mathf.Min(0, j.Y) * 0.18f - l.Length() * 0.16f, l.Z * 0.30f);
        }

        _spinSpeed += (-_spin * 70 - _spinSpeed * 11) * life; _spin += _spinSpeed * life;
        _spinLate = Mathf.Lerp(_spinLate, _spin, 1 - Mathf.Exp(-life / 0.09f));
        _reeling += life;
        if (Mathf.Abs(_spin) + Mathf.Abs(_spinLate) > 0.05f)
        {
            p.Chest += new Vector3(Mathf.Abs(_spin) * 0.25f, _spin, _spin * 0.22f); p.Hip.Y += _spinLate * 0.5f; p.Head += new Vector3(0, _spinLate * 0.75f, _spin * 0.2f);
        }

        p.Pelvis += Reel;
        if (_fallen == null) Cower(ref p, life);
        if (_fallen == null) Ache(ref p, life);
    }
}

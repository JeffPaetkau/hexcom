using System;
using Godot;

namespace Hexcom.Game.Play;

/// <summary>
/// The lens close behind the head of one of ours: the player sees what he sees. It looks where he looks and nowhere else, and no hand moves it; only
/// where the pointer goes to the side of the picture he turns his head that way, as far as he sees without turning himself, and back again. His helmet
/// and shoulder stand to the left. Where a wall is close behind him it comes nearer, and at the last it looks out of his eyes.
/// </summary>
public sealed partial class HeadCamera : ILensHolder
{
    /// <summary>From the middle of his head, metres: how far behind it, beside it and above it; and when he aims, over the weapon.</summary>
    private const float Back = 0.74f, Beside = 0.31f, Above = 0.07f, BesideAim = 0.38f, AboveAim = 0.13f;

    /// <summary>From top to bottom, degrees: 79 across on a wide screen.</summary>
    public const float FieldOfView = 50f;

    /// <summary>It keeps so far off whatever is solid, metres, and shows things from so near.</summary>
    private const float Off = 0.15f, NearPlane = 0.05f;

    /// <summary>How far down he looks with nobody to look at, degrees: enough ground to walk on, and the horizon.</summary>
    private const float Down = 7f, DownIndoors = 12f;

    /// <summary>The same while he is being walked, and how much wider the lens is then: the ground before his feet is in the picture, and the horizon still.</summary>
    private const float DownWalking = 17f, Wider = 6f, BesideWalking = 0.46f;

    /// <summary>The lens follows his body so many seconds behind, and never further than this, metres.</summary>
    private const float Follows = 0.15f, MostBehind = 0.4f;

    /// <summary>Walking, how many seconds before something is behind him it begins to draw in for it, how fast it does, and how fast it comes out again, metres a second.</summary>
    private const float Foresees = 1.3f, DrawsIn = 0.4f, ComesOut = 0.22f;

    /// <summary>How far he turns his head towards what he only watches, degrees.</summary>
    private const float Neck = 60f;

    private readonly Solids _solids;
    private readonly SiteView _site;
    private readonly TacticalCamera _camera;

    private Actor? _him, _unseen;
    private HeadCamera? _lent;
    private bool _placed;
    private Glide _east, _south, _x, _y, _z, _yaw, _pitch, _aside, _back, _above, _glance, _neck, _wide;
    private Vector3 _was, _way, _course, _stood, _drift;
    private bool _within;
    private float _hurry;
    private Vector2 _shown;
    private float _pace, _climbs;
    private Vector3? _at;
    private Glide _over, _threads, _grips, _strides, _tall;
    private bool _low;
    private float _bends;
    private Crossing? _hole;
    private LensPose _pose;

    public HeadCamera(TacticalCamera camera, SiteView site) => (_camera, _site, _solids) = (camera, site, new Solids(site, fences: true));

    /// <summary>The player has the camera behind the soldier; otherwise it is the free one from above.</summary>
    public bool On { get; private set; }

    /// <summary>The view from above for a while, without giving this one up: a key held.</summary>
    public bool Risen { get; private set; }

    public bool Holding => On && !Risen && _him is not null;

    /// <summary>Behind whom.</summary>
    public int? Whom => On ? _him?.Id : null;

    /// <summary>What he looks at instead of straight ahead.</summary>
    public Vector3? Watch { get; private set; }

    /// <summary>He has turned to it, or is about to: he takes aim. Otherwise he only turns his head.</summary>
    public bool Aims { get; private set; }

    /// <summary>To which side the pointer asks him to look, from -1 to 1. He looks at whoever he aims at and nowhere else.</summary>
    public float Glance { get; set; }

    /// <summary>Where the player's hand looks, degrees, instead of where his body faces; directly and with no glide on it, for the hand is smooth enough. Null while nobody's does.</summary>
    public float? Heading { get; set; }
    public float? Tilting { get; set; }

    /// <summary>The line it looks along now, degrees.</summary>
    public (float Bearing, float Tilt) Line => (Mathf.RadToDeg(_yaw.Now + _glance.Now), Mathf.RadToDeg(_pitch.Now));

    /// <summary>He is being walked, or about to be: he looks where he treads.</summary>
    public bool Treads { get; set; }

    /// <summary>Times real time that things are played at: it keeps up with them.</summary>
    public float Speed { get; set; } = 1f;

    /// <summary>He has what is to be watched before him.</summary>
    public bool Ready => _him is not { } him || !_placed || Watch is null || Math.Abs(Mathf.AngleDifference(_yaw.Now, Wanted(him))) < 0.2f;

    /// <summary>Seconds since it last went from one of ours to another.</summary>
    public float Since { get; private set; } = 100;

    /// <summary>Told instead of taking him out of the world when the lens is as good as in his head: where there is more than one picture he is only not in this one.</summary>
    public Action<bool>? Covers { get; set; }

    /// <summary>Another that carries the lens for this one meanwhile, where there is a picture for each.</summary>
    public HeadCamera? Lent
    {
        set
        {
            if (value is not null && _lent is null) Uncover();
            _lent = value;
        }
    }

    // ---- being told ------------------------------------------------------------------------------------------------------------

    /// <param name="over">On the way out the free camera is put over him, looking the way he looks; otherwise it is where it was.</param>
    public void Switch(bool on, bool over = true)
    {
        if (On == on) return;
        if (!on && over) Lift();
        (On, Risen, _placed) = (on, false, false);
        if (!on) Uncover();
    }

    /// <summary>Up to the view from above, over where he is, or back to his head.</summary>
    public void Rise(bool up)
    {
        if (!On || Risen == up) return;
        if (up) Lift();
        (Risen, _placed) = (up, false);
        if (up) Uncover();
    }

    private void Lift()
    {
        if (_him is not { } him || !Holding || !_placed) return;
        var ahead = Ahead(_yaw.Now) * 8f;
        _camera.Set(new Vector2(him.Feet.X + ahead.X, him.Feet.Z + ahead.Z), Mathf.RadToDeg(_yaw.Now), 52f, 34f);
        _camera.Settle();
    }

    /// <summary>With this one from now on: a plain cut, for a swing through the scenery would tell nothing and take time.</summary>
    public void Follow(Actor? him)
    {
        if (him is null || ReferenceEquals(him, _him)) return;
        Uncover();
        if (_him is { } last) last.Figure.Looks = null;
        Forgets();
        (_him, _placed, Watch, Aims, Since, _fallen) = (him, false, null, false, 0, null);
    }

    /// <summary>To go on exactly where another is now: with the same man, looking the same way.</summary>
    public void Adopt(HeadCamera other)
    {
        if (!ReferenceEquals(_him, other._him)) Follow(other._him);
        (_placed, Watch, Aims, Treads, Glance) = (other._placed, other.Watch, other.Aims, other.Treads, other.Glance);
        (_east, _south, _strides, _tall, _low, _bends) = (other._east, other._south, other._strides, other._tall, other._low, other._bends);
        (_x, _y, _z, _yaw, _pitch, _aside, _back, _above) = (other._x, other._y, other._z, other._yaw, other._pitch, other._aside, other._back, other._above);
        (_tosses, Tosses) = (other._tosses, other.Tosses);
        (_outs, _slit, _eyes, _rest, _restFor) = (other._outs, other._slit, other._eyes, other._rest, other._restFor);
        (_glance, _neck, _wide, _grips) = (other._glance, other._neck, other._wide, other._grips);
        (_was, _way, _course, _stood, _drift, _within, _hurry, _shown, _pace, _pose) = (other._was, other._way, other._course, other._stood, other._drift, other._within, other._hurry, other._shown, other._pace, other._pose);
    }

    /// <summary>He looks there, or straight ahead again.</summary>
    public void Look(Vector3? at, bool aims = false) => (Watch, Aims) = (at, aims && at is not null);

    /// <summary>At once where it belongs: for a picture.</summary>
    public void Settle() => _placed = false;

    // ---- every frame -----------------------------------------------------------------------------------------------------------

    /// <summary>So much higher and further back while he gets over something: at the height of his bent head the top of it would push the lens into his neck.</summary>
    private float Heave => 0.38f * _over.Now + 0.16f * _grips.Now;
    private float Reach => Back + 0.4f * _over.Now;

    /// <summary>For checks: how far aside and back it stands of his head, and how much of a climb it still minds.</summary>
    internal string Stand => $"{_shown.X:0.00} aside {_shown.Y:0.00} back, wants {_aside.Now:0.00} {_back.Now:0.00}, climbs {_over.Now:0.0}";

    public LensPose? Carry(float delta, LensPose free)
    {
        Since += delta;
        if (Holding && _lent is { _placed: true } other) return other._pose;
        if (!Holding || _him is not { } him) return null;
        if (him.Down && _placed) return _pose = LastLook(him, delta);

        Peeks(him, delta);
        var head = Head(him);
        _hurry = delta;
        if (!_placed || (head - _was).Length() > 3f)
        {
            Place(him, head);
            _hurry = 0;
        }
        else if (delta > 0) Move(him, head, delta);
        _was = head;
        return _pose = Pose(him);
    }

    private static Vector3 Ahead(float yaw) => new(Mathf.Sin(yaw), 0, -Mathf.Cos(yaw));

    private static Vector3 Right(float yaw) => new(Mathf.Cos(yaw), 0, Mathf.Sin(yaw));

    private void Place(Actor him, Vector3 head)
    {
        // Leaning he has his head somewhere else than over his feet: it goes with it.
        var stands = Stands(him);
        _yaw = new(Wanted(him));
        var off = (head - stands).Rotated(Vector3.Up, _yaw.Now);
        (_east, _south) = (new(stands.X), new(stands.Z));
        (_x, _y, _z, _strides) = (new(off.X), new(head.Y), new(off.Z), new(0));
        (_tall, _low, _bends) = (new(head.Y - stands.Y), him.Crouched, 0);
        _pitch = new(Tilt(him));
        _above = new(Height());
        (_glance, _neck, _wide) = (new(0), new(0), new(Treading ? Wider : 0));
        (_aside, _back) = (new(Side(true)), new(Back));
        (_placed, _pace, _way, _course, _within, _stood, _drift) = (true, 0, default, default, false, stands, default);
    }

    private void Move(Actor him, Vector3 head, float delta)
    {
        // Everything is played faster than life, and so is this.
        var quick = delta * Mathf.Clamp(Speed / 2f, 1f, 2.5f);
        _way = _way.Lerp(((head - _was) with { Y = 0 }) / delta, 1 - Mathf.Exp(-delta / 0.15f));
        _pace = Mathf.Lerp(_pace, ((head - _was) with { Y = 0 }).Length() / delta, 1 - Mathf.Exp(-delta / 0.15f));
        var walks = _pace > 0.5f;
        // The steps are in his head and not in the picture.
        var stands = Stands(him);
        // Softly enough to round the corners between two hexes, and never far enough behind for his head to leave its place in the picture.
        // Ahead it only falls back a little by that. Aside and back it would lose him: at a walk he is a third of a metre further, and that is out of the picture.
        var went = him.Led ? ((stands - _stood) with { Y = 0 }) / delta : default;
        var front = Ahead(_yaw.Now);
        _drift = _drift.Lerp(went - front * Mathf.Max(0, went.Dot(front)), 1 - Mathf.Exp(-delta / 0.12f));
        _stood = stands;
        _east.To(stands.X + _drift.X * Follows, Follows, quick);
        _south.To(stands.Z + _drift.Z * Follows, Follows, quick);
        var behind = new Vector2(stands.X - _east.Now, stands.Z - _south.Now);
        if (behind.Length() > MostBehind) (_east, _south) = (_east.Moved(behind.X * (1 - MostBehind / behind.Length())), _south.Moved(behind.Y * (1 - MostBehind / behind.Length())));
        // Every stride throws his head some ten centimetres forward and back, and the lens with it was a wave of a fifth of its speed. It keeps to where his
        // head is on the whole, counted from the way he looks, so that it still goes round with him when he turns.
        _strides.To(walks ? 1f : 0f, 0.3f, quick);
        var loose = Mathf.Lerp(0.24f, 0.7f, Mathf.Max(_over.Now, _strides.Now));
        // Going back or aside by hand he leans for longer than a stride, and leaning he would be out of the picture.
        if (_drift.Length() > 0.5f) loose = 0.3f;
        var off = (head - stands).Rotated(Vector3.Up, _yaw.Now);
        _x.To(off.X, loose, quick);
        _z.To(off.Z, loose, quick);
        // Up and down as well [Jeff]: a head goes some centimetres up and down with every stride, and nobody sees the world jump by it. So it keeps to the ground under
        // him and to how tall he is on the whole, which only changes quickly when he bends down or stands up.
        if (him.Crouched != _low) (_low, _bends) = (him.Crouched, 0.7f);
        _bends -= quick;
        var tall = head.Y - stands.Y;
        _tall.To(tall, _bends > 0 || Mathf.Abs(tall - _tall.Now) > 0.3f ? 0.2f : walks ? 0.9f : 0.5f, quick);
        if (_over.Now > 0.05f) _y.To(head.Y, Mathf.Lerp(0.15f, 0.6f, _over.Now), quick);
        else _y.To(stands.Y + _tall.Now, 0.18f, quick);
        // From hex to hex he goes a little to and fro.
        _yaw.To(_yaw.Now + Mathf.AngleDifference(_yaw.Now, Wanted(him)), him.Even is not null ? 0.12f : walks ? 0.6f : 0.4f, quick, Mathf.DegToRad(200f));
        _neck.To(Watch is null || Aims ? 0 : Mathf.AngleDifference(Mathf.DegToRad(him.Bearing), Wanted(him)), 0.4f, quick);
        _glance.To(Aims || him.Grips ? 0 : Mathf.Clamp(Glance, -1f, 1f) * Mathf.DegToRad(Neck), 0.4f, delta, Mathf.DegToRad(150f));
        if (Heading is { } led && Watch is null)
        {
            _yaw = new(_yaw.Now + Mathf.AngleDifference(_yaw.Now, Mathf.DegToRad(led)));
            _neck = new(Mathf.AngleDifference(Mathf.DegToRad(him.Bearing), Mathf.DegToRad(led)));
        }
        _above.To(Height(), Heading is null ? 0.4f : 0.1f, quick);
        if (Tilting is { } down && Watch is null) _pitch = new(Mathf.DegToRad(down));
        else _pitch.To(Tilt(him), 0.5f, quick);
        // Looking aside a wider lens would show him more than the rules let him see.
        _wide.To(Treading && Heading is null ? Wider : 0, 0.5f, quick);
        // Getting over something his head goes up, down and forward within a second: the lens stands back from that, a little higher, and on the side it was.
        _climbs = him.Climbs ? 0.5f : _climbs - quick;
        _over.To(_climbs > 0 ? 1f : 0f, 0.35f, quick);
        if (him.Through is not null) _hole = him.Through;
        _threads.To(him.Through is not null ? 1f : 0f, 0.35f, quick);
        // And while he has somebody before him it goes further to its side, a little higher, and looks past him at that one.
        _tosses.To(Tosses ? 1f : 0f, 0.4f, delta);
        _grips.To(him.Grips ? 1f : 0f, him.Grips ? 0.3f : 0.6f, quick);
        if (!ByHand) _slim = false;
        var byHand = ByHand && _climbs <= 0 && him.Through is null;
        if (byHand) _aside.To(_keeps = Shoulder(), 0.22f, quick, Sidles);
        else if (_climbs <= 0 && him.Through is null) _aside.To(Side(false), walks ? 0.35f : 0.25f, quick);
        // What will be behind him soon it draws in for beforehand, so early that it need not hurry, and comes out again slowly: all that it moves by itself is
        // added to his pace or taken from it, and at a walk a lens that hurries past every crate is a jerk.
        var (room, now) = (Reach, Reach);
        var turn = Mathf.AngleDifference(_yaw.Now, Wanted(him));
        _course = _course.Lerp(_way, 1 - Mathf.Exp(-delta / 0.5f));
        for (var ahead = 0f; ahead < (walks ? Foresees : 0.5f); ahead += 0.15f)
        {
            var yaw = _yaw.Now + _glance.Now + turn * Mathf.Min(1f, ahead / 0.5f);
            room = Mathf.Min(room, Soon(_way, ahead < 0.6f));
            if (ahead < 0.2f) now = room;
            if (!walks || ahead < 0.2f) continue;
            // By hand he goes a straight line whatever the hexes, and aside or back it is not where he looks: a crate before him is none in his way.
            if (him.Led)
            {
                room = Mathf.Min(room, Soon(_course, true));
                continue;
            }
            // Between two of the hexes' directions he goes to this side and that: further off he is where he looks, or where he went the last while.
            room = Mathf.Min(room, Mathf.Min(Soon(_course, true), Soon(Ahead(_yaw.Now) * _way.Length(), true)));
            // His next hex may be on either side of that.
            var six = Mathf.Floor(Mathf.RadToDeg(_yaw.Now) / 60f + 0.02f) * 60f;
            for (var to = 0; to < 2; to++) room = Mathf.Min(room, Soon(Ahead(Mathf.DegToRad(six + 60f * to)) * _way.Length(), ahead < 0.8f));

            float Soon(Vector3 goes, bool so) => so ? Behind(Will(goes, ahead, byHand), Right(yaw), yaw, byHand ? Mathf.MoveToward(_aside.Now, _keeps, Sidles * ahead) : _aside.Now, false) + (walks ? DrawsIn * Mathf.Max(0, ahead - 0.15f) : 0) : Reach;
        }
        // Not into his head for what only may come: that is for when it is there.
        room = Mathf.Min(now, Mathf.Max(room, 0.42f));
        _back.To(room, room < _back.Now ? 0.25f : 0.5f, quick, !walks || now < _back.Now - 0.02f ? float.MaxValue : room < _back.Now ? DrawsIn * 1.25f : ComesOut);
    }

    /// <summary>The bearing he looks along, radians.</summary>
    private float Wanted(Actor him)
    {
        if (Heading is { } led && Watch is null) return Mathf.DegToRad(led);
        var facing = Mathf.DegToRad(him.Bearing);
        if (Watch is not { } at || new Vector2(at.X - him.Feet.X, at.Z - him.Feet.Z).Length() < 0.7f) return facing;
        var there = Mathf.AngleDifference(facing, Mathf.DegToRad(Bearings.From(him.Feet, at)));
        return facing + (Aims ? there : Mathf.Clamp(there, -Mathf.DegToRad(Neck), Mathf.DegToRad(Neck)));
    }

    private bool Treading => Treads && Watch is null;

    /// <summary>However far up or down he looks, his head stays in the same place in the picture, above the panel at the foot of it.</summary>
    private float Height() => Mathf.Clamp((Aims ? AboveAim : Above) + Back * (Mathf.Tan(_pitch.Now) - Mathf.Tan(Mathf.DegToRad(DownIndoors))), -0.08f, 0.2f);

    /// <summary>How far down he looks, radians: at whoever is watched, or along the ground before him.</summary>
    private float Tilt(Actor him)
    {
        var eye = him.Figure.HeadTop.Y;
        if (Watch is { } at)
        {
            var far = Mathf.Max(1f, new Vector2(at.X - him.Feet.X, at.Z - him.Feet.Z).Length());
            return Mathf.Clamp(Mathf.Atan2(eye - at.Y - 1.2f, far) + Mathf.DegToRad(3f), -0.6f, 1f);
        }
        var down = Treading ? DownWalking : Down;
        if (((Fx.IRoom)_solids).Inside(him.Feet + Vector3.Up) is not null) return Mathf.DegToRad(Mathf.Max(down, DownIndoors));
        var ahead = Ahead(Mathf.DegToRad(him.Bearing));
        var rise = 0f;
        foreach (var metres in new[] { 5f, 9f, 13f }) rise += (_site.GroundAt(him.Feet.X + ahead.X * metres, him.Feet.Z + ahead.Z * metres) - him.Feet.Y) / metres / 3;
        return Mathf.DegToRad(down) - Mathf.Clamp(Mathf.Atan(rise), -0.35f, 0.17f);
    }

    /// <summary>
    /// Over his right shoulder, where the weapon is; nearer to the middle, or over the left, where there is more room behind him: also for where he will be
    /// in a moment, so that it has given way before a door post is there and need not jump.
    /// </summary>
    private float Side(bool afresh)
    {
        var (most, yaw) = ((Aims ? BesideAim : Treading ? BesideWalking : Beside) + 0.3f * _grips.Now, _yaw.Now + _glance.Now);
        Vector3 here = Anchor(), right = Right(yaw), soon = here + _way * 0.3f;
        var (best, worth) = (0f, float.MinValue);
        for (var i = 2; i >= -2; i--)
        {
            var aside = most * i / 2f;
            var room = Mathf.Min(Behind(here, right, yaw, aside), _way.Length() > 0.3f ? Behind(soon, right, yaw, aside) : Back);
            // All that is wanted is room enough; then a side and not the middle, where he hides what is before him, the right one if both are free; and
            // rather where it is already than to and fro.
            var value = Mathf.Min(room, Back * 0.95f) * 10f + Mathf.Abs(aside) * 4f + aside - (afresh ? 0f : Mathf.Abs(aside - _aside.Now) * 1.5f);
            if (value > worth) (best, worth) = (aside, value);
        }
        return best;
    }

    /// <summary>How far back it may go so far to his side; nothing if it cannot even get to his side.</summary>
    private float Behind(Vector3 head, Vector3 right, float yaw, float aside, bool whole = true)
    {
        var open = Room(head, aside < 0 ? -right : right, Mathf.Abs(aside));
        if (whole && open < Mathf.Abs(aside) - 0.02f) return 0f;
        aside = Mathf.Sign(aside) * Mathf.Min(open, Mathf.Abs(aside));
        var beside = head + right * aside + Vector3.Up * (Above + Heave);
        return Mathf.Min(Room(beside + right * (_slim ? 0.07f : 0.16f), -Ahead(yaw), Reach), Room(beside - right * (_slim ? 0.07f : 0.16f), -Ahead(yaw), Reach));
    }

    private Vector3 Anchor() => new Vector3(_east.Now, _y.Now, _south.Now) + new Vector3(_x.Now, 0, _z.Now).Rotated(Vector3.Up, -_yaw.Now);

    /// <summary>How far it may go this way from his head, up to a limit.</summary>
    private float Room(Vector3 at, Vector3 way, float most) => Mathf.Clamp((_solids.First(at, way, most + Off) ?? most + Off) - Off, 0f, most);

    private LensPose Pose(Actor him)
    {
        var head = Anchor();
        // Looking aside it goes round his head as he turns it.
        var yaw = _yaw.Now + _glance.Now;
        Vector3 ahead = Ahead(yaw), right = Right(yaw);
        // What is solid is minded at once, however it glides otherwise.
        var aside = _aside.Now >= 0 ? Room(head, right, _aside.Now) : -Room(head, -right, -_aside.Now);
        var beside = head + right * aside + Vector3.Up * (_above.Now + Heave);
        var back = Mathf.Min(_back.Now, Mathf.Min(Room(beside, -ahead, Reach), Mathf.Min(Room(beside + right * (_slim ? 0.05f : 0.1f), -ahead, Reach), Room(beside - right * (_slim ? 0.05f : 0.1f), -ahead, Reach))));
        if (back < _back.Now) _back = new(back);
        // Whatever comes between him and the lens, it glides, as fast as a man turns aside: a moment inside a door post is not seen, for it looks away
        // from it, and a jump would be.
        _shown = _hurry <= 0 ? new Vector2(aside, back) : _shown.MoveToward(new Vector2(aside, back), 2.5f * _hurry);
        (aside, back) = (_shown.X, _shown.Y);
        beside = head + right * aside + Vector3.Up * (_above.Now + Heave);
        var at = beside - ahead * back;
        var threads = _hole is not null && _threads.Now > 0.01f;
        if (threads) at = at.Lerp(Thread(him, _hole!, at.Y), Mathf.Clamp(_threads.Now, 0f, 1f));
        // Coming nearer, going aside and he himself going round somebody can fall together: never faster than half as fast again as he goes.
        if (ByHand && _hurry > 0 && _at is { } was) at = was.MoveToward(at, 1.4f * Mathf.Max(2f, _pace) * _hurry) with { Y = at.Y };
        _at = _hurry > 0 || ByHand ? at : null;
        if (_outs > 0) at = OnItsWay(head, at);
        at.Y += Rises(at) * (1 - Mathf.SmoothStep(0f, 1f, _outs));
        at.Y = Mathf.Max(at.Y, _site.GroundAt(at.X, at.Z) + 0.15f);
        // So near it is as good as in his head, and he is not in the picture; not in and out on every post he passes.
        var inside = _within = !(threads && _threads.Now > 0.3f) && (new Vector2(aside, back).Length() < (_within ? 0.38f : 0.27f) || _outs > 0.35f);
        Cover(him, inside);
        // His own head goes with it.
        him.Figure.Looks = Aims ? null : Mathf.RadToDeg(_glance.Now + _neck.Now);
        yaw -= _shown.X * 0.4f * _grips.Now;
        return new LensPose(at, Mathf.Wrap(yaw, -Mathf.Pi, Mathf.Pi), _pitch.Now + 0.2f * _over.Now + 0.08f * _grips.Now, Mathf.Lerp(FieldOfView + _wide.Now + WiderToThrow * _tosses.Now, GapView, Mathf.SmoothStep(0f, 1f, _slit)), _outs > 0 ? NearOut : NearPlane);
    }

    /// <summary>
    /// Through a window there is no room behind his head, and the lens would be out before him. It comes after him instead, a good metre behind his body and
    /// through the middle of the opening.
    /// </summary>
    private Vector3 Thread(Actor him, Crossing hole, float height)
    {
        var way = (hole.To - hole.From) with { Y = 0 };
        var metres = Mathf.Max(0.1f, way.Length());
        way /= metres;
        var gone = Mathf.Clamp((Stands(him) - hole.From).Dot(way), 0f, metres);
        var along = gone - Mathf.Lerp(1.15f, Back, Mathf.SmoothStep(0.6f, 1f, gone / metres));
        var near = 1f - Mathf.Clamp((Mathf.Abs(along - hole.Middle * metres) - 0.35f) / 0.5f, 0f, 1f);
        var place = hole.From + way * along + new Vector3(-way.Z, 0, way.X) * hole.Slide;
        return place with { Y = Mathf.Lerp(height, hole.From.Y + hole.Height!.Value + hole.Clear * 0.6f, near) };
    }

    /// <summary>Seen from his own eyes he is not in the picture.</summary>
    private void Cover(Actor him, bool inside)
    {
        if (Covers is { } covers) { covers(inside); return; }
        if (!inside) { Uncover(); return; }
        if (_unseen == him) return;
        _unseen = him;
        him.Figure.Node.Visible = false;
    }

    private void Uncover()
    {
        Covers?.Invoke(false);
        if (!Holding && _him is { } other) other.Figure.Looks = null;
        if (_unseen is { } him && GodotObject.IsInstanceValid(him.Figure.Node) && him.Showing != Showing.Hidden) him.Figure.Node.Visible = true;
        _unseen = null;
    }

    /// <summary>For checks: how far the lens is from the middle of his head, and whether it is in something solid.</summary>
    public (float FromHead, bool Within, bool Inside) Check(Vector3 lens)
        => _him is { } him ? (lens.DistanceTo(HisHead(him)), _solids.Inside(lens).Depth > 0 || lens.Y < _site.GroundAt(lens.X, lens.Z) + 0.1f, _unseen is not null) : default;

    /// <summary>A value that closes on another with a start and a stop, whatever the other does.</summary>
    private struct Glide
    {
        public float Now;
        private float _speed;

        public Glide(float now) => (Now, _speed) = (now, 0);

        /// <summary>Taken along by so much, going on as fast as it went.</summary>
        public readonly Glide Moved(float by) => this with { Now = Now + by };

        public void To(float goal, float seconds, float delta, float most = float.MaxValue)
        {
            var w = 2 / seconds;
            var x = w * delta;
            var decay = 1 / (1 + x + 0.48f * x * x + 0.235f * x * x * x);
            var off = Mathf.Clamp(Now - goal, -most * seconds, most * seconds);
            var end = Now - off;
            var t = (_speed + w * off) * delta;
            _speed = (_speed - w * t) * decay;
            Now = end + (off + t) * decay;
        }
    }
}

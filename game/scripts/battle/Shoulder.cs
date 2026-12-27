using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Hexcom.Rules.Sites;

namespace Hexcom.Game.Play;

/// <summary>
/// The lens hung behind and above one of ours, looking the way he looks, like a small drone that keeps him company. It follows him with some
/// weight, swings round behind him when he turns, comes nearer or rises where something stands in the way, and travels to the next man in an arc
/// that shows where he is from the last.
/// </summary>
public sealed class Shoulder : ILensHolder
{
    /// <summary>How far back it hangs, metres from his chest along the way to it, and how near and far the wheel takes it.</summary>
    private const float Usual = 10f, Nearest = 5f, Furthest = 14.5f;

    /// <summary>How steeply it looks down on him from there, degrees: outdoors, indoors, and at the least when it has to get somebody far off in as well.</summary>
    private const float Slope = 30f, SlopeIndoors = 52f, Flattest = 17f, Lowest = 10f, Steepest = 80f;

    private const float FieldOfView = 42f;

    /// <summary>How far below the middle of the picture he stands, degrees, and how much further when somebody else has to be in it with him.</summary>
    private const float Below = 8.4f, MostBelow = 13f;

    /// <summary>Half the height of the picture, and its width by its height.</summary>
    private static readonly float Half = Mathf.Tan(Mathf.DegToRad(FieldOfView / 2));
    private const float Wide = 16f / 9;

    /// <summary>The top of a head that is watched, with its name over it, from the ground.</summary>
    private const float Tall = 2.0f;

    /// <summary>Seconds it takes to catch up: with where he is, with the way he faces, and with a better place to hang.</summary>
    private const float AfterHim = 0.32f, AfterTurn = 0.55f, Moving = 0.5f;

    private const float FastestTurn = 170f;

    /// <summary>What a building's roof is drawn above the height it has by the rules.</summary>
    private const float RoofRoom = 1.4f;

    private readonly Solids _solids, _fences;
    private readonly SiteView _site;
    private readonly TacticalCamera _camera;
    private readonly Func<IEnumerable<Actor>> _everybody;

    private Actor? _him;
    private float _zoom = Usual, _byHandTurn, _byHandSlope, _handTurn, _handSlope;
    private Glide _x, _y, _z, _yaw, _slope, _aside, _arm, _pitch;
    private LensPose _last;
    private bool _known;
    private float _chosenAside, _chosenSlope, _chosenArm = Usual, _again;
    private Vector3 _was, _speed;

    public Shoulder(TacticalCamera camera, SiteView site, Func<IEnumerable<Actor>> everybody)
    {
        (_camera, _site, _everybody) = (camera, site, everybody);
        (_solids, _fences) = (new Solids(site), new Solids(site, fences: true));
    }

    /// <summary>The player has the camera behind the soldier; otherwise it is the free one from above.</summary>
    public bool On { get; private set; }

    /// <summary>The view from above for a while, without giving up the place behind him: the wheel all the way out, or a key held.</summary>
    public bool Risen { get; private set; }

    /// <summary>It hangs behind him, or is on its way there.</summary>
    public bool Holding => On && !Risen && _him is not null;

    /// <summary>Behind whom.</summary>
    public int? Whom => On ? _him?.Id : null;

    /// <summary>What it keeps in the picture ahead of him instead of what he faces: whom he aims at, who was just seen or heard.</summary>
    public Vector3? Watch { get; set; }

    /// <summary>The part of the picture no panel lies over, in shares of it.</summary>
    public Rect2 Stage { get; set; } = new(0, 0.09f, 1, 0.84f);

    /// <summary>Degrees above and below the middle of the picture that are free, and to the right of it.</summary>
    private float Over => Mathf.RadToDeg(Mathf.Atan((1 - 2 * (Stage.Position.Y + 0.035f)) * Half));
    private float Under => Mathf.RadToDeg(Mathf.Atan((2 * Mathf.Min(Stage.End.Y - 0.01f, 0.95f) - 1) * Half));
    private float Beside => Mathf.RadToDeg(Mathf.Atan(Mathf.Clamp(2 * Stage.End.X - 1.12f, 0.1f, 0.86f) * Half * Wide));

    /// <summary>Times real time that things are played at: it keeps up with them.</summary>
    public float Speed { get; set; } = 1f;

    /// <summary>It is travelling from one place to another, and what happens next should wait for it.</summary>
    public bool OnItsWay => _travel is { } t && t.Share < 0.85f;

    /// <summary>It is there, and has what is to be watched before it.</summary>
    public bool Ready => !OnItsWay && (_him is not { } him || Watch is null || Math.Abs(Mathf.AngleDifference(_yaw.Now, Facing(him))) < 0.35f);

    public float Away => Holding ? _arm.Now : _camera.Distance;

    // ---- being told ------------------------------------------------------------------------------------------------------------

    public void Switch(bool on)
    {
        if (On == on) return;
        if (on) (On, Risen) = (true, false);
        else
        {
            Lift();
            On = Risen = false;
        }
        Begin();
    }

    /// <summary>Up to the view from above, over where he is and looking the same way, or down behind him again.</summary>
    public void Rise(bool up)
    {
        if (!On || Risen == up) return;
        if (up) Lift();
        Risen = up;
        if (!up) (_byHandTurn, _byHandSlope) = (0, 0);
        Begin();
    }

    public void Rise() => Rise(true);

    private bool Up()
    {
        Rise(true);
        return Risen;
    }

    private void Lift()
    {
        if (_him is not { } him || !Holding) return;
        var ahead = Ahead(_last.Yaw) * 8f;
        _camera.Set(new Vector2(him.Feet.X + ahead.X, him.Feet.Z + ahead.Z), Mathf.RadToDeg(_last.Yaw), 52f, 34f);
        _camera.Settle();
    }

    /// <summary>Behind this one from now on. From one of ours to another it travels.</summary>
    public void Follow(Actor? him)
    {
        if (him is null || ReferenceEquals(him, _him)) return;
        var before = _him;
        _him = him;
        (_byHandTurn, _byHandSlope, _handTurn, _handSlope) = (0, 0, 0, 0);
        Watch = null;
        Place(true);
        if (Holding && (before is not null || _known)) Begin();
    }

    /// <summary>The player's hand lets go: back behind him, as he faces.</summary>
    public void Ease() => (_byHandTurn, _byHandSlope) = (0, 0);

    public void Home()
    {
        Rise(false);
        Ease();
        _zoom = Usual;
    }

    public void Zoom(int notches)
    {
        var next = _zoom / Mathf.Pow(1.17f, notches);
        if (next > Furthest * 1.1f && _zoom >= Furthest - 0.01f) (_, _zoom) = (Up(), Usual);
        else _zoom = Mathf.Clamp(next, Nearest, Furthest);
    }

    /// <summary>From up there the wheel in brings it down behind him again.</summary>
    public bool Calls(float distance)
    {
        if (!On || !Risen || distance > 22f) return false;
        Home();
        return true;
    }

    public void Turn(float yaw, float pitch)
    {
        _byHandTurn = Mathf.Wrap(_byHandTurn + yaw, -Mathf.Pi, Mathf.Pi);
        _byHandSlope = Mathf.Clamp(_byHandSlope + Mathf.RadToDeg(pitch), Lowest - Slope, Steepest - Slope);
    }

    // ---- every frame -----------------------------------------------------------------------------------------------------------

    /// <summary>Where the lens is this frame, or null for where the free camera has it.</summary>
    public LensPose? Carry(float delta, LensPose free)
    {
        if (_him is { } him && delta > 0)
        {
            _speed = _speed.Lerp((him.Feet - _was) / delta, 1 - Mathf.Exp(-delta / 0.12f));
            _was = him.Feet;
            Think(him, delta);
            Move(him, delta);
        }

        var pose = Holding ? Behind() : free;
        if (_travel is { } way)
        {
            // In its own time, however fast the rest is played: this is for the eye. Only when the player hurries things it hurries too.
            way.At += delta * Mathf.Clamp(Speed / 4f, 1f, 3f);
            if (way.Share >= 1) _travel = null;
            else pose = way.Over(pose);
        }
        else if (!Holding) (_last, _known) = (pose, true);
        if (delta > 0) (_velocity, _turning) = ((pose.At - _last.At) / delta, new Vector2(Mathf.AngleDifference(_last.Yaw, pose.Yaw), pose.Pitch - _last.Pitch) / delta);
        (_last, _known) = (pose, true);
        return Holding || _travel is not null ? pose : null;
    }

    /// <summary>At once where it belongs: for a picture.</summary>
    public void Settle()
    {
        _travel = null;
        Place(true);
    }

    private static Vector3 Ahead(float yaw) => new(Mathf.Sin(yaw), 0, -Mathf.Cos(yaw));

    private float Facing(Actor him)
        => Watch is { } at && new Vector2(at.X - him.Feet.X, at.Z - him.Feet.Z).Length() > 1.5f ? Mathf.DegToRad(Bearings.From(him.Feet, at)) : Mathf.DegToRad(him.Bearing);

    private Building? Around(Vector3 at) => _site.Site.Buildings.FirstOrDefault(b => Plan.Inside(b.Outline, new Rules.Sites.Point(at.X, at.Z)));

    /// <summary>
    /// How steep, how far aside and how far back to hang: as it would like, if nothing is in the way there now nor where he will be in a moment, and
    /// otherwise the least change that keeps him in sight. What it has settled on it keeps while it will do.
    /// </summary>
    private void Think(Actor him, float delta)
    {
        if ((_again -= delta) > 0) return;
        _again = 0.08f;
        var home = Around(him.Feet);
        float yaw = Facing(him) + _byHandTurn, slope = Mathf.Clamp(Wished(him, home) + _byHandSlope, Lowest, Steepest);
        _mind = Ahead(him, yaw);
        _company = Company(him, yaw, slope);
        var soon = _speed.LengthSquared() > 0.2f ? him.Chest + (_speed with { Y = 0 }).LimitLength(8f) * 0.35f : him.Chest;

        // He is on his way through a door: it hangs already where it will do on the other side.
        var next = Around(soon);
        if (home is not null) (_left, _leftFor) = (home, 0.9f);
        else if ((_leftFor -= 0.08f) <= 0) _left = null;

        // The lens trails after him, and it is from where it is that he has to be seen.
        var lag = new Vector3(_x.Now, _y.Now, _z.Now) - him.Chest;
        float Sees(Vector3 chest, Vector3 way, Building? within)
        {
            var whole = lag + way * Back;
            return Mathf.Min(Back, Room(chest, whole.Normalized(), whole.Length(), within) * Back / whole.Length());
        }

        var best = float.MaxValue;
        var most = _byHandTurn != 0 ? 30 : 60;
        foreach (var (turn, rise, price) in Tries)
        {
            if (price >= best) break;
            if (Math.Abs(turn) > most || slope + rise > Steepest) continue;
            var way = Arm(yaw + Mathf.DegToRad(turn), slope + rise);
            var free = Mathf.Min(Sees(him.Chest, way, home), soon == him.Chest ? Back : Sees(soon, way, next));
            // A step nearer is a small thing, most of the way to his neck is not.
            var short_ = 1 - free / Back;
            var kept = Math.Abs(turn - _chosenAside) < 1 && Math.Abs(rise - _chosenSlope) < 1 ? 0.35f : 0;
            var cost = price + short_ * short_ * 6 + (free < 2.3f ? 30 : free < 3 ? 5 : 0) + Lost(him, yaw + Mathf.DegToRad(turn), slope + rise, Mathf.Max(free, 2.2f)) - kept;
            if (cost >= best) continue;
            (best, _chosenAside, _chosenSlope, _chosenArm) = (cost, turn, rise, Mathf.Max(free, 2.2f));
        }

        // On its way round to there it goes over whatever would come between, and begins to in good time.
        _over = 0;
        var now = _yaw.Now + _handTurn + Mathf.DegToRad(_aside.Now);
        var left = Mathf.AngleDifference(now, yaw + Mathf.DegToRad(_chosenAside));
        if (Math.Abs(left) < 0.15f && !_blind) return;
        var here = House;
        var highest = (Rise: 0f, Room: 0f);
        foreach (var rise in new[] { 0f, 8, 16, 26, 36, 46 })
        {
            if (slope + rise > Steepest) break;
            _over = rise;
            var least = float.MaxValue;
            for (var ahead = 0f; least > Back * 0.7f && ahead < 1.2f; ahead += 0.25f)
                least = Mathf.Min(least, Sees(him.Chest, Arm(now + Mathf.Sign(left) * Math.Min(ahead, Math.Abs(left)), slope + rise), here));
            if (least > Back * 0.7f) return;
            if (least > highest.Room + 0.5f) highest = (rise, least);
        }
        // Nothing clears it: as high as sees most of him.
        _over = highest.Rise;
    }

    private float _over;

    /// <summary>Turned aside and raised by how many degrees, and how much each is disliked: the least first.</summary>
    private static readonly (float Turn, float Rise, float Price)[] Tries =
        new[] { 0f, 12, -12, 25, -25, 40, -40, 60, -60 }.SelectMany(t => new[] { 0f, 8, 16, 26, 36, 46 }.Select(r => (t, r, Math.Abs(t) / 22 + r / 26))).OrderBy(t => t.Item3).ToArray();

    /// <summary>How far it draws back and looks down for whoever stands close behind him, from none to all it may: none of ours is cut in half by the bar.</summary>
    private float _company;

    private float Back => Mathf.Max(_zoom, Mathf.Min(_zoom * (1 + 0.35f * _company), Furthest));

    /// <summary>With nobody to watch in particular: the one of theirs it looks up to have in the picture as well, without turning to him.</summary>
    private Vector3? _mind;

    /// <summary>Whoever of theirs is seen before him and would stand highest in the picture.</summary>
    private Vector3? Ahead(Actor him, float yaw)
    {
        if (Watch is not null || _byHandTurn != 0 || _byHandSlope != 0) return null;
        var slope = Around(him.Feet) is null ? Slope : SlopeIndoors;
        (Vector3 At, float Down)? highest = null;
        foreach (var other in _everybody())
        {
            if (other.Side == him.Side || other.Showing != Showing.Solid || other.Down || other.Feet.DistanceTo(him.Feet) is < 1.5f or > 60) continue;
            var (down, right) = From(him, other.Feet + Vector3.Up * Tall, yaw, slope, Usual);
            if (Math.Abs(right) < 30 && (highest is not { } h || down < h.Down)) highest = (other.Feet, down);
        }
        return highest?.At;
    }

    private float Company(Actor him, float yaw, float slope)
    {
        if (Watch is not null || _mind is not null || _byHandTurn != 0 || _byHandSlope != 0 || _speed.LengthSquared() > 0.2f) return 0;
        var most = 0f;
        foreach (var mate in _everybody())
        {
            if (mate == him || mate.Side != him.Side || mate.Down || mate.Feet.DistanceTo(him.Feet) > 7) continue;
            for (var share = 0f; share <= 1; share += 0.1f)
            {
                var (feet, head, aside) = Seen(mate, him, yaw, slope, share);
                // All of him in the picture above the bar, or nothing of him in it.
                if (feet < 17.3f || (share == 0 && (head > 21 || aside > 1.05f))) { most = Mathf.Max(most, share); break; }
            }
        }
        return most;
    }

    /// <summary>How far under the middle of the picture his boots and his head are, degrees, and how far to the side, one being its edge.</summary>
    private (float Feet, float Head, float Aside) Seen(Actor mate, Actor him, float yaw, float slope, float share)
    {
        var back = Mathf.Max(_zoom, Mathf.Min(_zoom * (1 + 0.35f * share), Furthest));
        var lens = him.Chest + Arm(yaw, slope) * back;
        var to = mate.Feet - lens;
        Vector3 ahead = Ahead(yaw), right = new(-ahead.Z, 0, ahead.X);
        float far = to.Dot(ahead), pitch = slope - Mathf.Lerp(Below, -1f, share);
        if (far < 0.5f) return (90, 90, 2);
        float Under(float up) => Mathf.RadToDeg(Mathf.Atan2(-to.Y - up, far)) - pitch;
        var head = mate.Chest.Y - mate.Feet.Y + 0.5f;
        return (Under(0), Under(head), Math.Abs(to.Dot(right)) / (far * Mathf.Tan(Mathf.DegToRad(FieldOfView / 2)) * 1.78f));
    }

    /// <summary>The slope it would have with nothing in the way: flatter when somebody far off has to be in the picture as well.</summary>
    private float Wished(Actor him, Building? home)
    {
        var usual = home is null ? Slope : SlopeIndoors;
        if ((Watch ?? _mind) is not { } at) return usual;
        for (var slope = usual; ; slope -= 1.5f)
            if (slope <= Flattest || Both(him, at, Facing(him) + Mathf.DegToRad(_chosenAside), slope, Back) <= 0) return slope;
    }

    /// <summary>How far below the level a place is seen, degrees, and how far to the right, from an arm's length behind him.</summary>
    private static (float Down, float Right) From(Actor him, Vector3 at, float yaw, float slope, float arm, float glance = 0)
    {
        var to = at - him.Chest - Arm(yaw, slope) * arm;
        Vector3 ahead = Ahead(yaw + glance), right = new(-ahead.Z, 0, ahead.X);
        var far = Mathf.Max(to.Dot(ahead), 0.3f);
        return (Mathf.RadToDeg(Mathf.Atan2(-to.Y, far)), Mathf.RadToDeg(Mathf.Atan2(to.Dot(right), new Vector2(far, to.Y).Length())));
    }

    /// <summary>By how many degrees the two of them, his boots and the other's head, are too far apart for the free part of the picture.</summary>
    private float Both(Actor him, Vector3 at, float yaw, float slope, float arm)
        => Mathf.Max(Mathf.Min(From(him, him.Feet, yaw, slope, arm).Down - Under, slope - Below), slope - MostBelow) - From(him, at + Vector3.Up * Tall, yaw, slope, arm).Down - Over;

    /// <summary>What it costs to look from where whoever is watched goes out of the free part of the picture: rather aside, or nearer.</summary>
    private float Lost(Actor him, float yaw, float slope, float arm)
    {
        if ((Watch ?? _mind) is not { } at || at.DistanceTo(him.Feet) < 1.5f) return 0;
        var wide = Math.Abs(From(him, at, yaw, slope, arm).Right) - Beside - MostGlance;
        return Mathf.Clamp(Both(him, at, yaw, slope, arm) / 5, 0, 6) + Mathf.Clamp(wide / 6, 0, 6);
    }

    /// <summary>From aside of him it looks past him, to have whoever is watched in the picture as well: degrees.</summary>
    private const float MostGlance = 18f;

    private float Glanced(Actor him)
    {
        if (Watch is not { } at || at.DistanceTo(him.Feet) < 1.5f) return 0;
        var right = From(him, at, _yaw.Now + _handTurn + Mathf.DegToRad(_aside.Now), _slope.Now + _handSlope, Hangs).Right;
        return _byHandTurn != 0 ? 0 : right > Beside ? Mathf.Min(right - Beside, MostGlance) : right < -Beside ? Mathf.Max(right + Beside, -MostGlance) : 0;
    }

    private float Hangs => Mathf.Min(Mathf.Min(_arm.Now, _let), _near.Now);

    /// <summary>Drawn in to this side of whatever stands between them.</summary>
    private Glide _near;

    private static Vector3 Arm(float yaw, float slope) => -Ahead(yaw) * Mathf.Cos(Mathf.DegToRad(slope)) + Vector3.Up * Mathf.Sin(Mathf.DegToRad(slope));

    /// <summary>How far from his chest it is clear this way, up to a limit: of walls, roofs, things and the ground. The walls he is within are cut down for it.</summary>
    private float Room(Vector3 chest, Vector3 way, float limit, Building? home)
    {
        const float part = 0.25f;
        for (var far = 0.6f; far < limit + 0.4f; far += part)
            if (Shut(chest + way * far, home, 0.12f)) return Mathf.Max(0, far - part - 0.4f);
        return limit;
    }

    private bool Shut(Vector3 at, Building? home, float room)
    {
        if (at.Y < _site.GroundAt(at.X, at.Z) + 0.5f) return true;
        var (deep, name) = _solids.Inside(at);
        if (deep > -room && !(home is not null && Of(name) == home.Id)) return true;
        foreach (var b in _site.Site.Buildings)
            if (b != home && at.Y < Top(b) && Plan.Inside(b.Outline, new Rules.Sites.Point(at.X, at.Z))) return true;
        return false;
    }

    private readonly Dictionary<string, float> _tops = new();
    private Dictionary<string, string?>? _belongs;

    private float Top(Building b)
        => _tops.TryGetValue(b.Id, out var top) ? top : _tops[b.Id] = _site.GroundAt((float)b.Outline[0].X, (float)b.Outline[0].Z) + (float)b.RoofHeight + RoofRoom;

    private string? Of(string wall) => (_belongs ??= _site.Site.Walls.ToDictionary(w => w.Id, w => w.Building)).GetValueOrDefault(wall);

    private void Move(Actor him, float delta)
    {
        // Everything is played faster than life, and so is this.
        var quick = delta * Mathf.Clamp(Speed / 2f, 1f, 2.5f);
        var gone = (_speed with { Y = 0 }).LimitLength(8f);
        float seen = Sight(him, 0, Vector3.Zero), next = Sight(him, Mathf.Clamp(Mathf.AngleDifference(_yaw.Now, Facing(him)), -0.35f, 0.35f), gone * 0.3f);
        // Something between them, or about to be: round and over to where he is seen in half the time.
        _blind = seen < Furthest || next < Furthest;
        _haste = Mathf.MoveToward(_haste, _blind ? 1 : 0, delta * (_blind ? 4 : 1.5f));
        var hurry = 1 + 0.6f * _haste;
        _x.To(him.Chest.X, AfterHim, quick);
        _y.To(him.Chest.Y, AfterHim * 1.4f, quick);
        _z.To(him.Chest.Z, AfterHim, quick);
        var yaw = Facing(him);
        _yaw.To(_yaw.Now + Mathf.AngleDifference(_yaw.Now, yaw), AfterTurn, Mathf.Min(quick, delta * 1.4f) * hurry, Mathf.DegToRad(FastestTurn) / hurry);
        _handTurn += Mathf.AngleDifference(_handTurn, _byHandTurn) * (1 - Mathf.Exp(-(_byHandTurn == 0 ? 3.2f : 16f) * delta));
        _handSlope = Mathf.Lerp(_handSlope, _byHandSlope, 1 - Mathf.Exp(-(_byHandSlope == 0 ? 3.2f : 16f) * delta));
        _aside.To(_chosenAside, Moving, quick * hurry);
        _slope.To(Mathf.Clamp(Wished(him, Around(him.Feet)) + Mathf.Max(_chosenSlope, _over), Lowest, Steepest), _over > 0 ? 0.3f : Moving, quick * hurry);
        _arm.To(_chosenArm, _chosenArm < _arm.Now ? 0.22f : 0.6f, quick);
        _pitch.To(Looked(him), _company > 0 ? 0.6f : 0.4f, quick);
        _glance.To(Glanced(him), 0.5f, quick);
        var clear = Clear();
        if (clear < 3.5f && _chosenArm > 4.5f && _travel is null && Holding)
        {
            // Shut in where it is and there is a good place elsewhere: over to that at once, rather than along the wall.
            Place(false);
            Begin();
            return;
        }
        // It begins to draw in before it gets there: with what will be in the way when he, and it, have gone on a little.
        var turn = Mathf.Clamp(Mathf.AngleDifference(_yaw.Now, yaw), -0.6f, 0.6f);
        for (var i = 1; i <= 3; i++) clear = Mathf.Min(clear, Clear(turn * i / 3f, gone * (0.12f * i)) + 0.35f * i);
        // What stays between them, now and in a moment, and is not close upon him: this side of it.
        var near = Mathf.Min(seen, next);
        _near.To(seen < Furthest && next < Furthest && near > 2.6f ? Mathf.Min(near, _arm.Now) : _arm.Now, 0.4f, quick);
        _let = Mathf.Min(_let, Mathf.Min(_arm.Now, Clear()) + 0.3f);
        _let = clear < _let ? Mathf.Lerp(_let, clear, 1 - Mathf.Exp(-9 * quick)) : Mathf.MoveToward(_let, Furthest, 3 * quick);
    }

    /// <summary>How far down it looks: him in the lower part of the picture, and whoever is watched under the top of it.</summary>
    private float Looked(Actor him)
    {
        var slope = _slope.Now + _handSlope;
        var pitch = slope - Mathf.Lerp(Below, -1f, _company);
        if ((Watch ?? _mind) is not { } at) return pitch;
        // The other's head under the bar before his own boots over the row of orders, if it cannot have both.
        float yaw = _yaw.Now + _handTurn + Mathf.DegToRad(_aside.Now), glance = Mathf.DegToRad(_glance.Now);
        pitch = Mathf.Max(pitch, From(him, him.Feet, yaw, slope, Hangs, glance).Down - Under);
        return Mathf.Clamp(Mathf.Min(pitch, From(him, at + Vector3.Up * Tall, yaw, slope, Hangs, glance).Down + Over), slope - MostBelow, slope);
    }

    private Glide _glance;

    /// <summary>For checks.</summary>
    internal string State => $"turned {_aside.Now:0}>{_chosenAside:0}, raised {_slope.Now:0}+{_chosenSlope:0} over {_over:0}, arm {Hangs:0.0}, pitch {_pitch.Now:0}, glance {_glance.Now:0}";

    /// <summary>Everything at once to where it belongs.</summary>
    private void Place(bool still)
    {
        if (_him is not { } him) return;
        if (still) (_speed, _was) = (Vector3.Zero, him.Feet);
        _again = 0;
        (_x, _y, _z, _yaw) = (new(him.Chest.X), new(him.Chest.Y), new(him.Chest.Z), new(Facing(him)));
        _aside = new(0);
        Think(him, 1);
        (_aside, _arm) = (new(_chosenAside), new(_chosenArm));
        _slope = new(Mathf.Clamp(Wished(him, Around(him.Feet)) + _chosenSlope, Lowest, Steepest));
        (_let, _near, _haste) = (Clear(), _arm, 0);
        _glance = new(Glanced(him));
        _pitch = new(Looked(him));
    }

    private bool _blind;
    private float _haste;

    /// <summary>How near the lens would have to come to see his head past whatever is between them, or the furthest it goes if nothing is.</summary>
    private float Sight(Actor him, float turned, Vector3 gone)
    {
        var way = Arm(_yaw.Now + turned + _handTurn + Mathf.DegToRad(_aside.Now), Mathf.Clamp(_slope.Now + _handSlope, Lowest, Steepest));
        var head = him.Chest + Vector3.Up * 0.4f + gone;
        var to = new Vector3(_x.Now, _y.Now, _z.Now) + gone + way * _arm.Now - head;
        var far = to.Length();
        var home = House;
        for (var at = 0.6f; at < far; at += 0.15f)
            if (Shut(head + to / far * at, home, 0)) return Mathf.Max(0, at - 0.5f);
        return Furthest;
    }

    private float _let = Furthest, _leftFor;
    private Building? _left;

    /// <summary>The building he is in, or has only just come out of: it stays open to view until the lens is out of it too.</summary>
    public Building? House => _him is { } him ? Around(him.Feet) ?? _left : null;

    /// <summary>Whatever it is on its way round, it is never in it: how far out it can be there and be in the open.</summary>
    private float Clear(float turned = 0, Vector3 gone = default)
    {
        var anchor = new Vector3(_x.Now, _y.Now, _z.Now) + gone;
        var way = Arm(_yaw.Now + turned + _handTurn + Mathf.DegToRad(_aside.Now), Mathf.Clamp(_slope.Now + _handSlope, Lowest, Steepest));
        var home = House;
        var arm = _arm.Now;
        if (!Shut(anchor + way * arm, home, 0.4f)) return Furthest;
        while (arm > 1.4f && Shut(anchor + way * arm, home, 0.4f)) arm -= 0.2f;
        float free = arm, shut = arm + 0.2f;
        for (var i = 0; i < 6; i++)
        {
            var middle = (free + shut) / 2;
            if (Shut(anchor + way * middle, home, 0.4f)) shut = middle;
            else free = middle;
        }
        return free;
    }

    private LensPose Behind()
    {
        var anchor = new Vector3(_x.Now, _y.Now, _z.Now);
        float yaw = _yaw.Now + _handTurn + Mathf.DegToRad(_aside.Now), slope = Mathf.Clamp(_slope.Now + _handSlope, Lowest, Steepest);
        var way = Arm(yaw, slope);
        return new LensPose(anchor + way * Hangs, Mathf.Wrap(yaw + Mathf.DegToRad(_glance.Now), -Mathf.Pi, Mathf.Pi), Mathf.DegToRad(_pitch.Now + _handSlope), FieldOfView);
    }

    /// <summary>Whether something solid is between a lens and somebody, and whether the lens is in something itself. For checks.</summary>
    public (bool Hidden, bool Within, string By) Check(Vector3 lens, Actor him)
    {
        var home = House;
        var head = him.Chest + Vector3.Up * 0.4f;
        var way = lens - head;
        var far = way.Length();
        for (var at = 0.6f; at < far; at += 0.1f)
            if (Shut(head + way / far * at, home, 0))
                return (true, Shut(lens, home, 0.05f), $"{at:0.0} m off by {(_solids.Inside(head + way / far * at) is { Depth: > 0 } s ? s.Name : "ground or roof")}; turned {_aside.Now:0}>{_chosenAside:0} raised {_slope.Now:0}+{_chosenSlope:0} over {_over:0} to swing {Mathf.RadToDeg(Mathf.AngleDifference(_yaw.Now, Facing(him))):0} arm {Hangs:0.0}>{_chosenArm:0.0} watching {Watch}");
        return (false, Shut(lens, home, 0.05f), "");
    }

    // ---- from one place to another ---------------------------------------------------------------------------------------------

    private Travel? _travel;
    private Vector3 _velocity;
    private Vector2 _turning;

    /// <summary>From wherever the lens is now to wherever it belongs now, without a jerk at either end.</summary>
    private void Begin()
    {
        if (!_known) return;
        var to = Holding ? Behind() : _camera.Own;
        var gap = _last.At - to.At;
        var flat = (gap with { Y = 0 }).Length();
        if (gap.Length() < 0.05f) return;
        var way = new Travel
        {
            Length = Mathf.Clamp(0.85f + gap.Length() * 0.024f, 0.9f, 2f), Gap = gap, Speed = _velocity.LimitLength(60f), Yaw = Mathf.AngleDifference(to.Yaw, _last.Yaw),
            Pitch = _last.Pitch - to.Pitch, Turning = _turning.LimitLength(3f), Lens = _last.Lens - to.Lens, Hump = Mathf.Max(0, flat - 5) * 0.16f,
        };
        // Over the roofs, not through them.
        for (var i = 1; i < 24; i++)
        {
            var share = i / 24f;
            var at = way.Over(to, share);
            foreach (var b in _site.Site.Buildings)
                if (at.At.Y < Top(b) + 0.6f && Plan.Inside(b.Outline, new Rules.Sites.Point(at.At.X, at.At.Z)) && share is > 0.08f and < 0.92f)
                    way.Hump = Mathf.Min(28, way.Hump + (Top(b) + 0.6f - at.At.Y) / Travel.Hill(share));
        }
        _travel = way;
    }

    private sealed class Travel
    {
        public float At, Length, Yaw, Pitch, Lens, Hump;
        public Vector3 Gap, Speed;
        public Vector2 Turning;

        public float Share => At / Length;

        public static float Hill(float share) => 16 * share * share * (1 - share) * (1 - share);

        public LensPose Over(LensPose to) => Over(to, Share);

        public LensPose Over(LensPose to, float share)
        {
            var hill = Hill(share);
            var off = new Vector3(Fade(Gap.X, Speed.X, share), Fade(Gap.Y, Speed.Y, share), Fade(Gap.Z, Speed.Z, share));
            return new LensPose(to.At + off + Vector3.Up * (Hump * hill), Mathf.Wrap(to.Yaw + Fade(Yaw, Turning.X, share), -Mathf.Pi, Mathf.Pi),
                Mathf.Min(1.45f, to.Pitch + Fade(Pitch, Turning.Y, share) + Mathf.Min(0.45f, Hump * 0.05f) * hill), to.Lens + Fade(Lens, 0, share));
        }

        /// <summary>From so far off, at such a speed, to nothing at rest: a fifth degree, so that neither end is felt.</summary>
        private float Fade(float off, float speed, float t)
        {
            var v = speed * Length;
            return ((((-6 * off - 3 * v) * t + 15 * off + 8 * v) * t - 10 * off - 6 * v) * t * t + v) * t + off;
        }
    }

    /// <summary>A value that closes on another with a start and a stop, whatever the other does.</summary>
    private struct Glide
    {
        public float Now;
        private float _speed;

        public Glide(float now) => (Now, _speed) = (now, 0);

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

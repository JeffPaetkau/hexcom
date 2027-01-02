using System;
using System.Collections.Generic;
using Godot;

namespace Hexcom.Game;

/// <summary>Where a lens is and how it looks: a compass bearing and how far down in radians, its angle of view in degrees, and from how near it shows things.</summary>
public readonly record struct LensPose(Vector3 At, float Yaw, float Pitch, float Lens, float Near = TacticalCamera.NearPlane);

/// <summary>Whatever may carry the lens for a while instead of the player. While it holds it, the player's hand does nothing to the camera.</summary>
public interface ILensHolder
{
    bool Holding { get; }

    /// <summary>Asked every frame, with where the camera would have the lens. Null to leave it there.</summary>
    LensPose? Carry(float delta, LensPose free);
}

/// <summary>
/// The camera of the game: from above, looking at a place on the ground from a distance. What the hand does is in TacticalCamera.Hands.cs; here is how it goes
/// where it is told. Everything it does has weight, and nothing it does overshoots.
/// </summary>
/// <remarks>
/// Yaw is a compass bearing: zero looks north (-Z), and it grows clockwise seen from above. How far down it looks follows from how far away it is: flat from near,
/// where people are wanted, and steep from afar, where the ground is.
/// </remarks>
public sealed partial class TacticalCamera : Node3D
{
    public const float Closest = 8f, Furthest = 45f, DefaultDistance = 21f;

    /// <summary>Narrower than most: what is far off then is not so much smaller than what is near, and the grid reads the same all over the picture.</summary>
    public const float FieldOfView = 36f;
    public const float NearPlane = 0.3f;

    private const float FlattestDegrees = 31f, SteepestDegrees = 60f;

    /// <summary>How stiff each movement is, per second.</summary>
    private const float ByHand = 11f, BySelf = 5.5f, Turning = 9f, Freely = 22f, Zooming = 10f, OverHills = 5f;

    /// <summary>So far past the edge of the map it can be pushed, ever harder, and let go it comes back.</summary>
    private const float Give = 7f;

    private Camera3D _camera = null!;
    private Spring _east, _south, _yaw, _tilt, _away = new(Mathf.Log(DefaultDistance)), _ground, _lift;
    private float? _pitch;

    /// <summary>Off during a capture, so that nothing at the keyboard or the edge of the window can move the picture.</summary>
    public bool ControlsEnabled { get; set; } = true;

    /// <summary>The ground, for going over it and for finding what the cursor is over. Flat if null.</summary>
    public Rules.IGround? Terrain { get; set; }

    /// <summary>Off while a page is up: its keys are not the camera's, and a cursor resting at the edge of it means nothing.</summary>
    public bool Listening { get; set; } = true;

    /// <summary>Where Home goes, on the plan. The origin if null.</summary>
    public Func<Vector2>? HomePoint { get; set; }

    /// <summary>The part of the plan it is meant for, or null for no edge to the world.</summary>
    public Rect2? Bounds { get; set; }

    /// <summary>Whoever carries the lens at times instead of this.</summary>
    public ILensHolder? Holder { get; set; }

    private bool Held => Holder is { Holding: true };

    /// <summary>Where this has the lens, or would have it.</summary>
    public LensPose Own { get; private set; }

    /// <summary>The lens itself, for projecting things on to the screen.</summary>
    public Camera3D Lens => _camera;

    /// <summary>Added to the picture for a frame: the jolt of something going off near by.</summary>
    public Vector3 Jolt { get; set; }

    public float JoltRoll { get; set; }

    /// <summary>Seconds since the player's hand last moved the camera, so that nothing else moves it while they are at it.</summary>
    public float SinceTouched { get; private set; } = 1000f;

    /// <summary>Whether a glide asked for by <see cref="GlideTo"/> is still on its way.</summary>
    public bool Gliding { get; private set; }

    private const float GlideDone = 0.6f;

    /// <summary>It is still on its way down to how it usually looks.</summary>
    public bool Bowing => Mathf.Abs(_tilt.Now - _tilt.To) > 0.004f;

    private float _chosenDistance = DefaultDistance;

    /// <summary>The distance the player last chose, by the wheel or by <see cref="Set"/>.</summary>
    public float ChosenDistance => _chosenDistance;

    public float Distance => Mathf.Exp(_away.Now);

    /// <summary>The point on the ground being looked at, at the ground's height.</summary>
    public Vector3 Focus => new(_east.Now, HeightAt(_east.Now, _south.Now), _south.Now);

    /// <summary>Go and look at a place of the battle's choosing: slower than the hand, and given up at once when the hand takes over.</summary>
    /// <param name="distance">How far back to be there; null for as far as the player last chose.</param>
    /// <param name="firm">A cursor left at the edge of the screen, as after a click on End turn, neither stops it nor pans away from there until the mouse is moved; a hand on the camera still does.</param>
    public void GlideTo(Vector2 focus, float? distance = null, bool firm = false)
    {
        if (Held) return;
        _rested = firm ? GetViewport().GetMousePosition() : null;
        Aim(focus);
        _away.To = Mathf.Log(Mathf.Max(distance ?? _chosenDistance, 1f));
        Gliding = true;
    }

    /// <summary>Where it is, or is going.</summary>
    public (Vector2 Focus, float Yaw, float Distance) Stand => (new Vector2(_east.To, _south.To), _yaw.To, Mathf.Exp(_away.To));

    /// <summary>Gently round to this way of looking, the shorter way, radians.</summary>
    public void Face(float yaw) { if (!Held) _yaw.To += Mathf.AngleDifference(_yaw.To, yaw); }

    private void Aim(Vector2 at)
    {
        if (Bounds is { } bounds) at = at.Clamp(bounds.Position, bounds.End);
        (_east.To, _south.To) = (at.X, at.Y);
    }

    /// <summary>How far down it looks from so far away, radians.</summary>
    private float PitchFrom(float distance)
        => _pitch ?? Mathf.DegToRad(Mathf.Lerp(FlattestDegrees, SteepestDegrees, Mathf.Clamp(Mathf.Log(distance / Closest) / Mathf.Log(Furthest / Closest), 0f, 1f)));

    /// <summary>
    /// Where the camera would have to look, and from how far, for some places to come out inside a part of the screen (0 to 1 each way), turned
    /// as it is now. It never comes closer than the player chose.
    /// </summary>
    public (Vector2 Focus, float Distance) Fit(IReadOnlyList<Vector3> places, Rect2 part, float furthest)
    {
        var aspect = _camera.GetViewport().GetVisibleRect().Size.Aspect();
        var tall = Mathf.Tan(Mathf.DegToRad(FieldOfView) / 2f);
        var middle = Vector3.Zero;
        foreach (var place in places) middle += place / places.Count;

        var focus = middle;
        var distance = _chosenDistance;
        for (; ; distance *= 1.12f)
        {
            var pitch = PitchFrom(distance);
            var looking = new Basis(Vector3.Up, -_yaw.To) * new Basis(Vector3.Right, -pitch);
            focus = middle;
            var fits = false;
            for (var i = 0; i < 5; i++)
            {
                var from = focus + looking.Z * distance;
                Vector2 low = new(9f, 9f), high = new(-9f, -9f);
                foreach (var place in places)
                {
                    var seen = looking.Inverse() * (place - from);
                    var depth = Mathf.Max(0.5f, -seen.Z);
                    var at = new Vector2(0.5f + seen.X / (depth * tall * aspect * 2f), 0.5f - seen.Y / (depth * tall * 2f));
                    low = low.Min(at);
                    high = high.Max(at);
                }
                fits = low.X >= part.Position.X && low.Y >= part.Position.Y && high.X <= part.End.X && high.Y <= part.End.Y;

                // Slide the focus until the middle of what is seen is in the middle of the part.
                var off = (low + high) / 2f - part.GetCenter();
                focus += looking.X * (off.X * distance * tall * aspect * 2f) + new Vector3(Mathf.Sin(_yaw.To), 0f, -Mathf.Cos(_yaw.To)) * (-off.Y * distance * tall * 2f / Mathf.Sin(pitch));
            }
            if (fits || distance * 1.12f > furthest) break;
        }
        return (new Vector2(focus.X, focus.Z), distance);
    }

    public override void _Ready()
    {
        Bindings.Ensure();
        _camera = new Camera3D { Fov = FieldOfView, Near = NearPlane, Far = 20000f, Current = true };
        AddChild(_camera);
        Aim(HomePoint?.Invoke() ?? Vector2.Zero);
        Settle();
    }

    public override void _Process(double delta)
    {
        var step = (float)Math.Min(delta, 0.1);
        SinceTouched += step;
        if (_turning) SinceTouched = 0f;
        var pushed = Vector2.Zero;
        if (ControlsEnabled && !Held && Listening)
        {
            ReadKeys(step);
            pushed = Pushed();
        }
        Push(pushed, step);

        var quick = Gliding ? BySelf : ByHand;
        _east.Step(step, quick);
        _south.Step(step, quick);
        _away.Step(step, Gliding ? BySelf : Zooming);
        _yaw.Step(step, _turning ? Freely : Turning);
        _tilt.Step(step, _turning ? Freely : Turning);
        if (Gliding && new Vector2(_east.To - _east.Now, _south.To - _south.Now).Length() < GlideDone) Gliding = false;

        Heed();
        _ground.Step(step, OverHills);
        _lift.Step(step, OverHills);
        Place();
        if (Holder?.Carry(step, Own) is { } carried) Put(carried);
    }

    /// <summary>Pushed by keys or from the edge of the screen: ever less past the edge of the map, and let go there it comes back.</summary>
    private void Push(Vector2 pushed, float delta)
    {
        var at = new Vector2(_east.To, _south.To);
        var over = Bounds is { } bounds ? at - at.Clamp(bounds.Position, bounds.End) : Vector2.Zero;
        if (pushed != Vector2.Zero)
        {
            for (var i = 0; i < 2; i++)
                if (over[i] * pushed[i] > 0) pushed[i] *= Mathf.Max(0f, 1f - Mathf.Abs(over[i]) / Give);
            at += pushed * delta;
        }
        else if (over != Vector2.Zero) at -= over * (1f - Mathf.Exp(-5f * delta));
        (_east.To, _south.To) = (at.X, at.Y);
    }

    /// <summary>Set any of it directly. Degrees for the angles; null leaves a value alone. A way of looking down that is given is kept until the wheel is turned.</summary>
    public void Set(Vector2? focus = null, float? yawDegrees = null, float? pitchDegrees = null, float? distance = null)
    {
        if (focus is { } f) (_east.To, _south.To) = (f.X, f.Y);
        if (yawDegrees is { } y) _yaw.To = Mathf.DegToRad(y);
        if (pitchDegrees is { } p) _pitch = Mathf.DegToRad(Mathf.Clamp(p, 5f, 88f));
        if (distance is { } d) _away.To = Mathf.Log(_chosenDistance = Mathf.Max(d, 1f));
    }

    /// <summary>From a way of looking down that was given, gently to the one that goes with its distance.</summary>
    public void LookDown()
    {
        if (_pitch is not { } given) return;
        _pitch = null;
        _tilt.Now += given - PitchFrom(Distance);
    }

    /// <summary>Be there now. What a capture does instead of waiting.</summary>
    public void Settle()
    {
        _east.Settle();
        _south.Settle();
        _yaw.Settle();
        _tilt.Settle();
        _away.Settle();
        Heed();
        _ground.Settle();
        _lift.Settle();
        Place();
    }

    /// <summary>The height it goes at over the ground below it, and how much further up it must be for no hill to come between.</summary>
    private void Heed()
    {
        // Of a whole patch of ground: a ditch it goes across is not to be felt.
        float east = _east.Now, south = _south.Now, sum = HeightAt(east, south) * 2f;
        for (var i = 0; i < 6; i++) sum += HeightAt(east + 3.5f * Mathf.Cos(i * Mathf.Tau / 6f), south + 3.5f * Mathf.Sin(i * Mathf.Tau / 6f));
        _ground.To = sum / 8f;

        var (on, back) = Back(0f);
        var wants = 0f;
        for (var i = 2; i <= 10; i++)
        {
            var p = on + back * (i / 10f);
            wants = Mathf.Max(wants, (HeightAt(p.X, p.Z) + 0.25f + 0.13f * i - p.Y) / (i / 10f));
        }
        _lift.To = Mathf.Min(wants, 30f);
    }

    private float HeightAt(float x, float z) => Terrain is null ? 0f : (float)Terrain.Height(x, z);

    private Vector3 Forward() => new(Mathf.Sin(_yaw.Now), 0f, -Mathf.Cos(_yaw.Now));

    private Vector3 Right() => new(Mathf.Cos(_yaw.Now), 0f, Mathf.Sin(_yaw.Now));

    /// <summary>What it looks at, and the way from there to the lens.</summary>
    private (Vector3 On, Vector3 Back) Back(float lift)
    {
        var distance = Distance;
        var pitch = Mathf.Clamp(PitchFrom(distance) + _tilt.Now, 0.1f, 1.5f);
        return (new Vector3(_east.Now, _ground.Now, _south.Now), -Forward() * (distance * Mathf.Cos(pitch)) + Vector3.Up * (distance * Mathf.Sin(pitch) + lift));
    }

    private void Place()
    {
        var (on, back) = Back(_lift.Now);
        var position = on + back;
        // Whatever else it does gently: never inside a hill.
        position.Y = Mathf.Max(position.Y, HeightAt(position.X, position.Z) + 0.8f);
        var look = on - position;
        Own = new LensPose(position, Mathf.Atan2(look.X, -look.Z), Mathf.Atan2(-look.Y, new Vector2(look.X, look.Z).Length()), FieldOfView);
        Put(Own);
    }

    private void Put(LensPose pose)
    {
        Put(_camera, pose);
        if (Jolt == Vector3.Zero && JoltRoll == 0f) return;
        _camera.Position += _camera.Basis * Jolt;
        _camera.RotateObjectLocal(Vector3.Back, JoltRoll);
    }

    public static void Put(Camera3D lens, LensPose pose)
    {
        lens.Position = pose.At;
        lens.Basis = new Basis(Vector3.Up, -pose.Yaw) * new Basis(Vector3.Right, -pose.Pitch);
        (lens.Fov, lens.Near) = (pose.Lens, pose.Near);
    }

    /// <summary>Where the ray through a screen point meets the ground, or null if it never does within reason.</summary>
    /// <remarks>
    /// Marched along the height function rather than intersected with a plane, in steps that start at half a metre and grow with distance, then halved to the
    /// millimetre. A couple of hundred heights at most, which is nothing in a frame.
    /// </remarks>
    public Vector3? GroundUnder(Vector2 screen)
    {
        var origin = _camera.ProjectRayOrigin(screen);
        var direction = _camera.ProjectRayNormal(screen);
        var limit = Mathf.Max(200f, Distance * 20f);
        float Above(float at)
        {
            var p = origin + direction * at;
            return p.Y - HeightAt(p.X, p.Z);
        }

        if (Above(0f) <= 0f) return null;
        float previous = 0f, step = 0.5f, before = 0f, falling = float.MaxValue;
        for (var t = step; t < limit; t += step)
        {
            // Along the edge of a bank it only grazes the ground, between two steps or a hair over it, and that edge is what is meant and not what lies behind.
            var over = Above(t);
            if (over > falling && falling < 0.6f)
            {
                float low = before, high = t;
                for (var i = 0; i < 16; i++)
                {
                    float a = low + (high - low) / 3f, b = high - (high - low) / 3f;
                    if (Above(a) < Above(b)) high = b;
                    else low = a;
                }
                if (Above(low) < 0.05f) return origin + direction * low;
            }
            // And where it goes on into the ground soon after the edge.
            if (over <= 0f && falling < 0.6f)
                for (float at = before, last = float.MaxValue; at < t; at += 0.02f)
                {
                    var here = Above(at);
                    if (here > last && last < 0.05f) return origin + direction * (at - 0.02f);
                    last = here;
                }
            (before, falling) = (previous, over);
            if (over <= 0f)
            {
                float low = previous, high = t;
                for (var i = 0; i < 12; i++)
                {
                    var mid = (low + high) / 2f;
                    if (Above(mid) <= 0f) high = mid;
                    else low = mid;
                }
                return origin + direction * high;
            }
            if (direction.Y >= 0f && origin.Y + direction.Y * t > 80f) return null;
            previous = t;
            step = Mathf.Max(0.5f, t * 0.02f);
        }
        return null;
    }
}

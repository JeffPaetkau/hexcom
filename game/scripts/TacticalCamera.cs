using Godot;

namespace Hexcom.Game;

/// <summary>Where a lens is and how it looks: a compass bearing and how far down in radians, and its angle of view in degrees.</summary>
public readonly record struct LensPose(Vector3 At, float Yaw, float Pitch, float Lens);

/// <summary>Whatever may carry the lens instead of the free camera. While it holds it, the player's hand on the camera goes to it.</summary>
public interface ILensHolder
{
    bool Holding { get; }

    /// <summary>Asked every frame, with where the free camera would have the lens. Null to leave it there.</summary>
    LensPose? Carry(float delta, LensPose free);

    void Zoom(int notches);

    /// <summary>The free camera was brought this near by the wheel. True when that gives the lens back to this.</summary>
    bool Calls(float distance);

    /// <summary>Radians round him and up.</summary>
    void Turn(float yaw, float pitch);

    /// <summary>The player wants to look somewhere else: over to the free camera.</summary>
    void Rise();

    void Home();
}

/// <summary>
/// The tactical camera: a point on the ground it looks at, a distance back from it, a yaw and a
/// pitch. Each of the four eases towards a target, so every way of moving the camera feels the
/// same and a capture can skip the easing by landing on the targets at once.
/// </summary>
/// <remarks>
/// <para>
/// Controls are the genre's: WASD or the arrows pan, Q and E turn while held, the wheel
/// zooms, the middle button drags the ground, the right button orbits, the screen edges pan,
/// Shift hurries, Home (or F) recentres. Left click is untouched: it belongs to whatever will
/// be selected later.
/// </para>
/// <para>
/// Yaw is a compass bearing in radians: zero looks north (-Z) and it increases clockwise seen
/// from above. It is free: nothing snaps it to the hex grid's six bearings, by the user's
/// choice, so the grid will have to stay legible from any angle.
/// </para>
/// </remarks>
public partial class TacticalCamera : Node3D
{
    public const float Closest = 5f;
    public const float Furthest = 400f;
    public const float DefaultDistance = 40f;

    public const float LowestPitchDegrees = 12f;
    public const float HighestPitchDegrees = 85f;
    public const float DefaultPitchDegrees = 55f;

    public const float FieldOfView = 50f;

    /// <summary>How much one wheel notch multiplies or divides the distance.</summary>
    private const float ZoomStep = 1.2f;

    /// <summary>
    /// Keyboard pan speed as a share of the distance per second, so the ground crosses the screen
    /// in about the same time at any zoom.
    /// </summary>
    private const float PanRate = 0.7f;

    private const float FastMultiplier = 2.5f;

    /// <summary>How fast a held Q or E turns the camera.</summary>
    private const float TurnDegreesPerSecond = 90f;
    private const float OrbitRadiansPerPixel = 0.005f;
    private const float EdgeMarginPixels = 8f;

    /// <summary>How quickly each value closes on its target, per second. Larger is snappier.</summary>
    private const float Smoothing = 12f;

    private Camera3D _camera = null!;

    private Vector3 _focus, _focusTarget;
    private float _yaw, _yawTarget;
    private float _pitch, _pitchTarget;
    private float _distance, _distanceTarget;

    private bool _dragging, _orbiting;
    private Vector3 _grabbed;
    private Vector2 _orbitReturn;
    private Vector3 _pivot;

    /// <summary>Off during a capture, so nothing at the keyboard or the window edge can move the shot.</summary>
    public bool ControlsEnabled { get; set; } = true;

    /// <summary>The ground, for standing the focus on it and for finding what the cursor is over. Flat if null.</summary>
    public Rules.IGround? Terrain { get; set; }

    /// <summary>
    /// Set to look at someone rather than at the ground: the height, in metres, of what the focus is on. The camera then orbits him instead of
    /// the ground under the cursor, comes as close as a portrait, stays within ten metres and looks level or a little up. The board leaves it null.
    /// </summary>
    public float? SubjectHeight { get; set; }

    /// <summary>
    /// What stands round the subject, if anything: the camera then comes closer where a rack or the roof would be in the way, and moves out again
    /// where there is room. The distance asked for is kept, not changed. The board leaves it null.
    /// </summary>
    public HangarRoom? Room { get; set; }

    private float _limit = FurthestFromSubject;                 // how far out Room lets it be, eased

    /// <summary>The distance the camera is at: the one asked for, or less where the room says so.</summary>
    private float Shown => Room is null ? _distance : Mathf.Min(_distance, _limit);

    private const float DrawInRate = 14f, LetOutRate = 3f;

    private const float ClosestToSubject = 0.9f, FurthestFromSubject = 10f, LowestPitchOnSubject = -6f;

    private float Nearest => SubjectHeight is null ? Closest : ClosestToSubject;
    private float Most => SubjectHeight is null ? Furthest : FurthestFromSubject;
    private float Lowest => SubjectHeight is null ? LowestPitchDegrees : LowestPitchOnSubject;

    /// <summary>Whether an orbit takes the pointer and puts it back after. Off for a test with made-up events: the real pointer is somebody's.</summary>
    public bool HoldsPointer { get; set; } = true;

    /// <summary>Whether resting the cursor against the screen's edge pans.</summary>
    public bool EdgePanning { get; set; } = true;

    /// <summary>Off while a page is up: its keys are not the camera's, and a cursor resting at the edge of it means nothing.</summary>
    public bool Listening { get; set; } = true;

    /// <summary>Where Home (or F) goes, on the plan. The origin if null.</summary>
    public System.Func<Vector2>? HomePoint { get; set; }

    /// <summary>The part of the plan the focus may not leave, or null for no edge to the world.</summary>
    public Rect2? Bounds { get; set; }

    /// <summary>Whoever carries the lens at times instead of this. The board leaves it null.</summary>
    public ILensHolder? Holder { get; set; }

    private bool Held => Holder is { Holding: true };

    /// <summary>Where this has the lens, or would have it.</summary>
    public LensPose Own { get; private set; }

    /// <summary>The lens itself, for projecting things on to the screen.</summary>
    public Camera3D Lens => _camera;

    /// <summary>Added to the picture for a frame: the jolt of something going off near by.</summary>
    public Vector3 Jolt { get; set; }

    public float JoltRoll { get; set; }

    /// <summary>Seconds since the player's hand last moved the camera, so nothing else moves it while they are at it.</summary>
    public float SinceTouched { get; private set; } = 1000f;

    /// <summary>Whether a glide asked for by <see cref="GlideTo"/> is still on its way.</summary>
    public bool Gliding { get; private set; }

    private const float GlideRate = 5.5f, GlideDone = 0.6f;

    /// <summary>Go and look at a place of the battle's choosing: slower than the hand, and given up at once when the hand takes over.</summary>
    /// <param name="distance">How far back to be there; null for as far as the player last chose.</param>
    /// <param name="firm">A cursor left at the edge of the screen, as after a click on End turn, neither stops it nor pans away from there until the mouse is moved; a hand on the camera still does.</param>
    public void GlideTo(Vector2 focus, float? distance = null, bool firm = false)
    {
        _rested = firm ? GetViewport().GetMousePosition() : null;
        if (Held) Holder!.Rise();
        _focusTarget = new Vector3(focus.X, 0f, focus.Y);
        _distanceTarget = Mathf.Clamp(distance ?? _chosenDistance, Nearest, Most);
        Gliding = true;
    }

    private Vector2? _rested;
    private float _chosenDistance = DefaultDistance;

    /// <summary>The distance the player last chose, by the wheel or by <see cref="Set"/>.</summary>
    public float ChosenDistance => _chosenDistance;

    /// <summary>
    /// Where the camera would have to look, and from how far, for some places to come out inside a part of the screen (0 to 1 each way), at
    /// the angle it has now. It never comes closer than the player chose.
    /// </summary>
    public (Vector2 Focus, float Distance) Fit(System.Collections.Generic.IReadOnlyList<Vector3> places, Rect2 part, float furthest)
    {
        var aspect = _camera.GetViewport().GetVisibleRect().Size.Aspect();
        var tall = Mathf.Tan(Mathf.DegToRad(FieldOfView) / 2f);
        var looking = new Basis(Vector3.Up, -_yawTarget) * new Basis(Vector3.Right, -_pitchTarget);
        var middle = Vector3.Zero;
        foreach (var place in places) middle += place / places.Count;

        var focus = middle;
        var distance = _chosenDistance;
        for (; ; distance *= 1.12f)
        {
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
                var across = looking.X * (off.X * distance * tall * aspect * 2f);
                var along = new Vector3(Mathf.Sin(_yawTarget), 0f, -Mathf.Cos(_yawTarget)) * (-off.Y * distance * tall * 2f / Mathf.Sin(_pitchTarget));
                focus += across + along;
            }
            if (fits || distance * 1.12f > furthest) break;
        }
        return (new Vector2(focus.X, focus.Z), distance);
    }

    private void Touched()
    {
        SinceTouched = 0f;
        if (!Gliding) return;
        Gliding = false;
        _focusTarget = _focus;
    }

    /// <summary>Print every mouse button that arrives, for finding out what a mouse actually sends.</summary>
    public bool TraceInput { get; set; }

    /// <summary>The point on the ground being looked at, at the ground's height.</summary>
    public Vector3 Focus => OnGround(_focus);

    /// <summary>
    /// Whether a mouse button is moving the camera. The cursor is captured or busy holding the
    /// ground, so nothing else should read it as pointing at anything.
    /// </summary>
    public bool Dragging => _dragging || _orbiting;

    public float Distance => _distance;

    public override void _Ready()
    {
        Bindings.Ensure();

        _camera = new Camera3D { Fov = FieldOfView, Near = 0.3f, Far = 20000f, Current = true };
        AddChild(_camera);

        Home();
        Settle();
    }

    public override void _Process(double delta)
    {
        SinceTouched += (float)delta;
        if (_dragging || _orbiting) SinceTouched = 0f;

        if (ControlsEnabled && !_dragging && !_orbiting)
        {
            if (Listening)
            {
                ReadKeys((float)delta);
                EdgePan((float)delta);
            }
        }

        Ease((float)delta);
        Place();
        if (Holder?.Carry((float)delta, Own) is { } carried) Put(carried);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!ControlsEnabled) return;

        switch (@event)
        {
            case InputEventMouseButton button:
                OnButton(button);
                break;
            case InputEventMouseMotion motion:
                OnMotion(motion);
                break;
        }
    }

    /// <summary>Back to the origin, looking north from the default height and distance.</summary>
    public void Home()
    {
        var home = HomePoint?.Invoke() ?? Vector2.Zero;
        _focusTarget = new Vector3(home.X, 0f, home.Y);
        if (HomePoint is not null && _distance > 0f) return;      // back to him, at the angle and distance chosen
        _yawTarget = 0f;
        _pitchTarget = Mathf.DegToRad(DefaultPitchDegrees);
        _distanceTarget = DefaultDistance;
    }

    /// <summary>Set any of the four targets directly. Degrees for the angles; null leaves a value alone.</summary>
    public void Set(Vector2? focus = null, float? yawDegrees = null, float? pitchDegrees = null, float? distance = null)
    {
        if (focus is { } f) _focusTarget = new Vector3(f.X, 0f, f.Y);
        if (yawDegrees is { } y) _yawTarget = Mathf.DegToRad(y);
        if (pitchDegrees is { } p) _pitchTarget = Mathf.DegToRad(Mathf.Clamp(p, Lowest, HighestPitchDegrees));
        if (distance is { } d) _distanceTarget = _chosenDistance = Mathf.Clamp(d, Nearest, Most);
    }

    /// <summary>Arrive at every target now. What a capture does instead of waiting.</summary>
    public void Settle()
    {
        _focus = _focusTarget;
        _yaw = _yawTarget;
        _pitch = _pitchTarget;
        _distance = _distanceTarget;
        _limit = RoomLeft();
        Place();
    }

    /// <summary>One wheel notch in (positive) or out.</summary>
    public void Zoom(int notches)
    {
        SinceTouched = 0f;
        if (Held)
        {
            Holder!.Zoom(notches);
            return;
        }
        _distanceTarget = _chosenDistance = Mathf.Clamp(_distanceTarget / Mathf.Pow(ZoomStep, notches), Nearest, Most);
        if (notches > 0) Holder?.Calls(_distanceTarget);
    }

    private void ReadKeys(float delta)
    {
        var fast = Input.IsActionPressed(Bindings.Fast) ? FastMultiplier : 1f;

        var move = Input.GetVector(Bindings.Left, Bindings.Right, Bindings.Back, Bindings.Forward);
        if (move != Vector2.Zero)
        {
            if (Held) Holder!.Rise();
            Touched();
            var speed = _distanceTarget * PanRate * fast;
            _focusTarget += (Right() * move.X + Forward() * move.Y) * speed * delta;
        }

        // Held keys turn continuously, the way the mouse does; the easing gives them their
        // start and stop.
        var turn = Input.GetAxis(Bindings.TurnLeft, Bindings.TurnRight);
        if (turn != 0f) SinceTouched = 0f;
        if (turn != 0f && Held) Holder!.Turn(turn * Mathf.DegToRad(TurnDegreesPerSecond) * fast * delta, 0f);
        else if (turn != 0f) _yawTarget += turn * Mathf.DegToRad(TurnDegreesPerSecond) * fast * delta;

        if (!Input.IsActionJustPressed(Bindings.Home)) return;
        Holder?.Home();
        Home();
    }

    /// <summary>Pan when the cursor rests against an edge of a focused window.</summary>
    private void EdgePan(float delta)
    {
        // Round one man a cursor left at the edge would only lose him.
        if (!EdgePanning || SubjectHeight is not null || !GetWindow().HasFocus()) return;

        var mouse = GetViewport().GetMousePosition();
        var size = GetViewport().GetVisibleRect().Size;
        if (mouse.X < 0 || mouse.Y < 0 || mouse.X > size.X || mouse.Y > size.Y) return;

        var push = Vector2.Zero;
        if (mouse.X < EdgeMarginPixels) push.X -= 1;
        if (mouse.X > size.X - EdgeMarginPixels) push.X += 1;
        if (mouse.Y < EdgeMarginPixels) push.Y += 1;
        if (mouse.Y > size.Y - EdgeMarginPixels) push.Y -= 1;
        if (_rested is { } rested && mouse.DistanceTo(rested) < 4f) return;
        _rested = null;
        if (push == Vector2.Zero) return;
        if (Held)
        {
            // Behind a soldier there is nothing to pan to: the sides turn it round him.
            Holder!.Turn(push.X * Mathf.DegToRad(TurnDegreesPerSecond) * delta, 0f);
            return;
        }

        Touched();
        _focusTarget += (Right() * push.X + Forward() * push.Y) * _distanceTarget * PanRate * delta;
    }

    private void OnButton(InputEventMouseButton button)
    {
        if (TraceInput) GD.Print($"mouse {button.ButtonIndex} {(button.Pressed ? "down" : "up")} at {button.Position}");

        switch (button.ButtonIndex)
        {
            case MouseButton.WheelUp when button.Pressed:
                Zoom(1);
                break;
            case MouseButton.WheelDown when button.Pressed:
                Zoom(-1);
                break;

            case MouseButton.Middle:
                if (button.Pressed && !Held && GroundUnder(button.Position) is { } point)
                {
                    Touched();
                    _dragging = true;
                    _grabbed = point;
                }
                else
                {
                    _dragging = false;
                    if (TraceInput) GD.Print($"drag ended with focus {_focus}");
                }
                break;

            case MouseButton.Right:
                if (button.Pressed)
                {
                    Touched();
                    // The orbit turns about the ground under the cursor, or about the focus
                    // when the cursor is on the sky.
                    _orbiting = true;
                    _orbitReturn = button.Position;
                    _pivot = GroundUnder(button.Position) ?? _focus;
                    if (HoldsPointer) Input.MouseMode = Input.MouseModeEnum.Captured;
                }
                else if (_orbiting)
                {
                    _orbiting = false;
                    if (!HoldsPointer) break;
                    Input.MouseMode = Input.MouseModeEnum.Visible;
                    // The viewport's own, which knows how far the layout is stretched: Input's wants pixels of the window.
                    GetViewport().WarpMouse(_orbitReturn);
                }
                break;
        }
    }

    private void OnMotion(InputEventMouseMotion motion)
    {
        if (_orbiting && Held) Holder!.Turn(motion.Relative.X * OrbitRadiansPerPixel, -motion.Relative.Y * OrbitRadiansPerPixel);
        else if (_orbiting)
        {
            // Dragging right swings the camera to the right around the pivot; dragging up tilts
            // it towards top-down. Direct rather than eased: a drag is already continuous under
            // the hand, and the pivot only stays pinned if the camera is where the maths put it.
            _yawTarget += motion.Relative.X * OrbitRadiansPerPixel;
            _pitchTarget = Mathf.Clamp(
                _pitchTarget - motion.Relative.Y * OrbitRadiansPerPixel,
                Mathf.DegToRad(Lowest),
                Mathf.DegToRad(HighestPitchDegrees));
            _yaw = _yawTarget;
            _pitch = _pitchTarget;
            Place();

            if (SubjectHeight is not null) return;

            // Turning about the focus moved the pivot on screen; slide the focus so the pivot
            // is back under the cursor. A translation is exact, so one correction does it.
            if (GroundUnder(_orbitReturn) is { } now)
            {
                var shift = _pivot - now;
                shift.Y = 0f;
                _focus += shift;
                _focusTarget = _focus;
                Place();
            }
        }
        else if (_dragging && GroundUnder(motion.Position) is { } under)
        {
            // The ground point grabbed stays under the cursor. Moving the camera is a pure
            // translation, so on flat ground one correction is exact; on a hill the next
            // motion event corrects the little that the changing height leaves over.
            var shift = _grabbed - under;
            shift.Y = 0f;
            _focusTarget += shift;
            _focus += shift;
            Place();
        }
    }

    /// <summary>Where the ray through a screen point meets the ground, or null if it never does within reason.</summary>
    /// <remarks>
    /// Marched along the height function rather than intersected with a plane, in steps that
    /// start at half a metre and grow with distance, then bisected to the millimetre. A couple
    /// of hundred height samples at most, which is nothing per frame.
    /// </remarks>
    public Vector3? GroundUnder(Vector2 screen)
    {
        var origin = _camera.ProjectRayOrigin(screen);
        var direction = _camera.ProjectRayNormal(screen);
        var limit = Mathf.Max(200f, _distance * 20f);

        if (Terrain is null)
        {
            if (direction.Y >= -1e-4f) return null;
            var flat = -origin.Y / direction.Y;
            return flat > limit ? null : origin + direction * flat;
        }

        float Above(float at)
        {
            var p = origin + direction * at;
            return p.Y - (float)Terrain.Height(p.X, p.Z);
        }

        if (Above(0f) <= 0f) return null;

        var previous = 0f;
        var step = 0.5f;
        for (var t = step; t < limit; t += step)
        {
            if (Above(t) <= 0f)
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

    private Vector3 OnGround(Vector3 point)
        => new(point.X, Terrain is null ? 0f : (float)Terrain.Height(point.X, point.Z), point.Z);

    private void Ease(float delta)
    {
        var t = 1f - Mathf.Exp(-Smoothing * delta);

        if (Bounds is { } bounds)
        {
            var end = bounds.End;
            _focusTarget = new Vector3(Mathf.Clamp(_focusTarget.X, bounds.Position.X, end.X), 0f, Mathf.Clamp(_focusTarget.Z, bounds.Position.Y, end.Y));
        }

        _focus = _focus.Lerp(_focusTarget, Gliding ? 1f - Mathf.Exp(-GlideRate * delta) : t);
        if (Gliding && _focus.DistanceTo(_focusTarget) < GlideDone) Gliding = false;
        _yaw = Mathf.Lerp(_yaw, _yawTarget, t);
        _pitch = Mathf.Lerp(_pitch, _pitchTarget, t);

        // Distance eases in log space, so a notch in feels like a notch out.
        _distance = Mathf.Exp(Mathf.Lerp(Mathf.Log(_distance), Mathf.Log(_distanceTarget), t));

        if (Room is null) return;
        // Zooming is as quick as without it; only the room's own changes are eased, quickly in and slowly out.
        var left = RoomLeft();
        _limit = Mathf.Lerp(_limit, left, 1f - Mathf.Exp(-(left < _limit ? DrawInRate : LetOutRate) * delta));
    }

    /// <summary>The furthest the room allows in this direction; never closer than the wheel can go.</summary>
    private float RoomLeft()
        => Room is null ? Most : Mathf.Max(Nearest, Room.Allow(OnGround(_focus) + Vector3.Up * LookHeight(_distance), _yaw, _pitch, Most));

    /// <summary>The height looked at. The closer, the higher: from afar all of him, near to his face.</summary>
    private float LookHeight(float distance)
        => SubjectHeight is { } height ? Mathf.Lerp(height, 0.95f, Mathf.Clamp((distance - 1.2f) / 2.6f, 0f, 1f)) : 0f;

    /// <summary>The direction along the ground the camera looks in.</summary>
    private Vector3 Forward() => new(Mathf.Sin(_yaw), 0f, -Mathf.Cos(_yaw));

    private Vector3 Right() => new(Mathf.Cos(_yaw), 0f, Mathf.Sin(_yaw));

    private void Place()
    {
        var distance = Shown;
        var ground = OnGround(_focus) + Vector3.Up * LookHeight(distance);
        var back = -Forward() * (distance * Mathf.Cos(_pitch));
        var up = Vector3.Up * (distance * Mathf.Sin(_pitch));

        // Never inside a hill: a low camera behind a rise is lifted just clear of it.
        var position = ground + back + up;
        if (Terrain is not null)
        {
            position.Y = Mathf.Max(position.Y, (float)Terrain.Height(position.X, position.Z) + 1.5f);
        }

        else if (SubjectHeight is not null) position.Y = Mathf.Max(position.Y, 0.12f);

        var look = ground - position;
        Own = new LensPose(position, Mathf.Atan2(look.X, -look.Z), Mathf.Atan2(-look.Y, new Vector2(look.X, look.Z).Length()), FieldOfView);
        _camera.Position = position;
        _camera.LookAt(ground, Vector3.Up);
        _camera.Fov = FieldOfView;
        Shake();
    }

    private void Put(LensPose pose)
    {
        _camera.Position = pose.At;
        _camera.Basis = new Basis(Vector3.Up, -pose.Yaw) * new Basis(Vector3.Right, -pose.Pitch);
        _camera.Fov = pose.Lens;
        Shake();
    }

    private void Shake()
    {
        if (Jolt == Vector3.Zero && JoltRoll == 0f) return;
        _camera.Position += _camera.Basis * Jolt;
        _camera.RotateObjectLocal(Vector3.Back, JoltRoll);
    }
}

using System;
using Godot;

namespace Hexcom.Game;

// What the player's hand does to the camera: W A S D, the arrows and the edges of the screen push it, Q and E turn it an eighth of a circle, Page Up
// and Page Down tilt it, the mouse turns and tilts it freely with Alt or the middle button held, the wheel goes nearer and further, Home goes back to whoever is
// chosen and to how it usually looks. Nothing needs the middle button: not every mouse has a good one. Left and right click are for orders.
public sealed partial class TacticalCamera
{
    /// <summary>How much one notch of the wheel multiplies or divides the distance.</summary>
    private const float ZoomStep = 1.16f;

    /// <summary>How fast it is pushed, as a share of its distance each second: the ground then crosses the screen in about the same time from wherever it is seen.</summary>
    private const float PushRate = 0.95f;

    private const float Hurried = 2.2f, EdgePixels = 6f, RadiansPerPixel = 0.0045f, Eighth = Mathf.Pi / 4f;

    /// <summary>Held, a turning key goes on to the next eighth after so long.</summary>
    private const float Again = 0.42f;

    /// <summary>How far down it can be made to look, degrees, and how fast a key held tilts it, degrees a second.</summary>
    private const float Flattest = 22f, Steepest = 80f, TiltRate = 38f;

    /// <summary>A worn button lets go for an instant while it is held. Down again within so long, seconds, it was never up.</summary>
    private const float Patience = 0.15f;

    // The middle button is held, or Alt is; and Alt counts for nothing until it has been let go, for it was held as the window lost the keyboard or a page came up.
    private bool _button, _freely, _spent;
    private float _up;
    private Vector2 _missed;
    private Vector2 _returnTo;

    private bool _turning => _button || _freely;

    private Vector2? _rested;
    private float _heldFor;

    /// <summary>Whether turning takes the pointer and puts it back after. Off for a test with made-up events: the real pointer is somebody's.</summary>
    public bool HoldsPointer { get; set; } = true;

    /// <summary>Whether resting the cursor against the screen's edge pushes it.</summary>
    public bool EdgePanning { get; set; } = true;

    /// <summary>Whether the mouse is moving the camera: nothing else should then read the cursor as pointing at anything.</summary>
    public bool Dragging => _turning;

    /// <summary>A storey up or down was asked for: F and C, or the wheel with Ctrl.</summary>
    public event Action<int>? Storeyed;

    /// <summary>Back to whoever is chosen, as far away as it is, looking down as it usually does from there.</summary>
    public void Home()
    {
        if (Held) return;
        LookDown();
        _tilt.To = 0f;
        GlideTo(HomePoint?.Invoke() ?? Vector2.Zero);
    }

    /// <summary>One notch of the wheel in (positive) or out.</summary>
    public void Zoom(int notches)
    {
        if (Held) return;
        SinceTouched = 0f;
        if (_pitch is not null) _pitch = null;
        _away.To = Mathf.Log(_chosenDistance = Mathf.Clamp(Mathf.Exp(_away.To) / Mathf.Pow(ZoomStep, notches), Closest, Furthest));
    }

    /// <summary>To the next eighth of a circle, clockwise or against it.</summary>
    public void Turn(int by)
    {
        if (Held || _turning) return;
        SinceTouched = 0f;
        // Turned freely before, it goes to the next one that way, and not by a whole one from there.
        var at = _yaw.To / Eighth;
        _yaw.To = (by > 0 ? Mathf.Floor(at + 0.05f) + 1 : Mathf.Ceil(at - 0.05f) - 1) * Eighth;
    }

    /// <summary>Steeper by so much, or flatter, radians, as far as it goes.</summary>
    private void Tilt(float by)
    {
        var pitch = PitchFrom(Mathf.Exp(_away.To));
        _tilt.To = Mathf.Clamp(_tilt.To + by, Mathf.DegToRad(Flattest) - pitch, Mathf.DegToRad(Steepest) - pitch);
    }

    private void Swing(Vector2 by)
    {
        _yaw.To += by.X * RadiansPerPixel;
        Tilt(by.Y * RadiansPerPixel * 0.6f);
    }

    /// <summary>The mouse takes the camera or lets it go, and the pointer is then where it was.</summary>
    /// <param name="back">Not if it is over another window by now.</param>
    private void Grip(bool button, bool freely, bool back = true)
    {
        var had = _turning;
        (_button, _freely) = (button, freely);
        if (!_button) (_up, _missed) = (0f, Vector2.Zero);
        if (had == _turning) return;
        SinceTouched = 0f;
        if (!HoldsPointer) return;
        if (_turning)
        {
            _returnTo = GetViewport().GetMousePosition();
            Input.MouseMode = Input.MouseModeEnum.Captured;
            return;
        }
        Input.MouseMode = Input.MouseModeEnum.Visible;
        // The viewport's own, which knows how far the layout is stretched: Input's wants pixels of the window.
        if (back) GetViewport().WarpMouse(_returnTo);
    }

    /// <summary>Whether Alt is held, and whether the middle button has been up for too long to have been held all the while.</summary>
    private void ReadGrip(float delta)
    {
        var held = Input.IsActionPressed(Bindings.Freely);
        if (!held) _spent = false;
        else if (_freely && (!Listening || Held)) _spent = true;
        var freely = held && !_spent && ControlsEnabled && Listening && !Held;
        if (freely != _freely) Grip(_button, freely);
        if (_up > 0f && (_up -= delta) <= 0f) Grip(false, _freely);
    }

    public override void _Notification(int what)
    {
        // Alt+Tab: that Alt is let go is told to the other window, and the pointer is wanted there.
        if (what != NotificationApplicationFocusOut) return;
        _spent = true;
        Grip(false, false, back: false);
    }

    private void Touched()
    {
        SinceTouched = 0f;
        if (!Gliding) return;
        Gliding = false;
        // It stops where it is, and not where it was going.
        (_east.To, _south.To) = (_east.Now + _east.Speed / ByHand, _south.Now + _south.Speed / ByHand);
    }

    private void ReadKeys(float delta)
    {
        var turn = (Input.IsActionPressed(Bindings.TurnRight) ? 1 : 0) - (Input.IsActionPressed(Bindings.TurnLeft) ? 1 : 0);
        if (turn == 0) _heldFor = 0f;
        else
        {
            if (_heldFor == 0f || _heldFor >= Again) { Turn(turn); _heldFor = 0f; }
            _heldFor += delta;
        }
        var tilt = (Input.IsActionPressed(Bindings.Steeper) ? 1 : 0) - (Input.IsActionPressed(Bindings.Flatter) ? 1 : 0);
        if (tilt != 0)
        {
            SinceTouched = 0f;
            Tilt(Mathf.DegToRad(TiltRate) * tilt * delta);
        }
        if (Input.IsActionJustPressed(Bindings.Home)) Home();
        if (Input.IsActionJustPressed(Bindings.Higher)) Storeyed?.Invoke(1);
        if (Input.IsActionJustPressed(Bindings.Lower)) Storeyed?.Invoke(-1);
    }

    /// <summary>How fast it is pushed over the ground and which way, metres a second.</summary>
    private Vector2 Pushed()
    {
        var push = Input.GetVector(Bindings.Left, Bindings.Right, Bindings.Back, Bindings.Forward);
        if (push == Vector2.Zero) push = AtTheEdge();
        if (push == Vector2.Zero) return push;
        Touched();
        var way = (Right() * push.X + Forward() * push.Y) * (Mathf.Exp(_away.To) * PushRate * (Input.IsActionPressed(Bindings.Fast) ? Hurried : 1f));
        return new Vector2(way.X, way.Z);
    }

    private Vector2 AtTheEdge()
    {
        if (!EdgePanning || _turning || !GetWindow().HasFocus()) return Vector2.Zero;
        var mouse = GetViewport().GetMousePosition();
        var size = GetViewport().GetVisibleRect().Size;
        if (mouse.X < 0 || mouse.Y < 0 || mouse.X > size.X || mouse.Y > size.Y) return Vector2.Zero;
        var push = new Vector2((mouse.X > size.X - EdgePixels ? 1 : 0) - (mouse.X < EdgePixels ? 1 : 0), (mouse.Y < EdgePixels ? 1 : 0) - (mouse.Y > size.Y - EdgePixels ? 1 : 0));
        if (_rested is { } rested && mouse.DistanceTo(rested) < 4f) return Vector2.Zero;
        _rested = null;
        return push.Normalized();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!ControlsEnabled) return;
        switch (@event)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown, Pressed: true } wheel:
                var by = wheel.ButtonIndex == MouseButton.WheelUp ? 1 : -1;
                if (wheel.CtrlPressed) Storeyed?.Invoke(by); else Zoom(by);
                break;
            case InputEventMouseButton { ButtonIndex: MouseButton.Middle, Pressed: true } when !Held:
                // What the mouse went meanwhile belongs to it too.
                if (_button) Swing(_missed);
                (_up, _missed) = (0f, Vector2.Zero);
                Grip(true, _freely);
                break;
            // Let go it is heard also when something else has the lens by now.
            case InputEventMouseButton { ButtonIndex: MouseButton.Middle, Pressed: false } when _button:
                _up = Patience;
                break;
            case InputEventMouseMotion motion when _turning && !Held:
                if (_up > 0f && !_freely) _missed += motion.Relative; else Swing(motion.Relative);
                break;
        }
    }
}

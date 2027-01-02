using System;
using Godot;

namespace Hexcom.Game;

// What the player's hand does to the camera: W A S D, the arrows and the edges of the screen push it, Q and E turn it an eighth of a circle, the middle button
// held turns it freely, the wheel goes nearer and further, Home goes back to whoever is chosen. Left and right click are for orders.
public sealed partial class TacticalCamera
{
    /// <summary>How much one notch of the wheel multiplies or divides the distance.</summary>
    private const float ZoomStep = 1.16f;

    /// <summary>How fast it is pushed, as a share of its distance each second: the ground then crosses the screen in about the same time from wherever it is seen.</summary>
    private const float PushRate = 0.95f;

    private const float Hurried = 2.2f, EdgePixels = 6f, RadiansPerPixel = 0.0045f, Eighth = Mathf.Pi / 4f;

    /// <summary>Held, a turning key goes on to the next eighth after so long.</summary>
    private const float Again = 0.42f;

    private bool _turning;
    private Vector2 _returnTo;
    private Vector2? _rested;
    private float _heldFor;

    /// <summary>Whether turning takes the pointer and puts it back after. Off for a test with made-up events: the real pointer is somebody's.</summary>
    public bool HoldsPointer { get; set; } = true;

    /// <summary>Whether resting the cursor against the screen's edge pushes it.</summary>
    public bool EdgePanning { get; set; } = true;

    /// <summary>Whether a mouse button is moving the camera: nothing else should then read the cursor as pointing at anything.</summary>
    public bool Dragging => _turning;

    /// <summary>A storey up or down was asked for: F and C, or the wheel with Ctrl.</summary>
    public event Action<int>? Storeyed;

    /// <summary>Back to whoever is chosen, as far away as it is.</summary>
    public void Home()
    {
        if (Held) return;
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
        _tilt.To = 0f;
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
            case InputEventMouseButton { ButtonIndex: MouseButton.Middle, Pressed: true } button when !Held:
                SinceTouched = 0f;
                (_turning, _returnTo) = (true, button.Position);
                if (HoldsPointer) Input.MouseMode = Input.MouseModeEnum.Captured;
                break;
            // Let go it is heard also when something else has the lens by now.
            case InputEventMouseButton { ButtonIndex: MouseButton.Middle, Pressed: false } when _turning:
                _turning = false;
                if (!HoldsPointer) break;
                Input.MouseMode = Input.MouseModeEnum.Visible;
                // The viewport's own, which knows how far the layout is stretched: Input's wants pixels of the window.
                GetViewport().WarpMouse(_returnTo);
                break;
            case InputEventMouseMotion motion when _turning && !Held:
                _yaw.To += motion.Relative.X * RadiansPerPixel;
                var pitch = PitchFrom(Mathf.Exp(_away.To));
                _tilt.To = Mathf.Clamp(_tilt.To + motion.Relative.Y * RadiansPerPixel * 0.6f, Mathf.DegToRad(22f) - pitch, Mathf.DegToRad(80f) - pitch);
                break;
        }
    }
}

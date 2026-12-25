using Godot;
using Hexcom.Game.Fx;

namespace Hexcom.Game.Play;

/// <summary>
/// Takes the camera to what matters when it is off the screen, and otherwise leaves it alone. The player's hand always wins: nothing here
/// moves the camera while they are moving it or just after.
/// </summary>
public sealed class CameraWork
{
    /// <summary>How long after the player last moved the camera it is still theirs, seconds.</summary>
    private const float HandsOff = 1.2f;

    private readonly TacticalCamera _camera;

    public CameraWork(TacticalCamera camera) => _camera = camera;

    /// <summary>The player's preference; a capture or a bot run keeps it on.</summary>
    public bool Follow { get; set; } = true;

    /// <summary>Whether the battle should wait for the camera to arrive.</summary>
    public bool OnItsWay => _camera.Gliding;

    /// <summary>Go and look at a place unless it is comfortably on the screen already.</summary>
    /// <param name="margin">The share of the screen's edge that does not count as comfortably on.</param>
    public void Look(Vector3 at, float margin = 0.14f, bool always = false)
    {
        if (!Follow && !always) return;
        if (_camera.SinceTouched < HandsOff && !always) return;
        if (OnScreen(at, margin)) return;
        _camera.GlideTo(new Vector2(at.X, at.Z));
    }

    /// <summary>Look at two places at once if they fit, or at the first of them.</summary>
    public void LookAtBoth(Vector3 first, Vector3 second)
    {
        if (OnScreen(first, 0.1f) && OnScreen(second, 0.1f)) return;
        var near = first.DistanceTo(second) < _camera.Distance * 0.9f;
        Look(near ? (first + second) / 2f : first, near ? 0.3f : 0.14f);
    }

    /// <summary>Look at two places with the lower part of the screen taken by a panel: both should come out above it.</summary>
    public void LookAbove(Vector3 first, Vector3 second)
    {
        if (_camera.SinceTouched < HandsOff || (High(first) && High(second))) return;
        var near = first.DistanceTo(second) < _camera.Distance * 1.1f;
        var middle = near ? (first + second) / 2f : first;
        // Aim nearer than the middle, so that the middle comes out in the upper half.
        var lens = _camera.Lens.GlobalPosition;
        var back = new Vector3(lens.X - middle.X, 0f, lens.Z - middle.Z).Normalized() * _camera.Distance * 0.3f;
        _camera.GlideTo(new Vector2(middle.X + back.X, middle.Z + back.Z));

        bool High(Vector3 at) => OnScreen(at, 0.12f) && _camera.Lens.UnprojectPosition(at).Y < _camera.Lens.GetViewport().GetVisibleRect().Size.Y * 0.6f;
    }

    /// <summary>Whether a place can be seen clear of the screen's edges and of the panels along its top and bottom.</summary>
    public bool OnScreen(Vector3 at, float margin)
    {
        var lens = _camera.Lens;
        if (lens.IsPositionBehind(at)) return false;
        var size = lens.GetViewport().GetVisibleRect().Size;
        var point = lens.UnprojectPosition(at) / size;
        return point.X > margin && point.X < 1f - margin && point.Y > margin + 0.03f && point.Y < 1f - margin - 0.12f;
    }

    public void Jolt(Shake shake)
    {
        _camera.Jolt = shake.Offset;
        _camera.JoltRoll = shake.RollRadians;
    }
}

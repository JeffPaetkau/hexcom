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

    /// <summary>The camera behind one of ours. While it holds the lens nothing here moves it.</summary>
    public Shoulder? Behind { get; set; }

    private bool Free => Behind is not { Holding: true };

    /// <summary>Whether the battle should wait for the camera to arrive.</summary>
    public bool OnItsWay => Free && _camera.Gliding;

    /// <summary>
    /// Where the camera puts what it goes to, and where it lets things be. Both begin below the turn strip and the caption of a shot, with
    /// room for the tag over a man's head.
    /// </summary>
    private static readonly Rect2 Clear = new(0.12f, 0.31f, 0.76f, 0.45f), Roomy = new(0.06f, 0.26f, 0.88f, 0.55f);

    private const float Furthest = 62f;

    public float Away => Free ? _camera.Distance : Behind!.Away;

    /// <summary>Go and look at a place unless it is comfortably on the screen already.</summary>
    public void Look(Vector3 at) => Show(Roomy, at);

    /// <summary>One of ours is up: get him well on to the screen, with some of the ground he is headed for.</summary>
    public void Greet(Vector3 at, Vector3 goal)
    {
        var way = goal - at;
        way.Y = 0f;
        var ahead = at + way.LimitLength(14f);
        if (!Free) return;
        // Two men far apart may have sent it a long way back; it comes in again for the next turn.
        if (_camera.Distance > _camera.ChosenDistance * 1.2f || !Inside(new Rect2(0.2f, 0.3f, 0.6f, 0.44f), at) || !Inside(Clear, ahead)) Go(Clear, false, at, ahead);
    }

    /// <summary>The same, but only when he is all but off it: for one of ours on the move.</summary>
    public void Keep(Vector3 at) => Show(new Rect2(0.08f, 0.25f, 0.84f, 0.55f), at);

    /// <summary>Get two places into the free middle of the screen, stepping back if they are far apart.</summary>
    /// <param name="asked">The player asked for it, by aiming: their hand on the camera a moment ago does not count against it.</param>
    public void LookAtBoth(Vector3 first, Vector3 second, bool asked = false)
    {
        if (!Free || Inside(Roomy, first) && Inside(Roomy, second)) return;
        Go(Clear, asked, first, second);
    }

    /// <summary>Look at two places within the part of the screen the interface leaves free, in its own units.</summary>
    /// <param name="slack">Leave the camera be as long as both are anywhere in it, and not only when they are well inside.</param>
    public void LookWithin(Rect2 free, Vector3 first, Vector3 second, bool slack = false)
    {
        if (!Free) return;
        var size = _camera.Lens.GetViewport().GetVisibleRect().Size;
        var part = new Rect2(free.Position / size, free.Size / size);
        var inner = part.GrowIndividual(-part.Size.X * 0.08f, -part.Size.Y * 0.16f, -part.Size.X * 0.08f, -part.Size.Y * 0.08f);
        var enough = slack ? part.GrowIndividual(-0.03f, -0.07f, -0.03f, -0.02f) : inner;
        if (!Inside(enough, first) || !Inside(enough, second)) Go(inner, true, first, second);
    }

    private void Show(Rect2 enough, Vector3 at)
    {
        if (Free && !Inside(enough, at)) Go(Clear, false, at);
    }

    private void Go(Rect2 part, bool asked, params Vector3[] places)
    {
        if (!asked && (!Follow || _camera.SinceTouched < HandsOff)) return;
        var (focus, distance) = _camera.Fit(places, part, Furthest);
        _camera.GlideTo(focus, distance);
    }

    private bool Inside(Rect2 part, Vector3 at)
    {
        var lens = _camera.Lens;
        return !lens.IsPositionBehind(at) && part.HasPoint(lens.UnprojectPosition(at) / lens.GetViewport().GetVisibleRect().Size);
    }

    public void Jolt(Shake shake)
    {
        _camera.Jolt = shake.Offset;
        _camera.JoltRoll = shake.RollRadians;
    }
}

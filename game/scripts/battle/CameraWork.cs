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

    /// <summary>Something else has the lens, as in a shot seen from close by: nothing here moves it then.</summary>
    private bool Free => _camera.Holder is not { Holding: true };

    /// <summary>Whether the battle should wait for the camera to arrive.</summary>
    public bool OnItsWay => Free && _camera.Gliding;

    /// <summary>
    /// Where the camera puts what it goes to, and where it lets things be. He comes a little above the middle, for the heads
    /// of the enemies in sight stand below it, and above there is room for his tag.
    /// </summary>
    private static readonly Rect2 Clear = new(0.12f, 0.24f, 0.76f, 0.42f), Roomy = new(0.06f, 0.17f, 0.88f, 0.58f);

    private const float Furthest = TacticalCamera.Furthest;

    public float Away => Free ? _camera.Distance : 4f;

    /// <summary>Go and look at a place unless it is comfortably on the screen already.</summary>
    public void Look(Vector3 at) => Show(Roomy, at);

    /// <summary>
    /// One of ours is up: he comes into the middle of the screen, wherever it was looking and however lately the player moved it. The hand was on
    /// the camera for the man before him. Only a button held down on it at this moment is let be.
    /// </summary>
    /// <param name="settled">His order is asked for now: back to him, if what was seen in between took the camera elsewhere and the player has not.</param>
    public void Greet(Vector3 at, bool settled = false)
    {
        if (!Free || !Follow || _camera.Dragging) return;
        var since = (Time.GetTicksMsec() - _greeted) / 1000f;
        if (settled && _greeted > 0 && _camera.SinceTouched < since) return;
        _greeted = settled ? 0 : Time.GetTicksMsec();
        var (focus, distance) = _camera.Fit(new[] { at }, Clear, Furthest);
        _camera.GlideTo(focus, distance, firm: true);
    }

    /// <summary>When the last of ours was greeted as his turn began, and has not been asked for an order yet.</summary>
    private ulong _greeted;

    /// <summary>The same, but only when he is all but off it: for one of ours on the move.</summary>
    public void Keep(Vector3 at) => Show(new Rect2(0.08f, 0.17f, 0.84f, 0.58f), at);

    /// <summary>Whether that place is on the screen.</summary>
    public bool Sees(Vector3 at) => Inside(new Rect2(0, 0, 1, 1), at);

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

    /// <summary>A shot across the whole station has to be seen whole, further off than the wheel goes.</summary>
    private const float FurthestShot = 72f;

    private (Vector2 Focus, float Yaw, float Distance, ulong At)? _before;

    /// <summary>
    /// He takes aim: both on the screen, he low and the other above the middle, turned by eighths if it looks across or against the shot.
    /// Where it was is kept for <see cref="Back"/>.
    /// </summary>
    public void Aim(Rect2 free, Vector3 shooter, Vector3 target)
    {
        if (!Free || _camera.Dragging) return;
        var (focus, yaw, distance) = _camera.Stand;
        _before ??= (focus, yaw, distance, 0);
        _before = _before.Value with { At = Time.GetTicksMsec() };
        var along = Mathf.DegToRad(Bearings.From(shooter, target));
        if (Mathf.Abs(Mathf.AngleDifference(yaw, along)) > Mathf.DegToRad(40f)) _camera.Face(Mathf.Round(along / (Mathf.Pi / 4f)) * (Mathf.Pi / 4f));
        var size = _camera.Lens.GetViewport().GetVisibleRect().Size;
        // Above there is room for the other's tag, and below for the heads of those in sight.
        var part = new Rect2(free.Position / size, free.Size / size).GrowIndividual(-0.06f, -0.09f, -0.05f, -0.13f);
        var (to, away) = _camera.Fit(new[] { shooter, target }, part, FurthestShot);
        _camera.GlideTo(to, away, firm: true);
    }

    /// <summary>He has thought better of it: back to where it was, unless the player has moved it since.</summary>
    public void Back()
    {
        if (_before is not { } was) return;
        _before = null;
        if (!Free || _camera.SinceTouched < (Time.GetTicksMsec() - was.At) / 1000f) return;
        _camera.Face(was.Yaw);
        _camera.GlideTo(was.Focus, was.Distance, firm: true);
    }

    /// <summary>Him in the lower half, and before him the way he has to go; by eighths, as the player turns it.</summary>
    /// <param name="atOnce">The picture is somewhere else, and comes back to it so.</param>
    public void Toward(Vector3 him, Vector3 goal, bool atOnce)
    {
        var along = Mathf.Round(Mathf.DegToRad(Bearings.From(him, goal)) / (Mathf.Pi / 4f)) * (Mathf.Pi / 4f);
        var ahead = him + (goal - him).LimitLength(5f);
        var (_, _, distance) = _camera.Stand;
        (_before, _glanced) = (null, null);
        if (atOnce)
        {
            _camera.Set(new Vector2(ahead.X, ahead.Z), Mathf.RadToDeg(along), null, distance);
            _camera.Settle();
            return;
        }
        if (!Follow) return;
        _camera.Face(along);
        _camera.GlideTo(new Vector2(ahead.X, ahead.Z), distance);
    }

    /// <summary>Where it was before the player looked over to somebody, and whether it has gone at all.</summary>
    private (Vector2 Focus, float Distance, ulong At)? _glanced;

    /// <summary>
    /// The player points at the name of somebody off the screen: over to him, turned as it is, and with null back again. One after the other goes from him to
    /// him and then back to where it began; a hand of the player on the camera meanwhile, and it stays. Who can be seen anyway is not gone to.
    /// </summary>
    public void Glance(Vector3? at)
    {
        if (at is { } place)
        {
            if (!Free || _camera.Dragging || Inside(Roomy, place)) return;
            var (focus, _, distance) = _camera.Stand;
            _glanced = (_glanced?.Focus ?? focus, _glanced?.Distance ?? distance, Time.GetTicksMsec());
            var (to, _) = _camera.Fit(new[] { place }, Clear, Furthest);
            _camera.GlideTo(to, distance, firm: true);
            return;
        }
        if (_glanced is not { } was) return;
        _glanced = null;
        if (!Free || _camera.SinceTouched < (Time.GetTicksMsec() - was.At) / 1000f) return;
        _camera.GlideTo(was.Focus, was.Distance, firm: true);
    }

    /// <summary>He has fired: it goes on from where it is.</summary>
    public void Forget() => (_before, _glanced) = (null, null);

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
        // So near to a head a little is much.
        _camera.Jolt = shake.Offset * (Free ? 1f : 0.3f);
        _camera.JoltRoll = shake.RollRadians * (Free ? 1f : 0.5f);
    }
}

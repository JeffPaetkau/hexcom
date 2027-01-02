using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Hexcom.Game.Soldiers;

public partial class Soldier
{
    /// <summary>What the core looks like, with its middle at the origin and upright: the same one that stood in its stand. Null: a plain case.</summary>
    public static Func<Node3D?>? CoreLooks { get; set; }

    private Node3D? _inHands, _onBack;
    private float _laden, _bobs = 0.9f;

    internal WeaponSpec Weapon => _weapon;

    internal Vector3 ChestAt => _solver.ChestFrame.Origin;

    internal Vector3 ChestPoint(Vector3 off) => GlobalTransform * (_solver.ChestFrame * off);

    internal Basis ChestTurn => (GlobalBasis * _solver.ChestFrame.Basis).Orthonormalized();

    /// <summary>He breaks a pane with the butt and clears the lower edge, a second and a half in all. <paramref name="pane"/> is where it is hit, in the world, <paramref name="into"/> the way through it.</summary>
    public Task BreakPane(Vector3 pane, Vector3 into, float sill, Action? breaks = null, Action<Vector3>? sweeps = null) => Do(new PaneBlow(pane, into, sill, breaks, sweeps), lower: true);

    /// <summary>He takes the core from where it stands and puts it on his back, 3 s. <paramref name="off"/>: it has left its stand.</summary>
    public Task LiftCore(Vector3 core, Action? off = null) => Do(new CoreLift(core, off), lower: true);

    public string HandlesHow => (_motion as CoreLift)?.Off(this) ?? "";

    /// <summary>He is at one of these.</summary>
    public Task HandToDoor(Func<Vector3> at, Vector3 into, Action? moves) => Do(new DoorHand(at, into, moves));

    /// <summary>For checks: how far his palm was from the leaf when it began to move, metres; negative if it has not, null if he has no hand on a door.</summary>
    public float? MissedDoor => (_motion as DoorHand)?.Missed;

    public bool Handles => _motion is PaneBlow or CoreLift || _queue.Any(m => m is PaneBlow or CoreLift);

    /// <summary>He has the core: on his back, and he walks heavier for it.</summary>
    public void SetCarrying(bool core)
    {
        if (core && _queue.Concat(_motion is { } m ? new[] { m } : Array.Empty<Motion>()).Any(at => at is CoreLift { Time: < CoreLift.On })) return;
        _laden = core ? 1 : 0;
        if (!core) { _onBack?.QueueFree(); _onBack = null; _body?.Carry(false); return; }
        if (_onBack != null || _body is not { } body) return;
        if (CoreLooks?.Invoke() is not { } thing) { body.Carry(true); return; }
        _onBack = body.OnBack(thing, new Transform3D(Basis.Identity, CoreLift.Seat));
    }

    internal void HoldCore(bool on)
    {
        if (!on) { _inHands?.QueueFree(); _inHands = null; return; }
        if (_inHands != null || CoreLooks?.Invoke() is not { } thing) return;
        thing.TopLevel = true;
        AddChild(_inHands = thing);
    }

    internal void PutCore(Vector3 at, Basis turned) { if (_inHands is { } thing) thing.GlobalTransform = new Transform3D(turned, at); }

    /// <summary>Twenty kilograms on his back: he leans under them, and they bring him down further with every step.</summary>
    private void Laden(ref Pose p, float life)
    {
        _bobs = Mathf.Lerp(_bobs, p.Pelvis.Y, 1 - Mathf.Exp(-life / 0.5f));
        if (_laden <= 0 || _motion is CoreLift) return;
        p.Pelvis.Y += (p.Pelvis.Y - _bobs) * 0.55f * _walking - 0.018f;
        p.Hip.X += 4 + 2 * _walking; p.Chest.X += 7 + 3 * _walking; p.Head.X += 2;
    }
}

using System.Linq;
using Godot;

namespace Hexcom.Game.Play;

// The place for a picture is looked for before it begins, and the man it is of moves in it: back into his cover, or a foot down when he is hit. Whoever holds a camera
// takes a step then, and keeps his eye on him.
public sealed partial class ActionCamera
{
    /// <summary>How fast that step is, metres in a second: it has to be done before he is hit, a third of a second after the cut.</summary>
    private const float Stepping = 2.6f;

    private Vector3 _step, _stepTo;
    private Actor? _stepFor;

    /// <summary>Where the lens was last.</summary>
    private Vector3 _stands;

    private LensPose Aside(LensPose lens, float delta)
    {
        var now = Step(lens, delta);
        _stands = now.At;
        return now;
    }

    private LensPose Step(LensPose lens, float delta)
    {
        if (_since <= delta || _stepFor != Of) (_step, _stepTo, _stepFor) = (Vector3.Zero, Vector3.Zero, Of);
        // Of a burst he is lost in the dust anyway, and on the way to somebody new nobody is shot at.
        if (_bursts || _flight is not null || Of is not { Down: false } man) return Stepped(lens);
        if (!Seen(lens.At + _stepTo, man))
        {
            var right = Level(HeadOf(man) - lens.At).Cross(Vector3.Up);
            var ways = from up in new[] { 0f, 0.35f, 0.7f, 1.1f } from side in new[] { 0f, 0.3f, -0.3f, 0.6f, -0.6f, 0.95f, -0.95f, 1.3f, -1.3f } select right * side + Vector3.Up * up;
            var there = ways.OrderBy(w => w.DistanceTo(_step)).Cast<Vector3?>().FirstOrDefault(w => Room(lens.At, w!.Value) && Seen(lens.At + w.Value, man));
            // If there is none it stays where it is.
            if (there is { } found) _stepTo = found;
        }
        _step += ((_stepTo - _step) * (1 - Mathf.Exp(-delta / 0.08f))).LimitLength(Stepping * delta);
        return Stepped(lens);

        LensPose Stepped(LensPose was)
        {
            if (_step.LengthSquared() < 1e-6f || Of is not { } of) return was;
            LensPose before = Pose(was.At, HeadOf(of), was.Lens), after = Pose(was.At + _step, HeadOf(of), was.Lens);
            return was with { At = was.At + _step, Yaw = was.Yaw + Mathf.AngleDifference(before.Yaw, after.Yaw), Pitch = was.Pitch + after.Pitch - before.Pitch };
        }
    }

    /// <summary>His head and both shoulders, with room for what a hit does to him, past things and past whoever it looks over the shoulder of.</summary>
    private bool Seen(Vector3 from, Actor man)
    {
        var head = HeadOf(man);
        var beside = Level(head - from).Cross(Vector3.Up) * 0.24f;
        foreach (var at in new[] { head, head + Vector3.Down * 0.33f - beside, head + Vector3.Down * 0.33f + beside })
        {
            if (_drawn(from, at - from.DirectionTo(at) * 0.25f, Opens) is not null) return false;
            if (_by is { Down: false } by && Geometry3D.GetClosestPointsBetweenSegments(from, at, HeadOf(by) + Vector3.Up * 0.05f, HeadOf(by) + Vector3.Down * 0.15f) is { Length: 2 } two && two[0].DistanceTo(two[1]) < 0.2f) return false;
        }
        return true;
    }

    /// <summary>The picture is of him, and he is no longer to be seen in it well enough for a hit: nor would a step help, or it had been taken.</summary>
    public bool Loses(Actor man) => Holding && _flight is null && Of == man && !Seen(_stands, man);

    private bool Room(Vector3 from, Vector3 step)
        => step.LengthSquared() < 1e-4f || _solids.First(from, step.Normalized(), step.Length() + OffWalls) is null && _solids.Depth(from + step) < -0.1f && _solids.Roof(from, from + step, Opens) is null;
}

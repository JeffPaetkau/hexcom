using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Hexcom.Game.Motion;

/// <summary>
/// A skeleton as numbers: a base pose, the pose being built on it, and where that puts every joint. Movement is worked out here and
/// only the finished pose is written to the engine's skeleton.
/// </summary>
/// <remarks>
/// Everything is in the model's own space: +X his left, +Y up, +Z the way he faces, metres. Rotations are given as a turn away from
/// the base pose, in that space, so "the chest leans two degrees forward" means the same for every bone and every rig.
/// </remarks>
public sealed class Body
{
    private readonly Skeleton3D _skeleton;
    private readonly int[] _parent, _order;
    private readonly int[][] _below;
    private readonly Vector3[] _offset;
    private readonly Quaternion[] _baseLocal, _local;

    /// <summary>The base pose: every bone's turn and every joint's place.</summary>
    public Quaternion[] BaseTurn { get; }
    public Vector3[] BaseAt { get; }

    /// <summary>The pose being built.</summary>
    public Quaternion[] Turn { get; }
    public Vector3[] At { get; }

    /// <param name="skeleton">The skeleton to read bones and proportions from.</param>
    /// <param name="pose">A clip whose first frame is the base pose; bones it does not hold stay at rest.</param>
    public Body(Skeleton3D skeleton, Animation? pose)
    {
        _skeleton = skeleton;
        var count = skeleton.GetBoneCount();
        _parent = new int[count];
        _offset = new Vector3[count];
        _baseLocal = new Quaternion[count];
        BaseTurn = new Quaternion[count];
        BaseAt = new Vector3[count];
        Turn = new Quaternion[count];
        At = new Vector3[count];
        for (var i = 0; i < count; i++)
        {
            _parent[i] = skeleton.GetBoneParent(i);
            var rest = skeleton.GetBoneRest(i);
            _offset[i] = rest.Origin;
            _baseLocal[i] = rest.Basis.Orthonormalized().GetRotationQuaternion().Normalized();
        }
        for (var track = 0; track < (pose?.GetTrackCount() ?? 0); track++)
        {
            var path = pose!.TrackGetPath(track);
            var bone = path.GetSubNameCount() > 0 ? skeleton.FindBone(path.GetSubName(0)) : -1;
            if (bone < 0) continue;
            if (pose.TrackGetType(track) == Animation.TrackType.Rotation3D) _baseLocal[bone] = pose.RotationTrackInterpolate(track, 0).Normalized();
            if (pose.TrackGetType(track) == Animation.TrackType.Position3D) _offset[bone] = pose.PositionTrackInterpolate(track, 0);
        }
        // Parents before children, whatever order the file has them in.
        _order = Enumerable.Range(0, count).OrderBy(Depth).ToArray();
        _below = Enumerable.Range(0, count).Select(top => _order.Where(b => Hangs(b, top)).ToArray()).ToArray();
        _local = (Quaternion[])_baseLocal.Clone();
        _baseOffset = (Vector3[])_offset.Clone();
        Solve();
        Turn.CopyTo(BaseTurn, 0);
        At.CopyTo(BaseAt, 0);
    }

    private readonly Vector3[] _baseOffset;

    private bool Hangs(int bone, int from) => bone == from || (_parent[bone] >= 0 && Hangs(_parent[bone], from));

    private int Depth(int bone) => _parent[bone] < 0 ? 0 : 1 + Depth(_parent[bone]);

    /// <summary>A bone by name; -1 for none, which every method here takes as "leave it out".</summary>
    public int Find(string? name) => name is null ? -1 : _skeleton.FindBone(name);

    public int Parent(int bone) => _parent[bone];

    /// <summary>Back to the base pose, to build the next moment from.</summary>
    public void Reset()
    {
        _baseLocal.CopyTo(_local, 0);
        _baseOffset.CopyTo(_offset, 0);
        Solve();
    }

    /// <summary>Puts every joint where the turns set so far say.</summary>
    public void Solve() => Solve(_order);

    /// <summary>The same for one bone and all that hangs from it, when nothing else has moved since the last time.</summary>
    public void Solve(int bone) => Solve(_below[bone]);

    private void Solve(int[] bones)
    {
        foreach (var bone in bones)
        {
            var parent = _parent[bone];
            if (parent < 0)
            {
                Turn[bone] = _local[bone];
                At[bone] = _offset[bone];
            }
            else
            {
                Turn[bone] = (Turn[parent] * _local[bone]).Normalized();       // rounding adds up along the chain, and the engine refuses a turn that is a hair long
                At[bone] = At[parent] + Turn[parent] * _offset[bone];
            }
        }
    }

    /// <summary>Moves the bone everything hangs from.</summary>
    public void Place(int root, Vector3 at, Quaternion turn)
    {
        _offset[root] = at;
        _local[root] = turn.Normalized();
    }

    /// <summary>Points a bone in the model's space, given what its parent does (<see cref="Turn"/> of the parent must be current).</summary>
    public void Aim(int bone, Quaternion turn)
    {
        Turn[bone] = turn.Normalized();
        _local[bone] = (Turn[_parent[bone]].Inverse() * Turn[bone]).Normalized();
    }

    /// <summary>Adds a turn in the bone's own axes on top of what it has.</summary>
    public void Bend(int bone, Quaternion by)
    {
        if (bone >= 0) _local[bone] = (_local[bone] * by).Normalized();
    }

    /// <summary>
    /// Turns a run of bones, each a share of the way from one turn to another, both away from the base pose. The shares are how much of
    /// the way has been covered once that bone is reached, so the last is normally 1.
    /// </summary>
    public void Spread(IReadOnlyList<int> bones, IReadOnlyList<float> covered, Quaternion from, Quaternion to)
    {
        for (var i = 0; i < bones.Count; i++) Aim(bones[i], from.Slerp(to, covered[i]) * BaseTurn[bones[i]]);
        Solve(bones[0]);
    }

    /// <summary>Hands the pose to the engine.</summary>
    public void Write()
    {
        foreach (var bone in _order)
        {
            _skeleton.SetBonePoseRotation(bone, _local[bone]);
            if (_parent[bone] < 0) _skeleton.SetBonePosePosition(bone, _offset[bone]);
        }
    }
}

/// <summary>
/// A limb of two lengths, hip to ankle or shoulder to wrist: put its end somewhere and the middle joint folds to suit.
/// </summary>
/// <remarks>
/// Solved exactly rather than with the engine's TwoBoneIK3D, because the planted feet and the grips are tested to two millimetres, the
/// rig has a twist bone in each half (each half moves as one rigid piece here), and the hold has to be known before the arms are bent.
/// </remarks>
public sealed class Limb
{
    private readonly Body _body;
    private readonly int _upper, _lower, _end;
    private readonly Vector3 _bend0;
    private readonly Quaternion _upper0, _lower0;

    public Limb(Body body, int upper, int lower, int end)
    {
        (_body, _upper, _lower, _end) = (body, upper, lower, end);
        var (a, b, c) = (body.BaseAt[upper], body.BaseAt[lower], body.BaseAt[end]);
        UpperLength = a.DistanceTo(b);
        LowerLength = b.DistanceTo(c);
        var along = (c - a).Normalized();
        _bend0 = (b - a - along * (b - a).Dot(along)).Normalized();
        var hinge = along.Cross(_bend0);
        _upper0 = (Frame(b - a, hinge).Inverse() * body.BaseTurn[upper]).Normalized();
        _lower0 = (Frame(c - b, hinge).Inverse() * body.BaseTurn[lower]).Normalized();
    }

    public float UpperLength { get; }
    public float LowerLength { get; }

    /// <summary>Which way the knee or elbow points in the base pose, square to the line from the limb's start to its end.</summary>
    public Vector3 BaseBend => _bend0;

    /// <summary>How far the limb reaches with the middle joint bent this much.</summary>
    public float Reach(float bendDegrees)
        => MathF.Sqrt(UpperLength * UpperLength + LowerLength * LowerLength + 2f * UpperLength * LowerLength * MathF.Cos(Mathf.DegToRad(bendDegrees)));

    /// <summary>The middle joint's bend, degrees, with the limb's ends this far apart.</summary>
    public float BendAt(float distance)
        => Mathf.RadToDeg(MathF.Acos(Math.Clamp((distance * distance - UpperLength * UpperLength - LowerLength * LowerLength) / (2f * UpperLength * LowerLength), -1f, 1f)));

    /// <summary>
    /// Bends the limb so its end is at <paramref name="end"/> with the middle joint towards <paramref name="bend"/>, then gives the end
    /// bone its own turn. Returns the middle joint's bend in degrees.
    /// </summary>
    public float Solve(Vector3 end, Vector3 bend, Quaternion endTurn)
    {
        var start = _body.At[_upper];
        var span = end - start;
        var distance = MathF.Min(span.Length(), UpperLength + LowerLength - 1e-4f);
        var along = span.Normalized();
        var hinge = along.Cross(bend).Normalized();
        var side = hinge.Cross(along);
        var reach = (UpperLength * UpperLength - LowerLength * LowerLength + distance * distance) / (2f * distance);
        var rise = MathF.Sqrt(MathF.Max(UpperLength * UpperLength - reach * reach, 0f));
        var middle = start + along * reach + side * rise;
        _body.Aim(_upper, Frame(middle - start, hinge) * _upper0);
        _body.Solve(_upper);
        _body.Aim(_lower, Frame(start + along * distance - middle, hinge) * _lower0);
        _body.Solve(_lower);
        _body.Aim(_end, endTurn);
        _body.Solve(_end);
        return BendAt(distance);
    }

    private static Quaternion Frame(Vector3 along, Vector3 hinge)
    {
        var y = along.Normalized();
        var x = (hinge - y * hinge.Dot(y)).Normalized();
        return new Basis(x, y, x.Cross(y)).GetRotationQuaternion().Normalized();
    }
}

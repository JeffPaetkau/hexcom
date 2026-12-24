using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Hexcom.Game.Motion;

/// <summary>
/// A man told to stand still. Add it under any skeleton whose bones a <see cref="Rig"/> names, give it a base pose, and he stands there
/// as himself: swaying on his ankles, breathing, shifting his weight, looking about, holding what he holds.
/// </summary>
/// <remarks>
/// <para>
/// It is one of the engine's skeleton modifiers, so it lies over whatever animation is playing and fades in and out with
/// <c>Influence</c>. The layers (<see cref="Drift"/> for sway, <see cref="Weight"/>, <see cref="Breath"/>, <see cref="Look"/>,
/// <see cref="Hold"/>, <see cref="Face"/>) only say what they want in degrees and millimetres; <see cref="Pose"/> is the one place that
/// turns their wishes into joints, always in the same order: feet, hips, legs, spine, neck, weapon, arms, fingers, eyes. Each layer has
/// an Amount in the tuning, 0 to switch it off, and another state (alert, aiming) can use the same layers with other numbers.
/// </para>
/// <para>
/// The feet are the fixed point. The hips go where the weight is, at the height the knees allow, and the legs are solved between the two,
/// so a planted foot cannot slide. The weapon is the other fixed point: it rides on the chest and the hands are solved to its own grips
/// (nodes hand_R and hand_L on the weapon, see <see cref="Equipment"/>), so a hand cannot slide on it either.
/// </para>
/// <para>
/// Everything runs from its own clock and <see cref="Seed"/>: the same seed gives the same man, whatever the frame rate, to within a frame.
/// </para>
/// </remarks>
public partial class Standing : SkeletonModifier3D
{
    private const float Degree = MathF.PI / 180f;
    private const double LongestStep = 1.0 / 15.0;

    private StandingTuning _set = new();
    private Body _body = null!;
    private Limb[] _legs = null!, _arms = null!;
    private int _root, _chest, _head;
    private int[] _spine = null!, _neck = null!, _collars = null!, _hipJoints = null!, _ankles = null!, _wrists = null!, _palms = null!, _eyes = null!;
    private int[][] _fingers = null!;
    private float[] _spineCovered = null!;

    private Drift3 _sway = null!, _swayHips = null!, _swayChest = null!, _swayHead = null!;
    private Weight _weight = null!;
    private Breath _breath = null!;
    private Turns _turns = null!;
    private int _cued;
    private Look _look = null!;
    private Hold _hold = null!;
    private Face _face = null!;

    // The base pose, boiled down.
    private Vector3 _hips0, _ankleMid;
    private float _baseLoad, _headArm;
    private readonly float[] _baseKnee = new float[2], _ulnar = new float[2];
    private Vector2 _heading0, _gaze0;
    private Transform3D _grip0, _support;
    private readonly Transform3D[] _palmInWrist = new Transform3D[2];

    private bool _ready;
    private Node3D? _weapon;
    private readonly GeometryInstance3D?[] _eyeNodes = new GeometryInstance3D?[2];
    private readonly Transform3D[] _eyeRest = new Transform3D[2];
    private readonly List<(MeshInstance3D Mesh, int Shape, string Key)> _shapes = [];

    /// <summary>His own clock, seconds.</summary>
    public double Clock { get; private set; }

    /// <summary>One number per man; two men with different seeds never move alike.</summary>
    public int Seed { get; init; } = 11;

    /// <summary>The clip whose first frame he stands in.</summary>
    public Animation? BasePose { get; init; }

    public StandingTuning Tuning { get => _set; init => _set = value; }

    /// <summary>Hold the clock, to look at one moment.</summary>
    public bool Paused { get; set; }

    /// <summary>Someone else has the face for now (a shout, a held expression); the eyes stay his.</summary>
    public bool FaceTaken { get; set; }

    /// <summary>What the layers are doing, for a recorder or a debug line.</summary>
    public Weight Weighting => _weight;
    public Look Looking => _look;
    public Hold Holding => _hold;
    public Face Expression => _face;
    public Breath Breathing => _breath;

    /// <summary>The spot he stands on, between his hips and his head in the base pose: what a camera should look at, since it does not sway.</summary>
    public Vector3 Spot => (_hips0 + _body.BaseAt[_head]) / 2f;

    /// <summary>Bends of the knees and elbows as solved, degrees, right then left.</summary>
    public float[] Knees { get; } = new float[2];
    public float[] Elbows { get; } = new float[2];

    /// <summary>The bones the tests watch.</summary>
    public Body Pose3D => _body;
    public (int Hips, int Chest, int Head, int[] Ankles, int[] Palms, int[] Wrists) Watched => (_root, _chest, _head, _ankles, _palms, _wrists);

    /// <summary>Where the weapon's grips are now, right then left, in the skeleton's space: what the palms are tested against.</summary>
    public Transform3D[] Grips { get; } = new Transform3D[2];

    public override void _Ready() => Prepare();

    /// <summary>Tells him what he holds: the weapon's support grip is read from it. Null keeps the hands where the base pose has them.</summary>
    public void Take(Node3D? weapon)
    {
        _weapon = weapon;
        if (!_ready) return;
        _support = _grip0.AffineInverse() * Base(_palms[1]);
        if (weapon?.FindChild("hand_L", true, false) is not Node3D grip) return;
        var local = Transform3D.Identity;
        for (Node node = grip; node != weapon && node is Node3D n; node = n.GetParent()) local = n.Transform * local;
        _support = local.Orthonormalized();
    }

    private void Prepare()
    {
        var skeleton = GetSkeleton();
        _body = new Body(skeleton, BasePose);
        var rig = _set.Rig;
        int[] All(IEnumerable<string> names) => names.Select(_body.Find).ToArray();
        _root = _body.Find(rig.Root);
        _spine = All(rig.Spine);
        _neck = All(rig.Neck);
        _chest = _spine[^1];
        _head = _neck[^1];
        _hipJoints = All(rig.Legs.Select(l => l[0]));
        _ankles = All(rig.Legs.Select(l => l[2]));
        _collars = All(rig.Arms.Select(a => a[0]));
        _wrists = All(rig.Arms.Select(a => a[3]));
        _palms = All(rig.Palms);
        _eyes = All(rig.Eyes);
        _fingers = rig.Fingers.Select(All).ToArray();
        _legs = rig.Legs.Select(l => new Limb(_body, _body.Find(l[0]), _body.Find(l[1]), _body.Find(l[2]))).ToArray();
        _arms = rig.Arms.Select(a => new Limb(_body, _body.Find(a[1]), _body.Find(a[2]), _body.Find(a[3]))).ToArray();
        _spineCovered = _spine.Select((_, i) => (i + 1f) / _spine.Length).ToArray();

        _hips0 = (_body.BaseAt[_hipJoints[0]] + _body.BaseAt[_hipJoints[1]]) / 2f;
        var (right, left) = (_body.BaseAt[_ankles[0]], _body.BaseAt[_ankles[1]]);
        var line = Flat(right - left);
        _baseLoad = Flat(_hips0 - left).Dot(line) / line.LengthSquared();
        _ankleMid = Flat(_hips0) - Flat(left) - line * _baseLoad;
        for (var i = 0; i < 2; i++)
        {
            _baseKnee[i] = _legs[i].BendAt(_body.BaseAt[_hipJoints[i]].DistanceTo(_body.BaseAt[_ankles[i]]));
            _palmInWrist[i] = Base(_wrists[i]).AffineInverse() * Base(_palms[i]);
            // Which way round the wrist's sideways axis is: the palm's frame has the thumb at -Y on the right hand, +Y on the left.
            _ulnar[i] = MathF.Sign((_palmInWrist[i].Basis * (i == 0 ? Vector3.Down : Vector3.Up)).X);
        }
        _grip0 = Base(_palms[0]);
        // How far the head moves for a turn of the chest: all of what is above the chest, and half of the spine that bends to it.
        _headArm = _body.BaseAt[_head].Y - (_body.BaseAt[_chest].Y + _body.BaseAt[_spine[0]].Y) / 2f;

        FindHead(skeleton);

        // Each layer draws from its own generator, so retuning one leaves the others as they were.
        Random For(int layer) => new(Seed * 7919 + layer);
        var sway = _set.Sway;
        var random = For(1);
        _sway = new Drift3(random, Of(sway.HipsMm) / 1000f, Spectrum.Sway);
        _swayHips = new Drift3(random, Of(sway.HipsDeg), Spectrum.Sway);
        _swayChest = new Drift3(random, Of(sway.ChestDeg), Spectrum.Sway);
        _swayHead = new Drift3(random, Of(sway.HeadDeg), Spectrum.Sway);
        _turns = new Turns(For(7));
        _breath = new Breath(_set.Breath, For(3));
        _weight = new Weight(_set.Weight, For(2), _turns, _breath, _baseLoad, [FootAhead(0) * -_set.Rig.HeelBehind, FootAhead(1) * -_set.Rig.HeelBehind]);
        _look = new Look(_set.Look, For(4), _turns);
        _hold = new Hold(_set.Hold, For(5), _turns);
        _face = new Face(_set.Face, For(6));
        _ready = true;
        Take(_weapon);
    }

    /// <summary>The face's shapes, on however many meshes carry them, and the eyes if they are nodes of their own (Eye_R, Eye_L: +Z the base pose's gaze).</summary>
    private void FindHead(Skeleton3D skeleton)
    {
        _shapes.Clear();
        foreach (var node in skeleton.FindChildren("*", "MeshInstance3D", true, false))
        {
            if (node is not MeshInstance3D { Mesh: ArrayMesh mesh } instance) continue;
            for (var i = 0; i < mesh.GetBlendShapeCount(); i++) _shapes.Add((instance, i, mesh.GetBlendShapeName(i)));
        }
        string[] names = ["Eye_R", "Eye_L"];
        for (var i = 0; i < 2; i++)
        {
            _eyeNodes[i] = skeleton.FindChild(names[i], true, false) as GeometryInstance3D;
            if (_eyeNodes[i] is { } eye) _eyeRest[i] = eye.Transform;
        }
        // Which way the base pose looks: out of the pupils if the eyes are nodes, along the eye bones if they are bones.
        var ahead = Vector3.Zero;
        for (var i = 0; i < 2; i++)
        {
            if (_eyeNodes[i] is not null) ahead += _body.BaseTurn[_head] * (_eyeRest[i].Basis.Orthonormalized() * Vector3.Back);
            else if (_eyes[i] >= 0) ahead += _body.BaseTurn[_eyes[i]] * Vector3.Up;
        }
        _gaze0 = ahead.LengthSquared() > 0.01f ? Angles(ahead) : Vector2.Zero;
        // The head's own heading in the base pose, from the turn it has made since the rest pose, which faces straight ahead.
        var rest = skeleton.GetBoneGlobalRest(_head).Basis.Orthonormalized().GetRotationQuaternion();
        _heading0 = Angles(_body.BaseTurn[_head] * (rest.Inverse() * Vector3.Back));
    }

    public override void _ProcessModificationWithDelta(double delta)
    {
        if (!_ready) return;
        Step(Paused ? 0 : delta);
        _body.Write();
        Reveal();
    }

    /// <summary>Lets time pass and works out the pose, without touching the engine's skeleton.</summary>
    public void Step(double delta)
    {
        // A long frame makes him slow for a moment rather than jump.
        Clock += Math.Min(delta, LongestStep);
        var t = Clock;
        var camera = CameraAngles();
        while (_cued < _set.Opening.Length && t >= _set.Opening[_cued].At)
        {
            Do(_set.Opening[_cued].Do, _set.Opening[_cued].Which);
            if (++_cued < _set.Opening.Length) continue;
            _weight.Rest(t);
            _look.Rest(t);
            _hold.Rest(t);
        }
        var free = _cued >= _set.Opening.Length;
        _breath.Advance(t);
        _weight.Advance(t, free);
        _look.Advance(t, camera, free);
        _hold.Advance(t, free);
        _face.Advance(t, _look.Jumped, _look.Gaze.Y, _look.Gaze.Y - _look.Head.Y);
        Pose(t, (float)delta);
    }

    /// <summary>
    /// Has him do one thing now: lean, step, shift, settle, foot, shoulder (<see cref="Weight"/>), glance, neck (<see cref="Look"/>),
    /// hitch, fingers (<see cref="Hold"/>) or sigh; <paramref name="which"/> picks a named variant from the tuning.
    /// </summary>
    public void Do(string what, string? which = null)
    {
        if (what == "sigh") _breath.Deepen();
        else if (!_weight.Do(what, which, Clock) && !_look.Do(what, which, Clock, CameraAngles()) && !_hold.Do(what, Clock))
            GD.PushWarning($"Standing does not know how to {what}");
    }

    /// <summary>Where the camera is from between his eyes, in degrees from where the base pose looks.</summary>
    private Vector2 CameraAngles()
    {
        if (!IsInsideTree() || GetViewport()?.GetCamera3D() is not { } camera) return new Vector2(180f, 0f);
        var eyes = (_body.At[Math.Max(_eyes[0], 0)] + _body.At[Math.Max(_eyes[1], 0)]) / 2f;
        return Angles(GetSkeleton().GlobalTransform.AffineInverse() * camera.GlobalPosition - eyes) - _gaze0;
    }

    private void Pose(double t, float delta)
    {
        var body = _body;
        body.Reset();
        var swayed = _set.Sway.Amount;

        // The feet, and the point over them where the hips belong.
        Span<Vector3> ankles = stackalloc Vector3[2];
        Span<Quaternion> soles = stackalloc Quaternion[2];
        Span<float> turned = stackalloc float[2];
        Span<Vector3> borne = stackalloc Vector3[2], floored = stackalloc Vector3[2];
        for (var i = 0; i < 2; i++)
        {
            var foot = _weight.FootAt(i, t);
            turned[i] = foot.Yaw;
            borne[i] = body.BaseAt[_ankles[i]] + foot.Borne;
            soles[i] = Yaw(foot.Yaw) * body.BaseTurn[_ankles[i]];
            floored[i] = body.BaseAt[_ankles[i]] + foot.Move;
            ankles[i] = floored[i] + Vector3.Up * foot.Lift;
            var ahead = Yaw(foot.Yaw) * FootAhead(i);
            var aside = Vector3.Up.Cross(ahead);
            Tip(foot.HeelUp, aside, ahead * _set.Rig.BallAhead, ref ankles[i], ref soles[i]);
            Tip(-foot.ToeUp, aside, ahead * -_set.Rig.HeelBehind, ref ankles[i], ref soles[i]);
            var outward = i == 0 ? -1f : 1f;
            Tip(foot.InnerUp * outward * -1f, ahead, aside * outward * _set.Rig.EdgeAside, ref ankles[i], ref soles[i]);
        }

        // The hips. A man still on his ankles is a pole: what the hips sway, the whole trunk leans.
        var sway = swayed * _sway.At(t);
        var line = Flat(borne[0] - borne[1]);
        var at = Flat(borne[1]) + line * _weight.Load + _ankleMid + new Vector3(sway.X, 0f, sway.Z + _weight.Forward);
        var lean = new Vector3(sway.Z, 0f, -sway.X) / _hips0.Y / Degree;
        var hipsTurn = Turn(lean + swayed * _swayHips.At(t) + _weight.HipsTurn + new Vector3(0f, _look.Hips, 0f));
        Span<Vector3> sockets = stackalloc Vector3[2];
        for (var i = 0; i < 2; i++) sockets[i] = hipsTurn * (body.BaseAt[_hipJoints[i]] - _hips0);
        at.Y = HipHeight(at, sockets, borne, floored, sway.Y);
        body.Place(_root, at - hipsTurn * (_hips0 - body.BaseAt[_root]), hipsTurn * body.BaseTurn[_root]);
        body.Solve();

        // The legs between them. A knee points between where the hips and the foot face.
        for (var i = 0; i < 2; i++)
        {
            var towards = Yaw(turned[i]).Slerp(hipsTurn, 0.5f) * _legs[i].BaseBend;
            Knees[i] = _legs[i].Solve(ankles[i], towards, soles[i]);
        }

        // The trunk answers the hips, breathes and helps the look; the head stays on its mark whatever they do. While the hips travel the
        // trunk leans back against them, which leaves the head nearly where it was until they have settled.
        var full = _breath.Full;
        var against = line * _weight.Ahead * _set.Weight.HeadStays / _headArm / Degree;
        against *= MathF.Tanh(against.Length() / _set.Weight.MostLean) * _set.Weight.MostLean / MathF.Max(against.Length(), 1e-4f);
        var chestTurn = Turn(new Vector3(-against.Z, 0f, against.X) + lean + swayed * _swayChest.At(t) + _weight.ChestTurn + new Vector3(-_set.Breath.ChestLift * full, _look.Chest, 0f));
        body.Spread(_spine, _spineCovered, hipsTurn, chestTurn);

        var still = swayed * _swayHead.At(t);
        var headTurn = Facing(_heading0, _look.Head + new Vector2(still.Y, still.X)) * Turn(new Vector3(0f, 0f, still.Z + _weight.ChestTurn.Z * 0.15f + _look.Tipped));
        body.Spread(_neck, _set.Rig.NeckCovered, chestTurn, headTurn);

        // The weapon rides on the chest; the hands go to its grips.
        // It hangs there rather than being nailed on, so it trails the chest by a moment.
        var carried = new Transform3D(new Basis(Quaternion.Identity.Slerp(chestTurn, _set.Hold.RidesChest)), body.At[_chest] + chestTurn * (_grip0.Origin - body.BaseAt[_chest]));
        var caught = _carried is null || delta <= 0f && Clock < 0.01 ? 1f : 1f - MathF.Exp(-delta / MathF.Max(_set.Hold.Trails, 1e-3f));
        var trailed = _carried is { } before ? before.InterpolateWith(carried, caught) : carried;
        _carried = trailed;
        var rides = trailed.Basis.GetRotationQuaternion().Normalized() * Turn(_hold.Turn);
        var weaponAt = trailed.Origin + chestTurn * _hold.Move;
        Grips[0] = new Transform3D(new Basis(rides * _grip0.Basis.GetRotationQuaternion()), weaponAt);
        Grips[1] = Grips[0] * _support;
        for (var i = 0; i < 2; i++)
        {
            var side = i == 0 ? 1f : -1f;
            var lift = _set.Breath.ShoulderLift * full - _breath.Sunk + _weight.Lifted[i] + _hold.Shoulders;
            body.Aim(_collars[i], chestTurn * Turn(new Vector3(0f, side * _weight.Drawn[i], -side * lift)) * body.BaseTurn[_collars[i]]);
            body.Solve(_collars[i]);
            var wrist = Grips[i] * _palmInWrist[i].AffineInverse();
            var reach = (wrist.Origin - body.At[_body.Parent(_wrists[i])]).Normalized();
            var turn = wrist.Basis.GetRotationQuaternion().Normalized();
            // A hand fixed on a grip leaves the elbow one freedom, and people spend it on sparing the wrist: try it where it is and a few
            // degrees round, and swing it to where the wrist is bent least away from the base pose, or a little easier than that pose has it.
            Vector2 At(float degrees)
            {
                Elbows[i] = _arms[i].Solve(wrist.Origin, new Quaternion(reach, degrees * Degree) * (chestTurn * _arms[i].BaseBend), turn);
                return Strain(i);
            }
            var here = At(0f);
            var slope = (At(3f) - here) / 3f;
            here += new Vector2(0f, _ulnar[i] * _set.Rig.WristEase[i] * _weight.Rested);
            var spare = -here.Dot(slope) / (slope.LengthSquared() + 0.05f);
            At(12f * MathF.Tanh(spare / 12f) + (i == 0 ? _hold.Elbows.X : -_hold.Elbows.Y));
        }
        for (var hand = 0; hand < 2; hand++)
        {
            for (var finger = 0; finger < _fingers[hand].Length; finger++)
            {
                var lifted = _hold.Lifted(hand, finger, t);
                if (lifted != 0f) body.Bend(_fingers[hand][finger], new Quaternion(Vector3.Right, -lifted * Degree));
            }
        }

        // The eyes, in space, so they cancel every sway above.
        _gazeTurn = Facing(_gaze0, _look.Gaze);
        for (var i = 0; i < 2; i++)
            if (_eyes[i] >= 0) body.Aim(_eyes[i], _gazeTurn * body.BaseTurn[_eyes[i]]);
        body.Solve();
    }

    /// <summary>How far a wrist is bent away from the base pose, degrees: along the palm and across it, not the forearm's twist.</summary>
    private Vector2 Strain(int side)
    {
        var parent = _body.Parent(_wrists[side]);
        var before = _body.BaseTurn[parent].Inverse() * _body.BaseTurn[_wrists[side]];
        var turn = _body.Turn[parent].Inverse() * _body.Turn[_wrists[side]] * before.Normalized().Inverse();
        var sign = turn.W < 0f ? -2f : 2f;
        return new Vector2(turn.X, turn.Z) * sign / Degree;
    }

    private Quaternion _gazeTurn = Quaternion.Identity;
    private Transform3D? _carried;

    /// <summary>What the engine's skeleton does not carry: the eyeballs, if they are nodes, and the face.</summary>
    private void Reveal()
    {
        for (var i = 0; i < 2; i++)
        {
            if (_eyeNodes[i] is not { } eye) continue;
            // The ball's shader turns the iris on it, because the shade the lids throw on the ball stays with the head.
            var rest = _eyeRest[i].Basis.Orthonormalized();
            var ahead = _gazeTurn * (_body.BaseTurn[_head] * (rest * Vector3.Back));
            var seen = rest.Inverse() * (_body.Turn[_head].Inverse() * ahead);
            eye.SetInstanceShaderParameter("gaze", new Vector2(MathF.Atan2(seen.X, seen.Z), MathF.Asin(Math.Clamp(seen.Y, -1f, 1f))));
        }
        if (FaceTaken) return;
        foreach (var (mesh, shape, key) in _shapes) mesh.SetBlendShapeValue(shape, _face.Shape(key));
    }

    /// <summary>
    /// The height of the hips: where the leg with the weight wants its knee, and never so high that either leg would have to straighten
    /// out to reach its foot. At the start it is the base pose's own height, and he leaves that behind with his first change of stance.
    /// </summary>
    private float HipHeight(Vector3 at, ReadOnlySpan<Vector3> sockets, ReadOnlySpan<Vector3> borne, ReadOnlySpan<Vector3> floored, float bob)
    {
        Span<float> first = stackalloc float[2], rested = stackalloc float[2], most = stackalloc float[2];
        for (var i = 0; i < 2; i++)
        {
            float For(float bend, Vector3 ankle, Vector3 socket)
            {
                var foot = ankle - socket;
                return foot.Y + MathF.Sqrt(MathF.Max(MathF.Pow(_legs[i].Reach(bend), 2f) - Flat(at - foot).LengthSquared(), 0.25f));
            }
            first[i] = For(_baseKnee[i], borne[i], sockets[i]);
            rested[i] = For(_weight.Knee, borne[i], sockets[i]);
            // A foot in the air is judged as if on the floor below it: that it has been lifted is no reason to rise.
            most[i] = MathF.Min(For(_set.Weight.StraightestKnee, borne[i], sockets[i]), For(_set.Weight.StraightestKnee, floored[i], sockets[i]));
        }
        var height = Mathf.Lerp(Mathf.Lerp(first[1], first[0], Math.Clamp(_weight.Load, 0f, 1f)), Mathf.Lerp(rested[1], rested[0], _weight.Leg), _weight.Rested) + bob;
        // The smallest of the three, rounded where they cross so the hips never change course sharply.
        var round = Mathf.Lerp(0.0025f, 0.0008f, _weight.Rested);
        return most[0] - round * MathF.Log(MathF.Exp(-(height - most[0]) / round) + MathF.Exp(-(most[1] - most[0]) / round) + 1f);
    }

    /// <summary>Which way a foot points along the floor in the base pose.</summary>
    private Vector3 FootAhead(int side)
    {
        var rest = GetSkeleton().GetBoneGlobalRest(_ankles[side]).Basis.Orthonormalized().GetRotationQuaternion();
        return Flat(_body.BaseTurn[_ankles[side]] * (rest.Inverse() * Vector3.Back)).Normalized();
    }

    /// <summary>Tips a foot about an axis through a point of its sole, given from under the ankle: the ball, the heel or an edge stays down.</summary>
    private void Tip(float degrees, Vector3 axis, Vector3 pivot, ref Vector3 ankle, ref Quaternion sole)
    {
        if (degrees == 0f) return;
        var about = ankle + pivot + Vector3.Down * _set.Rig.SoleBelowAnkle;
        var turn = new Quaternion(axis.Normalized(), degrees * Degree).Normalized();
        ankle = about + turn * (ankle - about);
        sole = (turn * sole).Normalized();
    }

    private Transform3D Base(int bone) => new(new Basis(_body.BaseTurn[bone]), _body.BaseAt[bone]);

    private static Vector3 Flat(Vector3 v) => new(v.X, 0f, v.Z);

    private static Vector3 Of(float[] v) => new(v[0], v[1], v[2]);

    private static Quaternion Yaw(float degrees) => new(Vector3.Up, degrees * Degree);

    /// <summary>Pitch (forward), yaw (to his left) and roll (left side up), degrees.</summary>
    private static Quaternion Turn(Vector3 degrees) => Quaternion.FromEuler(degrees * Degree).Normalized();

    /// <summary>A direction as degrees to his left and up.</summary>
    private static Vector2 Angles(Vector3 v) => new Vector2(MathF.Atan2(v.X, v.Z), MathF.Atan2(v.Y, new Vector2(v.X, v.Z).Length())) / Degree;

    /// <summary>The turn that takes something facing <paramref name="from"/> to <paramref name="by"/> away from it, without tilting it.</summary>
    private static Quaternion Facing(Vector2 from, Vector2 by)
        => (Aimed(from + by) * Aimed(from).Inverse()).Normalized();

    private static Quaternion Aimed(Vector2 angles) => (new Quaternion(Vector3.Up, angles.X * Degree) * new Quaternion(Vector3.Right, -angles.Y * Degree)).Normalized();
}

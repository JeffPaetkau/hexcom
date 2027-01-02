using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Hexcom.Game.Soldiers;

public partial class Soldier
{
    private Node3D? _knife;

    /// <summary>Takes a man who has his back to him, a step away at most: 2.75 s, and the other lies there. The other is told by this.</summary>
    /// <param name="stroke">Called when the knife goes in, and <paramref name="laid"/> when the other touches the ground.</param>
    public Task Knife(Soldier him, System.Action? stroke = null, System.Action? laid = null) => Do(new Takedown(him, stroke, laid), lower: true);

    /// <summary>He goes with the knife for one who is awake to it: 1.8 s, and they are apart again; if he wins it, 3 s and the other lies there.</summary>
    public Task Struggle(Soldier him, bool wins, System.Action? stroke = null, System.Action? laid = null) => Do(new Struggle(him, wins, stroke, laid), lower: true);

    internal void Struggles(Struggle with, Soldier by) { Cancel(); LowerNow(); _ = Do(new Resisting(with, by)); }

    /// <summary>He has breathed gas: one fit, 3.4 s.</summary>
    public Task Cough() => Do(Quiet.Cough());

    /// <summary>He sees somebody who cannot be there, and for so long does nothing.</summary>
    public Task Stare(float seconds) => Do(Quiet.Stare(seconds), lower: true);

    /// <summary>A canister thrown low through a door; <see cref="SoldierCue.Released"/> when it leaves his hand.</summary>
    public Task Toss() => Do(Quiet.Toss(), lower: true);

    /// <summary>His senses leave him: he goes down with nothing having hit him.</summary>
    public Task Faint(int variant = 0) => Die(new Wound(GlobalPosition - GlobalBasis.Z * 5 + Vector3.Up, Faints: true), variant);

    private bool _taken;

    internal void Taken(Soldier by, float caught, float sinks = 0) { Cancel(); LowerNow(); _taken = true; _ = Do(Quiet.Held(this, by, caught, sinks)); }

    /// <summary>He is pulled round until he has his back to the one who holds him.</summary>
    internal void PulledRound(float yaw) => _drivenYaw = WantsYaw = yaw;

    /// <summary>He has somebody by the throat and is not done with him.</summary>
    public bool TakesOne => _motion is Takedown or Soldiers.Struggle || _queue.Any(m => m is Takedown or Soldiers.Struggle);

    /// <summary>How the other stands to him, for the tests.</summary>
    public string Sizes(Soldier him) => $"dead {Dead} {him.Dead}, {ToLocal(him.GlobalPosition).Y:0.00} up, {Flat(him.GlobalPosition - GlobalPosition):0.00} m, {Mathf.RadToDeg(Mathf.AngleDifference(YawTo(him.GlobalPosition), him.Yaw)):0} off";

    /// <summary>Whether he can take him from where the two stand: the other with his back or a side to him, on his feet or a knee, no more than a high step above or below.</summary>
    public bool CanTake(Soldier him) => CanReach(him) && Mathf.Abs(Mathf.AngleDifference(YawTo(him.GlobalPosition), him.Yaw)) < Mathf.DegToRad(145);

    /// <summary>The same, whichever way the other looks.</summary>
    public bool CanReach(Soldier him) => !Dead && !him.Dead && Mathf.Abs(ToLocal(him.GlobalPosition).Y) < 0.8f && Flat(him.GlobalPosition - GlobalPosition) is > 0.3f and < 2f;

    private void LowerNow() => _target = null;

    /// <summary>He goes limp in somebody's arms, who has him by the chest and brings that to where <paramref name="held"/> says until it says nothing.</summary>
    internal void GoesLimp(Func<Vector3?> held, Func<Quaternion>? turned = null, Func<(Vector3, Vector3)>? seated = null)
    {
        if (_fallen != null || _dying != null) return;
        _ = Faint();
        if (_fallen is { } fallen) (fallen.Body.Held, fallen.Body.Turned, fallen.Body.Seated) = (held, turned, seated);
    }

    /// <summary>A place on him, in the world.</summary>
    internal Vector3 At(int bone, Vector3 off) => GlobalTransform * (_solver.Joints[bone] + _solver.Turns[bone] * off);

    internal Vector3 WayOf(int bone, Vector3 way) => (GlobalBasis * (_solver.Turns[bone] * way)).Normalized();

    /// <summary>A free hand to a place in the world: the palm's middle, where the fingers point and where the palm faces.</summary>
    internal void Reaches(ref Pose p, int side, Vector3 at, Vector3 fingers, Vector3 palm)
    {
        Basis chest = Rig.Turn(p.Chest).Transposed(), mine = GlobalBasis.Orthonormalized().Transposed();
        Vector3 there = chest * (ToLocal(at) - _solver.ChestFrame.Origin);
        if (side == 0) p.Left(there, chest * (mine * fingers), chest * (mine * palm));
        else p.Right(there, chest * (mine * fingers), chest * (mine * palm));
    }

    /// <summary>How far his left hand is from the mouth it lies on, and his right one from where the knife goes in or he bears him; metres, null while he does neither.</summary>
    public (float Left, float Right)? HoldsOff => _motion is Takedown t ? t.Off(this) : _motion is Soldiers.Struggle g ? g.Off(this) : null;

    public string TakesHow => (_motion as Takedown)?.Tells ?? (_motion as Soldiers.Struggle)?.Tells(this) ?? "";

    /// <summary>The middle of a palm, in the world.</summary>
    internal Vector3 Palm(int side) => GlobalTransform * _solver.PalmOf(side == 1).Origin;

    internal void ShowKnife(bool on)
    {
        // All four fingers round it, and none on a trigger.
        _body?.Round(on);
        if (!on) { _knife?.QueueFree(); _knife = null; return; }
        if (_knife != null || _body is null) return;
        _knife = _body.Hold(Rig.HandR, KnifeMesh());
    }

    private Node3D? _grenade;

    /// <summary>A grenade in his right hand, of that colour, until it is told to be gone.</summary>
    internal void ShowGrenade(Color? shell)
    {
        _grenade?.QueueFree(); _grenade = null; _body?.Round(shell != null);
        if (shell is not { } colour || _body is null) return;
        var cloth = new StandardMaterial3D { AlbedoColor = colour, Metallic = 0.45f, Roughness = 0.5f };
        _grenade = _body.Hold(Rig.HandR, new SphereMesh { Radius = Ball, Height = Ball * 2.35f, RadialSegments = 20, Rings = 10, Material = cloth }, BallAt, null, true);
        // The fuse on top of it, at the thumb.
        _body.Hold(Rig.HandR, new CylinderMesh { TopRadius = 0.009f, BottomRadius = 0.012f, Height = 0.022f, RadialSegments = 10, Rings = 1, Material = cloth }, BallAt + new Vector3(0, -Ball * 1.35f, 0), _grenade, true);
    }

    /// <summary>How thick a grenade is, and where its middle lies from the middle of his palm: along the fingers, across them, out of the palm.</summary>
    internal const float Ball = 0.031f;
    internal static Vector3 BallAt = new(0.025f, -0.015f, 0.041f);

    /// <summary>For checks: the middle of it, in the world.</summary>
    internal Vector3 GrenadeAt => ToGlobal(_solver.PalmOf(true) * BallAt);

    private static Mesh KnifeMesh()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        // Along x: a handle in his fist, a short guard, and a blade that narrows to its point on the edge side.
        void Bar(float a, float b, float ya, float yb, float za, float zb, float yc, float yd)
        {
            Vector3[] c = { new(a, ya, -za), new(a, yb, -za), new(a, yb, za), new(a, ya, za), new(b, yc, -zb), new(b, yd, -zb), new(b, yd, zb), new(b, yc, zb) };
            foreach (int[] q in new[] { new[] { 0, 1, 2, 3 }, new[] { 7, 6, 5, 4 }, new[] { 0, 4, 5, 1 }, new[] { 1, 5, 6, 2 }, new[] { 2, 6, 7, 3 }, new[] { 3, 7, 4, 0 } })
                foreach (int i in new[] { 0, 1, 2, 0, 2, 3 }) st.AddVertex(c[q[i]]);
        }

        Bar(-0.065f, 0.050f, -0.014f, 0.014f, 0.010f, 0.010f, -0.012f, 0.012f);
        Bar(0.050f, 0.057f, -0.022f, 0.022f, 0.009f, 0.009f, -0.022f, 0.022f);
        st.GenerateNormals();
        ArrayMesh mesh = st.Commit();
        st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        Bar(0.057f, 0.160f, -0.0155f, 0.0155f, 0.0024f, 0.0022f, -0.0145f, 0.0155f);
        Bar(0.160f, 0.218f, -0.0145f, 0.0155f, 0.0022f, 0.0004f, 0.013f, 0.0155f);
        st.GenerateNormals();
        st.Commit(mesh);
        // Plain steel: from two metres one has to see what he has in his hand.
        mesh.SurfaceSetMaterial(1, new StandardMaterial3D { AlbedoColor = new Color(0.50f, 0.51f, 0.53f), Metallic = 0.75f, Roughness = 0.34f });
        mesh.SurfaceSetMaterial(0, new StandardMaterial3D { AlbedoColor = new Color(0.10f, 0.105f, 0.11f), Metallic = 0.55f, Roughness = 0.42f });
        return mesh;
    }
}

using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Hexcom.Game.Play;

/// <summary>
/// For <c>--cut-test --auto</c>: in how many frames of every cut the one it is of is to be seen. It does not ask the boxes the director chose by, which once had no
/// roofs and called everything clear: it goes by the triangles of whatever is drawn, by the bodies of the others and by what hangs in the air.
/// </summary>
internal sealed class CutWatch(SiteView site, ActionCamera action, Fx.Effects effects, Cast cast)
{
    private List<(MeshInstance3D Node, TriangleMesh Faces, Aabb Box)>? _drawn;
    private int _cut = -1, _frames, _seen, _empty, _pointed, _hit, _hitSeen;
    private readonly HashSet<(int, int)> _daubed = new();
    private readonly Dictionary<string, int> _hindered = new();
    private string _of = "", _met = "", _unseen = "";

    public void Look(Camera3D lens)
    {
        Daubed();
        if (action.Cuts != _cut || !action.Holding) Tell();
        // In the frame it is cut in the lens still stands where it did.
        if (!action.Meeting) Told();
        if (action.Flies) { Flies(lens); return; }
        if (!action.Holding || action.Since == 0 || action.Of is not { } man) return;
        if (_frames == 0) (_cut, _of) = (action.Cuts, $"of {man.Id}{(action.Opens is { } home ? $", {home} open" : "")}");
        _frames++;
        var figure = man.Figure;
        var head = figure.HeadTop + Vector3.Down * 0.12f;
        if (!InSight(lens, man) && !cast.All.Any(one => one != man && InSight(lens, one))) _empty++;
        // As it reaches him, and for a sixth of a second after: then one looks at him, and his wound is written over him.
        if (action.Hit && _hit < 11)
        {
            _hit++;
            if (HeadAndShoulders(lens, man)) _hitSeen++;
        }

        // His head, his chest or his lap; of one who lies there any of them is low.
        var why = new[] { head, man.Chest, man.Feet.Lerp(head, 0.35f) }.Select(at => man.Showing == Showing.Hidden ? "not drawn" : Hinders(lens, at, man)).ToList();
        if (why.Any(w => w is null)) { _seen++; return; }
        foreach (var one in why.Distinct()) _hindered[one!] = _hindered.GetValueOrDefault(one!) + 1;
    }

    /// <summary>
    /// He can be made out without looking for him: what counts for a picture with nobody in it. Through three quarters of a cloud one finds a man if one knows where he
    /// is, and that is what the other figure allows, for the one it is of; but a picture of that is a picture of dust.
    /// </summary>
    private bool InSight(Camera3D lens, Actor one)
    {
        if (one.Showing == Showing.Hidden) return false;
        var head = one.Figure.HeadTop + Vector3.Down * 0.12f;
        var met = _met;
        var any = new[] { head, one.Chest, one.Feet.Lerp(head, 0.35f) }.Any(at => Hinders(lens, at, one, 0.55f) is null);
        _met = met;
        return any;
    }

    /// <summary>Two of these three at least, for a rail or a strap is before one of them soon enough.</summary>
    private bool HeadAndShoulders(Camera3D lens, Actor one)
    {
        if (one.Showing == Showing.Hidden) return false;
        var head = one.Figure.HeadTop + Vector3.Down * 0.12f;
        // Of one who goes down they are beside his head and not below it.
        var below = head.Lerp(one.Feet + Vector3.Up * 0.1f, Mathf.Clamp(0.3f / Mathf.Max(0.3f, head.Y - one.Feet.Y), 0, 0.5f));
        var right = lens.GlobalBasis.X * 0.17f;
        var met = _met;
        var why = new[] { head, below - right, below + right }.Select(at => { _met = ""; return Hinders(lens, at, one, 0.55f) is { } what ? _met == "" ? what : _met : null; }).ToList();
        _met = met;
        if (why.Count(w => w is null) >= 2) return true;
        // For whoever asks why: how low he is by then, and what is before which of the three.
        _unseen = $"head {head.Y - one.Feet.Y:0.0} over his feet at {one.Feet:0.0}, lens {lens.GlobalPosition:0.0}: {string.Join(" / ", why.Select(w => w ?? "clear"))}";
        return false;
    }

    /// <summary>The pointer stands on each in turn, as it may in any frame: nobody may be white for it in a cut, or while he comes or goes.</summary>
    private void Daubed()
    {
        foreach (var one in cast.All)
        {
            if (one.Showing == Showing.Hidden || one.Figure is not SoldierFigure man) continue;
            _pointed++;
            man.Highlight(true);
            if (man.Daubed && _daubed.Add((action.Cuts, one.Id))) GD.Print($"DAUBED {one.Id}, {(action.Holding ? "in" : "after")} cut {action.Cuts}: a mark is drawn over him");
            man.Highlight(false);
        }
    }

    /// <summary>On the way: through nothing that is drawn, and from above with both of them in the picture.</summary>
    private void Flies(Camera3D lens)
    {
        var at = lens.GlobalPosition;
        if (_way > 0 && at.DistanceTo(_was) is > 0.001f and var far)
        {
            _fastest = Mathf.Max(_fastest, far);
            if (Crosses(_was, at) is { } what) { _through++; Passed($"through {what} at {at:0.0} {(action.Comes ? "going there" : "coming back")} after {action.Flown:0.00} s"); }
        }
        (_was, _way) = (at, _way + 1);
        if (action.Pair is not { } pair) return;
        _pair++;
        var hides = Hinders(lens, pair.Met.Chest, pair.Met) ?? (pair.Finder is { } finder ? Hinders(lens, finder.Chest, finder) : null);
        if (hides is null) _pairSeen++; else Passed($"{hides} before one of them");
    }

    private string? Crosses(Vector3 from, Vector3 to)
    {
        foreach (var (node, faces, box) in _drawn ??= Drawn())
        {
            if (!GodotObject.IsInstanceValid(node) || !node.IsVisibleInTree()) continue;
            var into = node.GlobalTransform.AffineInverse();
            Vector3 a = into * from, b = into * to;
            if (box.Grow(0.01f).IntersectsSegment(a, b) && faces.IntersectSegment(a, b) is { Count: > 0 } met && !CutAway(node, met["position"].AsVector3())) return node.Name;
        }
        return null;
    }

    /// <summary>A wall is cut down and a roof faded by their shaders: their triangles are still there.</summary>
    private static bool CutAway(MeshInstance3D node, Vector3 at)
        => node.GetInstanceShaderParameter("cut_at") is { VariantType: Variant.Type.Float } cut && at.Y > cut.AsSingle() || node.GetInstanceShaderParameter("fade") is { VariantType: Variant.Type.Float } fade && fade.AsSingle() > 0.5f;

    private void Passed(string what) => _passed[what] = _passed.GetValueOrDefault(what) + 1;

    private readonly Dictionary<string, int> _passed = new();
    private Vector3 _was;
    private int _way, _through, _pair, _pairSeen;
    private float _fastest;

    private void Told()
    {
        if (_way > 0) GD.Print($"watched flight: {action.Flown:0.00} s, through something in {_through} of {_way} frames, both seen in {_pairSeen} of {_pair}, at most {_fastest:0.0} m a frame, higher by{action.Ways}" + string.Concat(_passed.Select(h => $", {h.Value} {h.Key}")));
        (_way, _through, _pair, _pairSeen, _fastest) = (0, 0, 0, 0, 0);
        _passed.Clear();
    }

    private void Tell()
    {
        if (_frames > 0) GD.Print($"watched cut {_cut} {_of}: {_seen} of {_frames} frames, {_empty} with nobody{(_hit > 0 ? $", hit seen {_hitSeen} of {_hit}{(_hitSeen < _hit ? $" ({_unseen})" : "")}" : "")}" + string.Concat(_hindered.OrderByDescending(h => h.Value).Take(4).Select(h => $", {h.Value} {h.Key}")) + (_met == "" ? "" : $"; first {_met}"));
        if (_frames > 0 && _pointed == 0) GD.Print("DAUBED unknown: there were no soldiers to look at");
        _met = "";
        (_frames, _seen, _empty, _hit, _hitSeen) = (0, 0, 0, 0, 0);
        _hindered.Clear();
    }

    private string? Hinders(Camera3D lens, Vector3 at, Actor man, float thick = 0.75f)
    {
        var from = lens.GlobalPosition;
        var off = lens.GlobalTransform.AffineInverse() * at;
        var half = Mathf.Tan(Mathf.DegToRad(lens.Fov / 2));
        if (off.Z > -0.05f || Mathf.Abs(off.X) > -off.Z * half * 16f / 9f || Mathf.Abs(off.Y) > -off.Z * half) return "outside the picture";
        // His own clothes, and the wall he leans on, are no more than this before him.
        var end = at - from.DirectionTo(at) * 0.25f;
        foreach (var (node, faces, box) in _drawn ??= Drawn())
        {
            if (!GodotObject.IsInstanceValid(node) || !node.IsVisibleInTree()) continue;
            var into = node.GlobalTransform.AffineInverse();
            Vector3 a = into * from, b = into * end;
            if (!box.Grow(0.01f).IntersectsSegment(a, b)) continue;
            if (faces.IntersectSegment(a, b) is not { Count: > 0 } met || action.Flies && CutAway(node, met["position"].AsVector3())) continue;
            if (_met == "") _met = $"{node.Name} {(node.GlobalTransform * met["position"].AsVector3()).DistanceTo(from):0.0} of {from.DistanceTo(at):0.0} m before the lens, at {node.GlobalTransform * met["position"].AsVector3():0.0}";
            return $"{node.Name}";
        }
        foreach (var other in cast.All)
        {
            if (other == man || other.Showing == Showing.Hidden) continue;
            var crown = other.Figure.HeadTop;
            var (near, mine) = (Geometry3D.GetClosestPointsBetweenSegments(from, end, other.Down ? crown : other.Feet + Vector3.Up * 0.2f, crown + Vector3.Down * 0.15f) is { Length: 2 } two ? two[0].DistanceTo(two[1]) : 9f, 0.16f);
            if (near < mine) return $"the body of {other.Id}";
        }
        return effects.Haze(from, at) > thick ? "smoke or dust" : null;
    }

    private List<(MeshInstance3D, TriangleMesh, Aabb)> Drawn()
    {
        var all = new List<(MeshInstance3D, TriangleMesh, Aabb)>();
        var clear = new[] { "glass", "wire", "field", "decal", "ghost", "scrub", "litter" };
        foreach (var node in site.FindChildren("*", nameof(MeshInstance3D), true, false).OfType<MeshInstance3D>())
        {
            if (node.Mesh is not { } mesh || node.CastShadow == GeometryInstance3D.ShadowCastingSetting.ShadowsOnly) continue;
            var faces = new List<Vector3>();
            for (var i = 0; i < mesh.GetSurfaceCount(); i++)
            {
                // What can be looked through hides nobody.
                var shader = ((node.MaterialOverride ?? node.GetSurfaceOverrideMaterial(i) ?? mesh.SurfaceGetMaterial(i)) as ShaderMaterial)?.Shader?.ResourcePath ?? "";
                if (clear.Any(shader.Contains)) continue;
                var arrays = mesh.SurfaceGetArrays(i);
                if (arrays.Count == 0) continue;
                var points = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                var order = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
                if (order.Length == 0) faces.AddRange(points); else faces.AddRange(order.Select(o => points[o]));
            }
            if (faces.Count < 3) continue;
            var tree = new TriangleMesh();
            if (!tree.CreateFromFaces(faces.ToArray())) continue;
            var box = new Aabb(faces[0], Vector3.Zero);
            foreach (var f in faces) box = box.Expand(f);
            all.Add((node, tree, box));
        }
        GD.Print($"watching by {all.Count} things drawn, {all.Count(a => a.Item1.Name.ToString().Contains("roof"))} of them roofs");
        return all;
    }
}

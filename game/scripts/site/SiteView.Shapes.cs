using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Hexcom.Game.SiteParts;

namespace Hexcom.Game;

// What is really drawn, for a lens that stands close to things. The plan's boxes are right for bodies and bullets, but a wing, a cable drum's rim or the cap on a
// wall reaches past its box, and a hand's breadth before a long lens is the whole picture.
public partial class SiteView
{
    /// <param name="Box">In the world for what stays where it is, and in its own space for a door's leaf.</param>
    /// <param name="Into">From the world into its own space; null for what moves.</param>
    private sealed record Shape(MeshInstance3D Node, TriangleMesh Faces, Aabb Box, Transform3D? Into);

    private volatile IReadOnlyList<Shape>? _shapes;

    /// <summary>Gets what is drawn ready to be asked, on another thread; until that is done <see cref="Hinders"/> knows of nothing.</summary>
    public void Shapes()
    {
        var solid = new[] { _paints.Outside, _paints.Inside, _paints.WallOutside, _paints.WallInside, _paints.RoofOutside, _paints.RoofInside };
        var nodes = FindChildren("*", nameof(MeshInstance3D), true, false).OfType<MeshInstance3D>()
            .Where(n => n.Mesh is { } m && n.CastShadow != GeometryInstance3D.ShadowCastingSetting.ShadowsOnly && Kit.Shapes.ContainsKey(m.GetInstanceId()) && solid.Contains(m.SurfaceGetMaterial(0)))
            .Select(n => (Node: n, Of: Kit.Shapes[n.Mesh.GetInstanceId()], At: n.GlobalTransform)).ToList();
        var moves = _doors.Values.SelectMany(d => d.Leaves).Select(l => l.GetInstanceId()).ToHashSet();
        Kit.Shapes.Clear();
        Task.Run(() =>
        {
            var began = Time.GetTicksMsec();
            var all = new List<Shape>();
            foreach (var (node, (points, order), at) in nodes)
            {
                var faces = new Vector3[order.Length];
                var box = new Aabb(points[0], Vector3.Zero);
                for (var i = 0; i < order.Length; i++) box = box.Expand(faces[i] = points[order[i]]);
                var tree = new TriangleMesh();
                if (tree.CreateFromFaces(faces)) all.Add(moves.Contains(node.GetInstanceId()) ? new(node, tree, box.Grow(0.01f), null) : new(node, tree, (at * box).Grow(0.01f), at.AffineInverse()));
            }
            _shapes = all;
            Stalls.Note($"{all.Count} shapes, {nodes.Sum(n => n.Of.Order.Length) / 3} triangles, {Time.GetTicksMsec() - began} ms beside");
        });
    }

    /// <summary>What is drawn of the place between two points, by its name; null if nothing is.</summary>
    /// <param name="open">A house whose roof is not there for this.</param>
    public string? Hinders(Vector3 from, Vector3 to, string? open = null)
    {
        if (_shapes is not { } shapes) return null;
        HashSet<MeshInstance3D>? off = null;
        foreach (var shape in shapes)
        {
            // Nearly all of them stand still and are nowhere near: that is said here, without asking the engine.
            if (shape.Into is not null && !shape.Box.IntersectsSegment(from, to) || !IsInstanceValid(shape.Node)) continue;
            var into = shape.Into ?? shape.Node.GlobalTransform.AffineInverse();
            Vector3 a = into * from, b = into * to;
            if (shape.Into is null && !shape.Box.IntersectsSegment(a, b) || shape.Faces.IntersectSegment(a, b).Count == 0 || !shape.Node.IsVisibleInTree()) continue;
            if (open is not null && (off ??= _buildings.Sections.Where(s => s.Roof && s.Building == open).SelectMany(s => s.Parts).OfType<MeshInstance3D>().ToHashSet()).Contains(shape.Node)) continue;
            return shape.Node.Name;
        }
        return null;
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Hexcom.Rules.Sites;

namespace Hexcom.Game.Play;

// A container, a tank, a rock or an aircraft between the camera and the one who is chosen, his target or the place pointed at is seen through, as a house opens.
public partial class RaidScene
{
    private readonly HashSet<string> _thinThings = new();
    private readonly Dictionary<string, Reason> _thingReasons = new();

    /// <summary>Why something is open, and for how long still: the same for a house and for a thing, so that neither flickers.</summary>
    private struct Reason
    {
        private double _pointed, _left, _shut;

        public static Reason None => new() { _shut = Rests + 1 };

        /// <param name="now">It has to be open, whatever the pointer does.</param>
        /// <param name="pointed">The pointer would have it open.</param>
        public bool Goes(bool now, bool pointed, double delta)
        {
            _pointed = pointed ? _pointed + delta : 0;
            // One that stands open is kept so by the pointer at once. Only to open one it has to stay a moment: if it had to for both, a house the pointer
            // came back to in the last moment shut and opened again two frames later.
            var wanted = pointed && (_left > 0 || _pointed > Idly && _shut > Rests);
            _left = now || wanted ? Lingers : _left - delta;
            _shut = _left > 0 ? 0 : _shut + delta;
            return _left > 0;
        }
    }

    private void SeePast(Vector3 eye, double delta)
    {
        _thinThings.Clear();
        // What matters: the one who is chosen and whom he aims at, from his knees to his head.
        var (him, other) = (_stage.Turn == Hexcom.Rules.Side.Player && _intent.Chosen is { } id ? _cast.Of(id) : null, _intent.Target is { } aimed ? _cast.Of(aimed) : null);
        var people = new[] { him, other }.OfType<Actor>().Where(a => a.Showing != Showing.Hidden && _camera.Lens.IsPositionInFrustum(a.Chest)).ToList();
        var cursor = _intent is { Open: true, Cursor: { } c } ? c + Vector3.Up * 0.05f : (Vector3?)null;
        var elsewhere = _camera.Holder is { Holding: true } && _action is not { Flies: true };
        foreach (var (prop, ground) in _site.Hiding)
        {
            var now = Looms(prop, ground, eye) || people.Any(a => Hides(prop, ground, eye, a.Chest) || Hides(prop, ground, eye, a.Feet + Vector3.Up * 0.3f) || Hides(prop, ground, eye, a.Figure.HeadTop));
            var was = _thingReasons.TryGetValue(prop.Id, out var r) ? r : Reason.None;
            var open = was.Goes(now, cursor is { } at && Hides(prop, ground, eye, at), delta);
            _thingReasons[prop.Id] = was;
            if (open && !elsewhere) _thinThings.Add(prop.Id);
        }
        _site.SeeThrough(_thinThings);
    }

    /// <summary>It goes up past the camera right beside it, and would fill the picture whatever lies behind.</summary>
    private static bool Looms(Prop prop, float ground, Vector3 eye)
        => prop.Look == "windsock" ? new Vector3((float)prop.Centre.X - eye.X, ground + (float)prop.Height / 2 - eye.Y, (float)prop.Centre.Z - eye.Z).Length() < 11f : prop.Height > 8 && eye.Y < ground + prop.Height + 1.5 && new Vector2((float)prop.Centre.X - eye.X, (float)prop.Centre.Z - eye.Z).Length() < 8f;

    /// <summary>Whether a thing stands between the lens and a place.</summary>
    private static bool Hides(Prop prop, float ground, Vector3 eye, Vector3 at)
    {
        // Far off is quickly said, and that is nearly all of them.
        var reach = (float)Math.Max(prop.Width, prop.Depth);
        var middle = new Vector2((float)prop.Centre.X, (float)prop.Centre.Z);
        if (Geometry2D.GetClosestPointToSegment(middle, new Vector2(eye.X, eye.Z), new Vector2(at.X, at.Z)).DistanceTo(middle) > reach) return false;

        var (a, b) = (Plan.ToLocal(prop.Centre, prop.TurnDegrees, new Point(eye.X, eye.Z)), Plan.ToLocal(prop.Centre, prop.TurnDegrees, new Point(at.X, at.Z)));
        var (from, to) = (0.0, 1.0);
        return Within(a.Item1, b.Item1, -prop.Width / 2, prop.Width / 2) && Within(a.Item2, b.Item2, -prop.Depth / 2, prop.Depth / 2) && Within(eye.Y, at.Y, ground, ground + prop.Height);

        bool Within(double start, double end, double low, double high)
        {
            var way = end - start;
            if (Math.Abs(way) < 1e-6) return start > low && start < high;
            var (first, last) = ((low - start) / way, (high - start) / way);
            if (first > last) (first, last) = (last, first);
            (from, to) = (Math.Max(from, first), Math.Min(to, last));
            return from < to;
        }
    }
}

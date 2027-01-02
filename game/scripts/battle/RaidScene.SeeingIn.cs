using System.Collections.Generic;
using System.Linq;
using Godot;
using Hexcom.Game.Interface;
using Hexcom.Rules.Sites;

namespace Hexcom.Game.Play;

// What stands between the camera and whoever matters opens up: the roof of a house goes, and its walls on the near side are cut low.
public partial class RaidScene
{
    /// <summary>So long it takes before the pointer opens a house, and so long after the last reason for it a house shuts again: crossing one with the mouse, or turning past one, nothing flickers.</summary>
    private const double Idly = 0.14, Lingers = 0.8;

    /// <summary>A house that has just shut is not opened again by the pointer for so long: it would only jerk.</summary>
    private const double Rests = 0.7;

    private readonly HashSet<string> _openBuildings = new(), _lowBuildings = new();
    private readonly Dictionary<string, (Reason Open, Reason Low)> _reasons = new();

    /// <summary>All roofs off: F puts them back, and then they go where that is wanted.</summary>
    private bool _roofless;

    private void Storey(int by)
    {
        if (_roofless == by < 0) return;
        _roofless = by < 0;
        _hud.Pop(_camera.Focus + Vector3.Up, _roofless ? "Roofs off" : "Roofs on", PopKind.Note);
    }

    private void Uncover(double delta)
    {
        using var part = Stalls.Of("raid.uncover");
        _openBuildings.Clear();
        _lowBuildings.Clear();
        var eye = _camera.Lens.GlobalPosition;
        foreach (var building in _plan.Buildings)
        {
            bool open = _roofless || _listenIn == building.Id || _playback.Shown.ContainsKey(building.Id) || Plan.Inside(building.Outline, new Point(eye.X, eye.Z)), low = false;
            foreach (var actor in _cast.All)
            {
                if (actor.Showing == Showing.Hidden) continue;
                if (Plan.Inside(building.Outline, new Point(actor.Feet.X, actor.Feet.Z))) open = true;
                // Behind it: with its roof alone gone the far wall would still hide him.
                else if (Between(building, eye, actor.Chest)) low = true;
            }
            var pointed = _intent is { Open: true, Cursor: { } c } && (Plan.Inside(building.Outline, new Point(c.X, c.Z)) || Between(building, eye, c + Vector3.Up * 0.3f));
            var (was, lower) = _reasons.TryGetValue(building.Id, out var known) ? known : (Reason.None, Reason.None);
            var (opens, sinks) = (was.Goes(open || low, pointed, delta), lower.Goes(low, false, delta));
            _reasons[building.Id] = (was, lower);
            // Through somebody's own eyes, or close past his shoulder, roofs and walls are whole.
            if (_camera.Holder is { Holding: true } && _action is not ({ Flies: true } or { Leaves: true }))
            {
                if (_action?.Opens == building.Id) _openBuildings.Add(building.Id);
                continue;
            }
            // Come down below its roof on the way to him, the same, for it is over the lens; and on the way up again it is off before the lens is there.
            if (_action is { Comes: true } && 1f + eye.Y < _site.GroundAt((float)building.Outline[0].X, (float)building.Outline[0].Z) + (float)building.RoofHeight) continue;
            if (opens) _openBuildings.Add(building.Id);
            if (sinks) _lowBuildings.Add(building.Id);
        }
        // Cut to another place the houses are there as they are to be, and do not open before one's eyes.
        _site.AtOnce = _action is { } cut && Engine.GetProcessFrames() - cut.CutOn <= 2;
        _site.Cutaway(_openBuildings, eye, _lowBuildings);
        SeePast(eye, delta);
    }

    /// <summary>Whether a building stands between the lens and a place.</summary>
    private bool Between(Building building, Vector3 eye, Vector3 at)
    {
        var middle = building.Outline[0];
        var top = _site.GroundAt((float)middle.X, (float)middle.Z) + (float)building.RoofHeight + 0.2f;
        var way = eye - at;
        // Only the stretch below the roof can be inside it.
        if (way.Y <= 0.01f || at.Y >= top) return false;
        var reach = Mathf.Min(1f, (top - at.Y) / way.Y);
        for (var s = 0; s <= 16; s++)
        {
            var p = at + way * (reach * s / 16f);
            if (Plan.Inside(building.Outline, new Point(p.X, p.Z))) return true;
        }
        return false;
    }
}

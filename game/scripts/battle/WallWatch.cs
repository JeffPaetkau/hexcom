using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Hexcom.Game.Play;

/// <summary>For <c>--wall-watch</c>: every frame, whether anybody in the picture is drawn with a part of his body inside something solid.</summary>
internal sealed class WallWatch(Solids solids)
{
    private static readonly HashSet<string> Core = new() { "Pelvis", "Chest", "Neck", "Head", "Eye" };
    private readonly Dictionary<(string, string), (int Frames, float Deepest, string Where)> _found = new();
    private int _looks, _frames, _moving;

    public void Look(Cast cast, ulong frame)
    {
        if (++_looks % 2000 == 0) Tell();
        foreach (var a in cast.All)
        {
            if (a.Down || a.Showing == Showing.Hidden || a.Figure is not SoldierFigure figure) continue;
            _frames++;
            var walks = frame - a.MovedOn <= 1;
            // Whoever climbs through a window does it where the pane was.
            var over = frame - figure.CrossedOn <= 1;
            if (walks) _moving++;
            foreach (var g in figure.Outline().GroupBy(p => Core.Contains(p.Part) ? "body" : p.Part == "Weapon" ? "weapon" : p.Part.Contains("Foot") || p.Part.Contains("Shin") || p.Part.Contains("Thigh") || p.Part.Contains("Toe") ? "legs" : "arms"))
            {
                var worst = g.Select(p => (p.Part, p.At, In: solids.Inside(p.At, panes: !over))).MaxBy(p => p.In.Depth);
                if (worst.In.Depth <= 0.02f) continue;
                var key = (g.Key, $"{(walks ? over ? "vaulting" : "walking" : "still")} {worst.In.Name}");
                var was = _found.GetValueOrDefault(key);
                _found[key] = (was.Frames + 1, Mathf.Max(was.Deepest, worst.In.Depth), worst.In.Depth > was.Deepest ? $"{worst.Part} at {worst.At.X:0.0},{worst.At.Y:0.0},{worst.At.Z:0.0} feet {a.Feet.X:0.00},{a.Feet.Z:0.00}{(a.Crouched ? " crouched" : "")} #{a.Id}" : was.Where);
            }
        }
    }

    public void Tell()
    {
        GD.Print($"wall watch: {_frames} figure-frames, {_moving} on the move");
        foreach (var ((part, what), f) in _found.OrderByDescending(f => f.Value.Frames)) GD.Print($"  {part,-7} {f.Frames,5}  {f.Deepest:0.00} m  {what}: {f.Where}");
    }
}

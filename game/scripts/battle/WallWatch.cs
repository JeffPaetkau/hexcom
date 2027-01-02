using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Hexcom.Game.Play;

/// <summary>For <c>--wall-watch</c>: every frame, whether anybody in the picture is drawn with a part of his body inside something solid.</summary>
internal sealed class WallWatch(Solids solids, Func<Vector3, float> land)
{
    private static readonly HashSet<string> Core = new() { "Pelvis", "Chest", "Neck", "Head", "Eye" };
    private readonly Dictionary<(string, string), (int Frames, float Deepest, string Where)> _found = new();
    private int _looks, _frames, _moving;

    public void Look(Cast cast, ulong frame)
    {
        if (++_looks % 2000 == 0) Tell();
        foreach (var a in cast.All)
        {
            if (a.Down && a.Figure is SoldierFigure { Lies: true } dead && _lies.Add(a)) Lying(a, dead);
            if (a.Down || a.Showing == Showing.Hidden || a.Figure is not SoldierFigure figure) continue;
            _frames++;
            var walks = frame - a.MovedOn <= 1;
            foreach (var sole in figure.Soles())
            {
                var (ground, floor) = (land(sole), solids.Ground(sole));
                var place = $"{(walks ? "walking" : "standing")} {(floor > ground + 1f ? "on a deck" : floor > ground + 0.032f ? "by a door" : floor > ground + 0.030f ? "on a floor" : floor > ground + 0.001f ? "going up to a sill" : "out of doors")}";
                if (!_soles.TryGetValue(place, out var all)) _soles[place] = all = new();
                all.Add(sole.Y - floor);
            }
            // Whoever climbs through a window does it where the pane was.
            var over = frame - figure.CrossedOn <= 1;
            if (walks) _moving++;
            foreach (var g in figure.Outline().GroupBy(p => Core.Contains(p.Part) ? "body" : p.Part == "Weapon" ? "weapon" : p.Part.Contains("Foot") || p.Part.Contains("Shin") || p.Part.Contains("Thigh") || p.Part.Contains("Toe") ? "legs" : "arms"))
            {
                var worst = g.Select(p => (p.Part, p.At, In: solids.Inside(p.At, panes: !over))).MaxBy(p => p.In.Depth);
                if (worst.In.Depth <= 0.02f) continue;
                var key = (g.Key, $"{(walks ? over ? "vaulting" : "walking" : "still")} {worst.In.Name}");
                var was = _found.GetValueOrDefault(key);
                _found[key] = (was.Frames + 1, Mathf.Max(was.Deepest, worst.In.Depth), worst.In.Depth > was.Deepest ? $"{worst.Part} at {worst.At.X:0.0},{worst.At.Y:0.0},{worst.At.Z:0.0} feet {a.Feet.X:0.00},{a.Feet.Z:0.00}{(a.Crouched ? " crouched" : "")} #{a.Id}{(a.Figure is SoldierFigure f ? " " + f.Given() + " " + f.Boots() : "")}" : was.Where);
            }
        }
    }

    private readonly Dictionary<string, List<float>> _soles = new();
    private readonly HashSet<Actor> _lies = new();
    private readonly List<(float Head, string Said)> _heads = new();

    /// <summary>Whoever has come to lie: how far his head is in anything, and whether his trunk goes through something thin.</summary>
    private void Lying(Actor a, SoldierFigure man)
    {
        var at = new Dictionary<string, Vector3>();
        foreach (var (part, place) in man.Outline()) at.TryAdd(part, place);
        var skull = at["Head"].Lerp(at["Eye"], 0.5f) + (at["Head"] - at["Neck"]).Normalized() * 0.06f;
        var head = solids.Inside(skull);
        var (through, what) = (-1f, "");
        Vector3[] line = { at["Pelvis"], at["Chest"], at["Neck"], skull };
        for (var i = 0; i < 3; i++)
            for (var k = 0; k <= 12; k++) if (solids.Inside(line[i].Lerp(line[i + 1], k / 12f)) is var p && p.Depth > through) (through, what) = (p.Depth, p.Name);
        var foot = new[] { "Hand.L", "Hand.R", "Shin.L", "Shin.R", "Toes.L", "Toes.R", "LowerArm.L", "LowerArm.R" }.Select(n => (n, In: solids.Inside(at[n]))).MaxBy(p => p.In.Depth);
        _heads.Add((head.Depth + 0.10f, $"#{a.Id} at {a.Feet.X:0.0},{a.Feet.Z:0.0}: head {(head.Depth + 0.10f) * 100:0} cm in {head.Name}, trunk's middle {through * 100:0} cm in {what}, {foot.n} {foot.In.Depth * 100:0} cm in {foot.In.Name}"));
    }

    public void Tell()
    {
        GD.Print($"fallen: {_heads.Count} lie, {_heads.Count(h => h.Head > 0.03f)} with the head more than 3 cm in something");
        foreach (var h in _heads.OrderByDescending(h => h.Head)) GD.Print($"  fallen {h.Said}");
        foreach (var (place, all) in _soles.OrderBy(s => s.Key))
        {
            all.Sort();
            GD.Print($"soles {place}: {all[all.Count / 20] * 100:0.0} / {all[all.Count / 2] * 100:0.0} / {all[all.Count * 19 / 20] * 100:0.0} cm over what is drawn there (twentieth, middle, all but a twentieth), {all.Count} of them");
        }
        GD.Print($"wall watch: {_frames} figure-frames, {_moving} on the move");
        foreach (var ((part, what), f) in _found.OrderByDescending(f => f.Value.Frames)) GD.Print($"  {part,-7} {f.Frames,5}  {f.Deepest:0.00} m  {what}: {f.Where}");
    }
}

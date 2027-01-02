using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Hexcom.Game.Play;

public sealed partial class RaidScene
{
    private readonly Dictionary<int, Vector3> _nearWas = new();
    private readonly Dictionary<string, int> _nearTakes = new() { ["rock"] = 0, ["door"] = 0, ["slope"] = 0 };
    private Actor? _near;
    private string _nearKind = "";
    private int _nearShot, _nearNext;
    private double _nearFor;

    /// <summary><c>--film-near</c>: from near by whoever goes past a rock, through an open door or over a slope, three times each, ten pictures a second.</summary>
    private void FilmNear(double delta)
    {
        if (_near is null)
        {
            foreach (var kind in _nearTakes.Where(t => t.Value < 3).OrderBy(t => t.Value).Select(t => t.Key))
            {
                _near = _cast.All.FirstOrDefault(a => !a.Down && a.Showing != Showing.Hidden && a.Figure is SoldierFigure && _nearWas.TryGetValue(a.Id, out var was) && was.DistanceTo(a.Feet) > 0.01f && Fits(kind, a.Feet));
                if (_near is null) continue;
                (_nearKind, _nearFor, _nearShot, _nearNext) = (kind, 0, 0, 0);
                _nearTakes[kind]++;
                GD.Print($"near: {kind} {_nearTakes[kind]}, {_near.Id} at {_near.Feet:0.0}");
                break;
            }

            foreach (var a in _cast.All) _nearWas[a.Id] = a.Feet;
            if (_near is null) return;
        }

        var man = _near;
        var middle = new Vector2(man.Feet.X, man.Feet.Z);
        if (_nearFor == 0)
            for (var i = 0; i < 12; i++)
            {
                _filmYaw = man.Bearing + 70f + i * 30f;
                _camera.Set(middle, _filmYaw, 24f, 5f);
                _camera.Settle();
                if (!Blocked(_camera.Lens.GlobalPosition, man.Feet + Vector3.Up * 0.8f)) break;
            }
        _camera.Set(middle, _filmYaw, 24f, 5f);
        _nearFor += delta;
        if (_nearFor >= 0.1 + _nearNext * 0.1)
        {
            _nearNext = (int)((_nearFor - 0.1) / 0.1) + 1;
            var folder = System.IO.Path.Combine(_asked.Shots, $"{_nearKind}{_nearTakes[_nearKind]}");
            System.IO.Directory.CreateDirectory(folder);
            GetViewport().GetTexture().GetImage()?.SaveJpg(System.IO.Path.Combine(folder, $"{++_nearShot:000}.jpg"), 0.92f);
        }

        if (_nearFor > 2.4) _near = null;
    }

    private bool Fits(string kind, Vector3 at)
    {
        switch (kind)
        {
            case "rock": return _solids.Inside(at + Vector3.Up * 0.4f) is var (depth, name) && depth > -0.45f && name.StartsWith("rock", StringComparison.Ordinal);
            case "door":
                return _site.Site.Doors.Any(d => d.Building is not null && _site.DoorOpen(d.Id) && ((d.A.ToVector() + d.B.ToVector()) / 2f).DistanceTo(new Vector2(at.X, at.Z)) < 1.1f);
            default:
                float x = _site.HeightAt(at.X + 0.5f, at.Z) - _site.HeightAt(at.X - 0.5f, at.Z), z = _site.HeightAt(at.X, at.Z + 0.5f) - _site.HeightAt(at.X, at.Z - 0.5f);
                return new Vector2(x, z).Length() > 0.25f;
        }
    }
}

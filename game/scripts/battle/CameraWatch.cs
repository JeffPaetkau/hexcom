using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Hexcom.Game.Play;

/// <summary>For <c>--camera-watch</c>: how the camera behind his head moves and turns, frame by frame, and whether it is ever in something or far from him.</summary>
internal sealed class CameraWatch(HeadCamera head)
{
    private readonly List<(float Speed, float Jerk, float Turn, float Roll)> _frames = new();
    private readonly List<(float Worth, string Text)> _worst = new();
    private Vector3 _at, _speed;
    private Vector2 _look;
    private int? _whom;
    private int _known, _cuts, _within, _inside, _short;
    private float _farthest;
    private double _seconds, _sinceCut;

    public void Look(Camera3D lens, Actor him, double delta, Func<string> note)
    {
        if (!head.Holding || delta <= 0) { _known = 0; return; }
        _seconds += delta;
        _sinceCut += delta;
        if (_whom != him.Id)
        {
            // A cut is no movement. Two within a second are hard to follow.
            if (_whom is not null) _cuts++;
            if (_whom is not null && _sinceCut < 1) { _short++; _worst.Add((20, $"two cuts within {_sinceCut:0.0} s; {note()}")); }
            (_whom, _known, _sinceCut) = (him.Id, 0, 0);
        }
        var at = lens.GlobalPosition;
        var ahead = -lens.GlobalBasis.Z;
        var look = new Vector2(Mathf.Atan2(ahead.X, -ahead.Z), Mathf.Asin(-ahead.Y));
        if (++_known > 3)
        {
            var speed = (at - _at) / (float)delta;
            var jerk = (speed - _speed).Length() / (float)delta;
            var turn = Mathf.RadToDeg(new Vector2(Mathf.AngleDifference(_look.X, look.X) * Mathf.Cos(look.Y), look.Y - _look.Y).Length()) / (float)delta;
            _frames.Add((speed.Length(), jerk, turn, Mathf.RadToDeg(Math.Abs(Mathf.Asin(lens.GlobalBasis.X.Y)))));
            if (jerk > 80) _worst.Add((jerk, $"{_seconds:0.00} s: {jerk:0} m/s2 at {speed.Length():0.0} m/s, him {him.Feet.X:0.0},{him.Feet.Z:0.0}; {note()}"));
            _speed = speed;
            var (from, within, inside) = head.Check(at);
            _farthest = Math.Max(_farthest, from);
            if (inside) _inside++;
            if (from > 1.6f) _worst.Add((from * 10, $"{from:0.0} m from his head, him {him.Feet.X:0.0},{him.Feet.Z:0.0}; {note()}"));
            if (within && _within++ % 20 == 0) _worst.Add((1000, $"in something, him {him.Feet.X:0.0},{him.Feet.Z:0.0} lens {at.X:0.0},{at.Y:0.0},{at.Z:0.0}"));
        }
        else _speed = _known > 1 ? (at - _at) / (float)delta : Vector3.Zero;
        (_at, _look) = (at, look);
    }

    public void Tell()
    {
        if (_frames.Count == 0) return;
        float At(Func<(float Speed, float Jerk, float Turn, float Roll), float> of, double share) => _frames.Select(of).OrderBy(x => x).ElementAt((int)((_frames.Count - 1) * share));
        GD.Print($"camera watch: {_frames.Count} frames, {_seconds:0} s; m/s 95% {At(f => f.Speed, 0.95):0.0} most {At(f => f.Speed, 1):0.0}; deg/s 95% {At(f => f.Turn, 0.95):0} most {At(f => f.Turn, 1):0}; "
            + $"m/s2 95% {At(f => f.Jerk, 0.95):0} 99% {At(f => f.Jerk, 0.99):0} most {At(f => f.Jerk, 1):0}; roll at most {At(f => f.Roll, 1):0.0} degrees");
        GD.Print($"camera watch: {_cuts} cuts, {_short} within a second of the last; at most {_farthest:0.00} m from the middle of his head; out of his eyes in {_inside} frames; in something in {_within}");
        foreach (var (_, text) in _worst.OrderByDescending(w => w.Worth).Take(10)) GD.Print($"  {text}");
    }
}

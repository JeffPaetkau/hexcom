using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Hexcom.Game.Play;

/// <summary>For <c>--camera-watch</c>: how fast the camera behind the soldier moves and turns, frame by frame, and when it does not see him.</summary>
internal sealed class CameraWatch(Shoulder shoulder)
{
    private readonly List<(float Speed, float Jerk, float Turn, bool Travels)> _frames = new();
    private readonly List<(float Worth, string Text)> _worst = new();
    private Vector3 _at, _speed;
    private Vector2 _look;
    private int _hidden, _within, _off, _spell, _longest;
    private bool _known;
    private int _skipped;

    public void Look(Camera3D lens, Actor him, double delta, Func<string> note)
    {
        // The very first picture has the lens put where it belongs, and is no movement.
        if (!shoulder.Holding || delta <= 0 || _skipped++ < 3) { _known = false; return; }
        var at = lens.GlobalPosition;
        var ahead = -lens.GlobalBasis.Z;
        var look = new Vector2(Mathf.Atan2(ahead.X, -ahead.Z), Mathf.Asin(-ahead.Y));
        if (_known)
        {
            var speed = (at - _at) / (float)delta;
            var jerk = (speed - _speed).Length() / (float)delta;
            var turn = Mathf.RadToDeg(new Vector2(Mathf.AngleDifference(_look.X, look.X) * Mathf.Cos(look.Y), look.Y - _look.Y).Length()) / (float)delta;
            _frames.Add((speed.Length(), jerk, turn, shoulder.OnItsWay));
            if (jerk > 120) _worst.Add((jerk, $"{jerk:0} m/s2 at {speed.Length():0} m/s, him {him.Feet.X:0.0},{him.Feet.Z:0.0} lens {at.X:0.0},{at.Y:0.0},{at.Z:0.0}{(shoulder.OnItsWay ? " travelling" : "")}"));
            _speed = speed;
            if (!shoulder.OnItsWay)
            {
                var (hidden, within, by) = shoulder.Check(at, him);
                if (hidden) { _hidden++; _longest = Math.Max(_longest, ++_spell); if (_spell == 20) _worst.Add((50, $"hidden, him {him.Feet.X:0.0},{him.Feet.Z:0.0} lens {at.X:0.0},{at.Y:0.0},{at.Z:0.0} {by}")); }
                else _spell = 0;
                if (within) { _within++; if (_within % 20 == 1) _worst.Add((200, $"WITHIN, him {him.Feet.X:0.0},{him.Feet.Z:0.0} lens {at.X:0.0},{at.Y:0.0},{at.Z:0.0}")); }
                var part = lens.IsPositionBehind(him.Chest) ? new Vector2(-1, -1) : lens.UnprojectPosition(him.Chest) / lens.GetViewport().GetVisibleRect().Size;
                if (part.X is < 0.08f or > 0.92f || part.Y is < 0.1f or > 0.86f) _off++;
            }
        }
        else _speed = Vector3.Zero;
        (_at, _look, _known) = (at, look, true);
    }

    public void Tell()
    {
        foreach (var group in _frames.GroupBy(f => f.Travels))
        {
            var all = group.ToList();
            float At(Func<(float Speed, float Jerk, float Turn, bool Travels), float> of, double share) => all.Select(of).OrderBy(x => x).ElementAt((int)((all.Count - 1) * share));
            GD.Print($"camera watch, {(group.Key ? "travelling" : "behind him")}: {all.Count} frames; m/s half {At(f => f.Speed, 0.5):0.0} 95% {At(f => f.Speed, 0.95):0.0} most {At(f => f.Speed, 1):0.0}; "
                + $"deg/s 95% {At(f => f.Turn, 0.95):0} most {At(f => f.Turn, 1):0}; m/s2 95% {At(f => f.Jerk, 0.95):0} 99% {At(f => f.Jerk, 0.99):0} most {At(f => f.Jerk, 1):0}");
        }
        GD.Print($"camera watch: he is hidden in {_hidden} frames, {_longest} together at the most; off the free part of the picture in {_off}; the lens is in something in {_within}");
        foreach (var (_, text) in _worst.Where(w => w.Worth != 50).OrderByDescending(w => w.Worth).Take(9)) GD.Print($"  {text}");
        foreach (var (_, text) in _worst.Where(w => w.Worth == 50).Take(9)) GD.Print($"  {text}");
    }
}

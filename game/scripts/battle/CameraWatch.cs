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
    private int _behindOnTheWay, _hidden, _within, _off, _spell, _longest;
    private bool _known;
    private int _since;
    private Vector3 _other;
    private Actor? _by;
    private int _skipped, _late, _all, _watched, _lost;
    private float _lag;
    private string _lagAt = "";
    private readonly List<(float Metres, float Seconds, bool Low)> _walks = new();
    private Actor? _walker;
    private Vector3 _feet;
    private float _metres, _seconds;
    private bool _low;

    public void Look(Camera3D lens, Actor him, double delta, Func<string> note)
    {
        // The very first picture has the lens put where it belongs, and is no movement.
        if (!shoulder.Holding || delta <= 0 || _skipped++ < 3) { _known = false; return; }
        var gap = him.Figure.Node.GlobalPosition - him.Feet;
        var behind = (gap with { Y = 0 }).Length();
        if (behind > _lag) (_lag, _lagAt) = (behind, $"{him.Feet.X:0.0},{him.Feet.Z:0.0}, he is drawn at {him.Figure.Node.GlobalPosition.X:0.0},{him.Figure.Node.GlobalPosition.Z:0.0}; {note()}");
        if (behind > 0.6f) _late++;
        _all++;
        var walks = Engine.GetProcessFrames() - him.MovedOn <= 1;
        if (_walker is not null && (!walks || him != _walker)) { _walks.Add((_metres, _seconds, _low)); _walker = null; }
        if (walks)
        {
            if (_walker is null) (_walker, _metres, _seconds, _low) = (him, 0, 0, him.Crouched);
            else (_metres, _seconds) = (_metres + (him.Feet - _feet).Length(), _seconds + (float)delta);
            _feet = him.Feet;
        }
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
            if (shoulder.OnItsWay && shoulder.Check(at, him).Hidden) _behindOnTheWay++;
            if (!shoulder.OnItsWay)
            {
                var (hidden, within, by) = shoulder.Check(at, him);
                if (hidden) { _hidden++; _longest = Math.Max(_longest, ++_spell); if (_spell == 20) _worst.Add((50, $"hidden, him {him.Feet.X:0.0},{him.Feet.Z:0.0} lens {at.X:0.0},{at.Y:0.0},{at.Z:0.0} {by}")); }
                else _spell = 0;
                if (within) { _within++; if (_within % 20 == 1) _worst.Add((200, $"WITHIN, him {him.Feet.X:0.0},{him.Feet.Z:0.0} lens {at.X:0.0},{at.Y:0.0},{at.Z:0.0}")); }
                var part = lens.IsPositionBehind(him.Chest) ? new Vector2(-1, -1) : lens.UnprojectPosition(him.Chest) / lens.GetViewport().GetVisibleRect().Size;
                if (part.X is < 0.08f or > 0.92f || part.Y is < 0.1f or > 0.86f) _off++;
                // Given a second to get there: until then it is on its way.
                _since = shoulder.Watch is { } now && now.DistanceTo(_other) < 1 && him == _by ? _since + 1 : 0;
                (_other, _by) = (shoulder.Watch ?? Vector3.Inf, him);
                if (shoulder.Watch is { } other && _since > 60 && other.DistanceTo(him.Feet) > 1.5f)
                {
                    _watched++;
                    Vector2 On(Vector3 p) => lens.IsPositionBehind(p) ? new Vector2(-1, -1) : lens.UnprojectPosition(p) / lens.GetViewport().GetVisibleRect().Size;
                    Vector2 head = On(other + Vector3.Up * 1.75f), feet = On(other);
                    var free = shoulder.Stage;
                    var over = head.Y < free.Position.Y;
                    var card = feet.X < 0.23f && head.Y > 0.8f;
                    if (over || feet.Y > free.End.Y || head.X < 0.02f || head.X > free.End.X || card)
                    {
                        _lost++;
                        if (_lost % 40 == 1) _worst.Add((50, $"the other {(over ? "under the top bar" : card ? "behind the card" : "outside")} at {head.X:0.00},{head.Y:0.00}, {other.DistanceTo(him.Feet):0.0} m off, {shoulder.State}, him {him.Feet.X:0.0},{him.Feet.Z:0.0} lens {at.X:0.0},{at.Y:0.0},{at.Z:0.0}"));
                    }
                }
            }
        }
        else _speed = Vector3.Zero;
        (_at, _look, _known) = (at, look, true);
    }

    public void Tell()
    {
        GD.Print($"camera watch: he is drawn more than 0.6 m from his place in {_late} of {_all} frames, {_lag:0.0} m at the most, at {_lagAt}");
        foreach (var group in _walks.Where(w => w.Metres > 1).GroupBy(w => w.Low))
        {
            var far = group.MaxBy(w => w.Metres);
            var slow = group.MaxBy(w => w.Seconds);
            GD.Print($"camera watch, walks {(group.Key ? "crouched" : "standing")}: {group.Count()}, {group.Sum(w => w.Seconds):0} s together, {group.Sum(w => w.Metres) / group.Sum(w => w.Seconds):0.0} m/s; "
                + $"the farthest {far.Metres:0.0} m in {far.Seconds:0.0} s, the longest {slow.Seconds:0.0} s for {slow.Metres:0.0} m, over 6 s: {group.Count(w => w.Seconds > 6)}");
        }
        foreach (var group in _frames.GroupBy(f => f.Travels))
        {
            var all = group.ToList();
            float At(Func<(float Speed, float Jerk, float Turn, bool Travels), float> of, double share) => all.Select(of).OrderBy(x => x).ElementAt((int)((all.Count - 1) * share));
            GD.Print($"camera watch, {(group.Key ? "travelling" : "behind him")}: {all.Count} frames; m/s half {At(f => f.Speed, 0.5):0.0} 95% {At(f => f.Speed, 0.95):0.0} most {At(f => f.Speed, 1):0.0}; "
                + $"deg/s 95% {At(f => f.Turn, 0.95):0} most {At(f => f.Turn, 1):0}; m/s2 95% {At(f => f.Jerk, 0.95):0} 99% {At(f => f.Jerk, 0.99):0} most {At(f => f.Jerk, 1):0}");
        }
        GD.Print($"camera watch: he is hidden in {_hidden} frames, {_longest} together at the most, and in {_behindOnTheWay} while it travels; off the free part of the picture in {_off}; the lens is in something in {_within}");
        GD.Print($"camera watch: somebody else is watched in {_watched} frames, and is not in the free part of the picture in {_lost}");
        foreach (var (_, text) in _worst.Where(w => w.Worth != 50).OrderByDescending(w => w.Worth).Take(9)) GD.Print($"  {text}");
        foreach (var (_, text) in _worst.Where(w => w.Worth == 50).Take(9)) GD.Print($"  {text}");
    }
}

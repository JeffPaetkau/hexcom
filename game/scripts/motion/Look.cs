using System;
using System.Linq;
using Godot;

namespace Hexcom.Game.Motion;

/// <summary>
/// Where he looks. The eyes jump first and the head follows with most of the turn, the chest and hips with a little; within a look the
/// eyes keep wandering over the distance and the head hardly stirs.
/// </summary>
/// <remarks>All angles are degrees away from the base pose: X to his left, Y up. The eyes are aimed in space, so they stay on their mark while the body sways.</remarks>
public sealed class Look
{
    private readonly LookTuning _set;
    private readonly Random _random;
    private readonly Turns _turns;
    private readonly Glide _gaze = new(), _head = new(), _trunk = new(), _tip = new();
    private readonly Vector2 _limit;
    private Vector2 _mark;
    private bool _away;
    private double _nextGlance, _lookEnds, _nextScan, _nextTip;

    public Look(LookTuning set, Random random, Turns turns)
    {
        (_set, _random, _turns) = (set, random, turns);
        _limit = new Vector2(set.EyeLimit, set.EyeLimit * 0.7f);
        _nextScan = random.Range(0.6f, 1.6f);
        Rest(0);
    }

    /// <summary>Puts every wait back to a fresh one, counted from now.</summary>
    public void Rest(double t)
    {
        _nextGlance = t + _random.Range(7f, 13f);
        _nextTip = t + _random.Range(50f, 110f);
    }

    /// <summary>Does one thing now, by name. Returns whether it knows the name.</summary>
    public bool Do(string what, string? which, double t, Vector2 camera)
    {
        if (what == "glance") Glance(t, camera, _set.Sights.FirstOrDefault(s => s.Name == which));
        else if (what == "neck") EaseNeck(t);
        else return false;
        return true;
    }

    /// <summary>The direction of the eyes, held within what the eyes can do from where the head is.</summary>
    public Vector2 Gaze { get; private set; }
    public Vector2 Head { get; private set; }

    /// <summary>Degrees the head is tipped over, + with its left side up.</summary>
    public float Tipped { get; private set; }

    /// <summary>Degrees the chest and the hips have turned to help, to his left.</summary>
    public float Chest { get; private set; }
    public float Hips { get; private set; }

    /// <summary>What he is looking at.</summary>
    public string At { get; private set; } = "";

    /// <summary>The size of a gaze shift that began this moment, degrees; 0 otherwise. The lids want to know.</summary>
    public float Jumped { get; private set; }

    /// <param name="t">Now.</param>
    /// <param name="camera">Where the camera is from his eyes, in the same angles.</param>
    /// <param name="free">Whether he may decide to look elsewhere, or is following cues.</param>
    public void Advance(double t, Vector2 camera, bool free)
    {
        Jumped = 0f;
        if (_set.Amount > 0f)
        {
            if (_away && t >= _lookEnds) Home(t);
            else if (free && !_away && t >= _nextTip && _turns.Free(t)) EaseNeck(t);
            else if (free && !_away && t >= _nextGlance) Glance(t, camera);
            else if (t >= _nextScan) Scan(t);
        }
        var gaze = _gaze.At(t);
        var head = _head.At(t);
        var trunk = _trunk.At(t);
        Tipped = _tip.At(t).X;
        Head = new Vector2(head.X, head.Y);
        Chest = trunk.X;
        Hips = trunk.Y;
        Gaze = Head + new Vector2(Soft(gaze.X - head.X, _limit.X), Soft(gaze.Y - head.Y, _limit.Y));
    }

    /// <summary>Up to three quarters of the limit untouched, then easing against it.</summary>
    private static float Soft(float x, float limit)
    {
        var free = limit * 0.75f;
        var over = MathF.Abs(x) - free;
        return over <= 0f ? x : MathF.Sign(x) * (free + (limit - free) * MathF.Tanh(over / (limit - free)));
    }

    /// <summary>The head tips over to one side, stays a moment, and comes back: the weight of a helmet he is not wearing.</summary>
    private void EaseNeck(double t)
    {
        _nextTip = t + _random.Wait(_set.TipEvery, 70f);
        _nextGlance = Math.Max(_nextGlance, t + 5f);
        var over = _set.Tip * _random.Range(0.75f, 1.15f) * (_random.NextSingle() < 0.5f ? -1f : 1f);
        var there = _random.Range(0.8f, 1.1f);
        var hold = _random.Range(0.3f, 0.7f);
        _tip.MoveTo(new Vector3(over, 0f, 0f), t, there);
        _tip.MoveTo(Vector3.Zero, t + there + hold, there * 1.25f);
        _turns.Take(t, there * 2.3f + hold);
    }

    private void Glance(double t, Vector2 camera, Sight? sight = null)
    {
        // The camera only while it is somewhere he could look without turning round.
        var sights = _set.Sights.Where(s => !s.Camera || (MathF.Abs(camera.X) < 55f && MathF.Abs(camera.Y) < 25f)).ToArray();
        if (sight is { Camera: true } && !sights.Contains(sight)) sight = null;
        if (sights.Length == 0) { _nextGlance = t + _set.GlanceEvery; return; }
        var draw = _random.NextSingle() * sights.Sum(s => s.Chance);
        sight ??= sights.First(s => (draw -= s.Chance) <= 0f || s == sights[^1]);
        At = sight.Name;
        _away = true;
        _lookEnds = t + 0.6f + _random.Range(sight.Hold);
        var scatter = new Vector2(_random.Range(-1f, 1f), _random.Range(-0.3f, 0.3f)) * sight.Scatter;
        Turn(t, (sight.Camera ? camera : new Vector2(sight.Left, sight.Up)) + scatter);
    }

    private void Home(double t)
    {
        At = "the distance";
        _away = false;
        _nextGlance = t + _random.Wait(_set.GlanceEvery, 5f);
        Turn(t, new Vector2(_random.Range(-3f, 3f), _random.Range(-0.8f, 0.8f)));
    }

    /// <summary>A look somewhere else: eyes, head, trunk, in that order.</summary>
    private void Turn(double t, Vector2 mark)
    {
        var from = _head.Target;
        _mark = mark;
        Jump(t, mark);
        // The head falls short of the mark, by a different amount each time.
        var share = _set.HeadShare * _random.Range(0.85f, 1.12f);
        var head = new Vector3(mark.X * share, mark.Y * share, 0f);
        var size = head.DistanceTo(from);
        var seconds = (0.57f + 0.0069f * size) * _random.Range(1.1f, 1.55f);
        var start = t + _random.Range(0.04f, 0.11f);
        _head.MoveTo(head, start, seconds);
        _trunk.MoveTo(new Vector3(mark.X * _set.ChestShare, mark.X * _set.HipShare, 0f), start + 0.067, seconds * 1.6f);
        _nextScan = t + _random.LogNormal(_set.RestSeconds, 0.45f) + 0.3f;
    }

    /// <summary>The eyes move on to another point of the same view, or just twitch off the one they are on.</summary>
    private void Scan(double t)
    {
        _nextScan = t + 0.15f + _random.LogNormal(_set.RestSeconds, 0.55f);
        if (_random.NextSingle() < 0.35f)
        {
            var gaze = _gaze.Target;
            Jump(t, new Vector2(gaze.X + _random.Range(-0.5f, 0.5f), gaze.Y + _random.Range(-0.3f, 0.3f)));
            return;
        }
        var point = _mark + new Vector2(_random.Range(-1f, 1f) * _set.Scan[0], _random.Range(-1f, 1f) * _set.Scan[1]);
        Jump(t, point);
        var head = _mark * _set.HeadShare + (point - _mark) * _set.ScanHeadShare;
        _head.MoveTo(new Vector3(head.X, head.Y, 0f), t + 0.08f, _random.Range(0.9f, 1.5f));
    }

    private void Jump(double t, Vector2 to)
    {
        var size = new Vector2(_gaze.Target.X, _gaze.Target.Y).DistanceTo(to);
        _gaze.MoveTo(new Vector3(to.X, to.Y, 0f), t, 0.021f + 0.0022f * size);
        Jumped = size;
    }
}

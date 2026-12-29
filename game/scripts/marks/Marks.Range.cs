using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

namespace Hexcom.Game.Fx;

// How far somebody can shoot and see. The answers and the pictures are both made on another thread, one at a time and the newest wish first, so
// nothing waits however fast the cursor goes.
public partial class Marks
{
    /// <summary>From here on up a chance is a good one, and from there a poor one.</summary>
    public const float GoodChance = 0.55f, PoorChance = 0.25f;

    // Violet is nobody else's: the ways to move are cyan to amber, the enemy is red, the way out green and the smoke white.
    private static bool Cool => Interface.HudStyle.Slate;
    public static Color ShotGood => Cool ? new(0.60f, 0.88f, 0.94f) : new(0.84f, 0.62f, 0.90f);
    public static Color ShotPoor => Cool ? new(0.52f, 0.74f, 0.80f) : new(0.68f, 0.60f, 0.86f);
    public static Color ShotHardly => Cool ? new(0.50f, 0.62f, 0.67f) : new(0.60f, 0.62f, 0.80f);
    public static Color InSight => Cool ? new(0.80f, 0.86f, 0.87f) : new(0.89f, 0.88f, 0.93f);

    private const int PicturesKept = 48;

    private readonly Dictionary<object, Image> _rangePictures = new();
    private readonly LinkedList<object> _rangeOrder = new();
    private Projector? _range;
    private Task<(object Key, RangeGround Ground, Drawing Drawn)>? _ranging;
    private (object Key, Func<RangeGround> Ground, Func<RangeValues> Values)? _rangeNext;
    private object? _rangeUp, _rangeWanted;
    private RangeGround? _rangeGround;
    private ImageTexture? _rangeIs, _rangeWas;
    private float _rangeBlend = 1f;
    private Vector4 _rangeArc = new(0f, 0f, 0f, -1f);

    /// <summary>For the performance check, milliseconds: the last picture and the slowest on their thread and the slowest to be put up on this one, the first left out.</summary>
    public (double Last, double Worst, int Made, double PutUp) RangeTook { get; private set; }

    /// <summary>
    /// Show the ground somebody could shoot at, in bands by the chance, and round it what he could only see. Light and lines: what he cannot see is
    /// left as it is. Call it as often as you like. Both functions are called on another thread, and only if the key is a new one.
    /// </summary>
    /// <param name="key">Whatever the answer hangs on, equal when it would be the same picture.</param>
    public void ShowRange(object key, Func<RangeGround> ground, Func<RangeValues> values)
    {
        if (key.Equals(_rangeWanted)) return;
        _rangeWanted = key;
        if (_rangePictures.TryGetValue(key, out var picture) && _rangeGround is { } known)
        {
            _rangeNext = null;
            Keep(key, picture);
            PutUpRange(key, known, picture);
            return;
        }
        _rangeNext = (key, ground, values);
        StartRange();
        if (!Immediate) return;
        while (_ranging is { } at) { at.Wait(); TakeRange(); }
    }

    /// <summary>For somebody who will wait with his weapon on an arc: what lies outside it is dimmed. Compass degrees; 360 for all round.</summary>
    public void TurnRange(Vector3 from, float bearing, float degrees)
    {
        _rangeArc = degrees >= 360f ? new Vector4(0f, 0f, 0f, -1f) : new Vector4(from.X, from.Z, Mathf.DegToRad(bearing), Mathf.Cos(Mathf.DegToRad(degrees / 2f)));
        _range?.Set("arc", _rangeArc);
    }

    /// <summary>Put it away. What was worked out is kept.</summary>
    public void HideRange()
    {
        (_rangeWanted, _rangeUp, _rangeNext) = (null, null, null);
        _range?.Fade();
    }

    /// <summary>The range on the ground is the one last asked for.</summary>
    public bool RangeReady => _rangeUp is not null && _rangeUp.Equals(_rangeWanted);

    private void StartRange()
    {
        if (_ranging is not null || _rangeNext is not { } next) return;
        _rangeNext = null;
        _ranging = Task.Run(() =>
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var ground = next.Ground();
            var picture = ground.Draw(next.Values(), GoodChance, PoorChance);
            var took = clock.Elapsed.TotalMilliseconds;
            RangeTook = (took, RangeTook.Made < 1 ? 0 : Math.Max(RangeTook.Worst, took), RangeTook.Made + 1, RangeTook.PutUp);
            return (next.Key, ground, picture);
        });
        _running.RemoveAll(t => t.IsCompleted);
        _running.Add(_ranging);
    }

    private void TakeRange()
    {
        if (_ranging is not { IsCompleted: true } done) return;
        _ranging = null;
        if (done.IsFaulted) GD.PushError(done.Exception!.ToString());
        else
        {
            var (key, ground, drawn) = done.Result;
            var picture = drawn.Picture();
            Keep(key, picture);
            if (key.Equals(_rangeWanted)) PutUpRange(key, ground, picture);
        }
        StartRange();
    }

    private void Keep(object key, Image picture)
    {
        if (_rangePictures.TryAdd(key, picture)) _rangeOrder.AddLast(key);
        else { _rangeOrder.Remove(key); _rangeOrder.AddLast(key); }
        if (_rangeOrder.Count <= PicturesKept) return;
        _rangePictures.Remove(_rangeOrder.First!.Value);
        _rangeOrder.RemoveFirst();
    }

    /// <summary>Making its shader takes fifty milliseconds. The picture that comes from another thread may be too late to have it made behind the briefing.</summary>
    public void ReadyRange() => _range ??= Add(new Projector("mark_range", 0));

    private void PutUpRange(object key, RangeGround ground, Image picture)
    {
        var began = Time.GetTicksUsec();
        var fresh = _range is null || _rangeUp is null;
        _range ??= Add(new Projector("mark_range", 0));
        if (!ReferenceEquals(ground, _rangeGround))
        {
            _rangeGround = ground;
            _range.Set("levels", ImageTexture.CreateFromImage(ground.Levels.Picture()));
            _range.Set("area", Corner(ground.Area));
            _range.Set("deepest", RangeGround.Deepest);
            _range.Set("arc", _rangeArc);
            Tint(_range);
            Cover(_range, ground.Area, ground.Lowest, ground.Highest);
            (_rangeIs, _rangeWas) = (null, null);
        }

        // One slides into the next: the eye follows the edge instead of seeing two pictures.
        (_rangeWas, _rangeIs) = (_rangeIs, _rangeWas);
        if (_rangeIs is null) _rangeIs = ImageTexture.CreateFromImage(picture);
        else _rangeIs.Update(picture);
        _rangeBlend = fresh || _rangeWas is null || Immediate ? 1f : 0f;
        _range.Set("fields", _rangeIs);
        _range.Set("was", _rangeWas ?? _rangeIs);
        _range.Set("blend", _rangeBlend);
        _rangeUp = key;
        _range.Show();
        RangeTook = RangeTook with { PutUp = RangeTook.Made < 2 ? 0 : Math.Max(RangeTook.PutUp, (Time.GetTicksUsec() - began) / 1000.0) };
    }

    private bool? _tinted;

    private void Tint(Projector range)
    {
        _tinted = Cool;
        range.Set("hatched", Cool ? 1f : 0f);
        foreach (var (name, colour) in new[] { ("good", ShotGood), ("poor", ShotPoor), ("hardly", ShotHardly), ("sight", InSight) }) range.Set(name, colour);
    }

    private void SlideRange(float delta)
    {
        if (_range is not null && _tinted is not null && _tinted != Cool) Tint(_range);
        if (_rangeBlend >= 1f || _range is null) return;
        _rangeBlend = Mathf.MoveToward(_rangeBlend, 1f, delta * 7f);
        _range.Set("blend", _rangeBlend);
    }
}

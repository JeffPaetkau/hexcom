using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Hexcom.Game.Fx;
using Hexcom.Rules;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;
using Soldier = Hexcom.Rules.Battles.Soldier;

namespace Hexcom.Game.Play;

/// <summary>
/// Answers to "what if" for the soldier whose turn it is, asked of the rules once and kept until something changes: the cursor asks
/// again every frame. Only to be asked while the referee is idle.
/// </summary>
public sealed class Survey
{
    private const float ArcReach = 26f, EyeHeight = 1.3f;

    private readonly SideView _view;
    private readonly Dictionary<Order, OrderPlan> _plans = new();
    private readonly Dictionary<(Hex, Stance), HexReport> _reports = new();
    private Reach? _reach;
    private readonly List<(Vector2 A, Vector2 B)> _tall;

    public Survey(SideView view)
    {
        _view = view;
        _tall = TallEdges(view.Field.Site).ToList();
    }

    public Soldier? Active => _view.Active;

    /// <summary>The slowest answer so far, milliseconds, for the performance check.</summary>
    public double Slowest { get; private set; }

    public string SlowestWas { get; private set; } = "";

    /// <summary>Something happened: forget everything.</summary>
    public void Forget()
    {
        _plans.Clear();
        _reports.Clear();
        _reach = null;
    }

    /// <summary>He goes as he stands: a crouching soldier creeps.</summary>
    public Gait Gait => Active?.Stance == Stance.Crouching ? Gait.Crouched : Gait.Walk;

    public Reach? Reach => Active is { } a ? _reach ??= Timed("reach", () => _view.Reach(a, Gait)) : null;

    public OrderPlan Plan(Order order)
        => _plans.TryGetValue(order, out var plan) ? plan : _plans[order] = Timed(order.GetType().Name, () => _view.Plan(order));

    public HexReport Report(Hex hex, Stance stance)
        => _reports.TryGetValue((hex, stance), out var report) ? report : _reports[(hex, stance)] = Timed("report", () => _view.Report(hex, stance));

    private T Timed<T>(string what, Func<T> ask)
    {
        var start = System.Diagnostics.Stopwatch.GetTimestamp();
        var answer = ask();
        var took = System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        if (took > Slowest) (Slowest, SlowestWas) = (took, what);
        return answer;
    }

    /// <summary>What could still be fired out of turn with so much in the bank.</summary>
    public static ReachBand Band(Soldier soldier, int bank)
    {
        var modes = soldier.Weapon.Modes;
        var snap = modes.Min(m => soldier.Stats.Costs.Shot(m.Ap));
        var aimed = modes.Where(m => m.Rounds == 1).Max(m => soldier.Stats.Costs.Shot(m.Ap));
        return bank >= aimed ? ReachBand.Aimed : bank >= snap ? ReachBand.Snap : ReachBand.Spent;
    }

    /// <summary>The outline of an arc on the ground, cut off where a wall or something taller than a crouching man stands in it.</summary>
    public IReadOnlyList<Vector2> Fan(Vector3 apex, float bearing, float degrees, float reach = ArcReach)
    {
        var from = new Vector2(apex.X, apex.Z);
        var points = new List<Vector2>();
        var steps = Math.Max(12, (int)(degrees / 2.5f));
        for (var i = 0; i <= steps; i++)
        {
            var ahead = Bearings.Ahead(bearing - degrees / 2f + degrees * i / steps);
            var direction = new Vector2(ahead.X, ahead.Z);
            var length = reach;
            foreach (var (a, b) in _tall)
            {
                if (Geometry2D.SegmentIntersectsSegment(from + direction * 0.4f, from + direction * reach, a, b).AsVector2OrNull() is { } cut)
                    length = Math.Min(length, from.DistanceTo(cut));
            }
            points.Add(from + direction * length);
        }
        return points;
    }

    private IEnumerable<(Vector2, Vector2)> TallEdges(Site site)
    {
        foreach (var wall in site.Walls)
            if (wall.Foot < EyeHeight && wall.Height > EyeHeight && wall.Matter is Matter.Solid or Matter.Light && wall.Foot < 0.5) yield return (wall.A.ToVector(), wall.B.ToVector());
        foreach (var door in site.Doors)
            if (!_view.Field.IsOpen(door.Id)) yield return (door.A.ToVector(), door.B.ToVector());
        foreach (var prop in site.Props)
        {
            if (prop.Height < EyeHeight) continue;
            var corners = Rules.Sites.Plan.Corners(prop.Centre, prop.Width, prop.Depth, prop.TurnDegrees);
            for (var i = 0; i < 4; i++) yield return (corners[i].ToVector(), corners[(i + 1) % 4].ToVector());
        }
    }

    /// <summary>What nobody walks through, for the marks on the ground to stop at.</summary>
    public IReadOnlyList<Barrier> Barriers()
    {
        var site = _view.Field.Site;
        var barriers = new List<Barrier>();
        foreach (var wall in site.Walls)
            if (wall.Foot < 0.5) barriers.Add(new Barrier(wall.A.ToVector(), wall.B.ToVector(), (float)wall.Thickness));
        foreach (var prop in site.Props)
            barriers.AddRange(Barrier.Box(prop.Centre.ToVector(), (float)prop.Width, (float)prop.Depth, (float)prop.TurnDegrees));
        return barriers;
    }
}

internal static class Variants
{
    public static Vector2? AsVector2OrNull(this Variant value) => value.VariantType == Variant.Type.Vector2 ? value.AsVector2() : null;
}

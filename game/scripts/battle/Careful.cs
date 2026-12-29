using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Hexcom.Rules;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Hexcom.Rules.Sites;
using Soldier = Hexcom.Rules.Battles.Soldier;

namespace Hexcom.Game.Play;

/// <summary>
/// A patient player for the tests: creeps along the way the briefing draws until the squad is found or the building is near, and only then
/// lets the stand-in mind take over. It may send one man to the generator switch first.
/// </summary>
public sealed class Careful : IMind
{
    private const float HandOver = 30f;

    private readonly IMind _then;
    private readonly IReadOnlyList<Vector2> _route;
    private readonly Vector2? _switch;
    private bool _taken;

    public Careful(IMind then, IReadOnlyList<Vector2> route, Site site, bool useSwitch)
    {
        _then = then;
        _route = route;
        if (useSwitch) _switch = site.Places.First(p => p.Kind == PlaceKind.Power).At.ToVector();
    }

    public ReactionOption React(SideView view, ReactionOffer offer) => _then.React(view, offer);

    public Order Decide(SideView view, Soldier me)
    {
        var errand = _switch is not null && !view.Mission.PowerCut && me.Id == view.Own.Where(s => s.InPlay).Min(s => s.Id);
        var fighting = view.Mission.AlarmRaised || view.Mission.Statistics.Shots > 0;
        if (!fighting && errand)
        {
            var use = new UseOrder();
            if (view.Plan(use) is { Allowed: true } plan && At(me.Hex).DistanceTo(_switch!.Value) < 3f) return use;
            return Creep(view, me, h => At(h).DistanceTo(_switch!.Value), 0, true) ?? _then.Decide(view, me);
        }

        // Nobody goes in before the lights are out.
        var left = Left(At(me.Hex));
        if (!_taken && !fighting && _switch is not null && !view.Mission.PowerCut && left < HandOver + 15f) return new EndTurnOrder();
        _taken |= fighting || view.Own.Where(s => s.InPlay).All(s => Left(At(s.Hex)) < HandOver);
        if (_taken) return _then.Decide(view, me);
        return left < HandOver ? new EndTurnOrder() : Creep(view, me, h => Math.Max(Left(At(h)), HandOver - 2f), 30) ?? new EndTurnOrder();
    }

    private static Order? Creep(SideView view, Soldier me, Func<Hex, float> left, int keep, bool hurries = false)
    {
        if (me.Stance != Stance.Crouching && !hurries) return new StanceOrder(Stance.Crouching);
        var here = left(me.Hex);
        var there = Nearer(Gait.Crouched);
        // A crouched turn does not always reach round a building, and from behind it nothing within reach is nearer.
        if (there.Cost <= 0 && hurries && Nearer(Gait.Walk) is { Cost: > 0 } round) return new MoveOrder(round.Hex, Gait.Walk);
        return there.Cost > 0 ? new MoveOrder(there.Hex, Gait.Crouched) : new EndTurnOrder();

        Reached Nearer(Gait gait) => view.Reach(me, gait).All.Where(r => r.ApAfter >= keep && left(r.Hex) < here - 0.8f).OrderBy(r => left(r.Hex)).ThenBy(r => r.Cost).FirstOrDefault();
    }

    /// <summary>What is left of the way from a place, straying from it counted three times over.</summary>
    private float Left(Vector2 at)
    {
        var best = float.MaxValue;
        var after = 0f;
        for (var i = _route.Count - 1; i > 0; i--)
        {
            var on = Geometry2D.GetClosestPointToSegment(at, _route[i - 1], _route[i]);
            best = Math.Min(best, at.DistanceTo(on) * 3f + on.DistanceTo(_route[i]) + after);
            after += _route[i].DistanceTo(_route[i - 1]);
        }
        return best;
    }

    private static Vector2 At(Hex hex) => hex.Point().ToVector();
}

/// <summary>For a picture: lies in wait whenever it can.</summary>
public sealed class Lurker : IMind
{
    private readonly IMind _then;

    public Lurker(IMind then) => _then = then;

    public ReactionOption React(SideView view, ReactionOffer offer) => _then.React(view, offer);

    public Order Decide(SideView view, Soldier me)
        => view.Plan(new ArmAmbushOrder(me.Facing)) is { Allowed: true } plan ? plan.Order : new EndTurnOrder();
}

/// <summary>For the tests: whoever has smoke and somebody in view puts it between them, and then the other mind goes on.</summary>
public sealed class Smoker : IMind
{
    private readonly IMind _then;

    public Smoker(IMind then) => _then = then;

    public ReactionOption React(SideView view, ReactionOffer offer) => _then.React(view, offer);

    public Order Decide(SideView view, Soldier me)
    {
        if (me.Smokes > 0)
            foreach (var them in view.ContactsOf(me.Id).Where(c => c.InView))
                if (view.Plan(new ThrowOrder(Before(me.Hex, them.Place), GrenadeKind.Smoke)) is { Allowed: true, Smoke.Cuts: { Count: > 0 } cuts } plan && cuts.Any(c => c.Hidden))
                    return plan.Order;
        return _then.Decide(view, me);
    }

    /// <summary>A little way in front of him, towards the other.</summary>
    public static Hex Before(Hex from, Hex to)
    {
        var (a, b) = (from.Point().ToVector(), to.Point().ToVector());
        var at = a + (b - a).LimitLength(Mathf.Min(8f, a.DistanceTo(b) / 2f));
        return Hex.At(at.X, at.Y);
    }
}

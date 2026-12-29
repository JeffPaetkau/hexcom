using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Hexcom.Game.Fx;
using Hexcom.Rules;
using Hexcom.Rules.Battles;
using Soldier = Hexcom.Rules.Battles.Soldier;

namespace Hexcom.Game.Play;

// Walked by hand: as long as a key is down he goes where it says from where the mouse looks, piece by piece, and no hex is felt. What wants a second press,
// a door, a wall, a run too long, is still ordered as before.
public sealed partial class Intent
{
    /// <summary>
    /// One order's worth, metres, and how far ahead of the picture he may be ordered: what is ordered he walks to its end, so with the key let go he comes to
    /// a stand within that. Running he needs more of it, to have it in time and to stop in.
    /// </summary>
    private const float Piece = 0.125f, Lead = 0.25f, RunsLead = 0.6f;

    /// <summary>Up against something with the key down: tried again so often, milliseconds, for he may be turned past it meanwhile.</summary>
    private const ulong Again = 120;

    private readonly HashSet<StepWay> _down = new();
    private bool _against, _far;
    private int _from;
    private ulong _triedAt;
    private StepWay? _asksNext;
    private ulong _longRunAt;

    /// <summary>Metres the picture has still to show of his walk, and whether nothing but that and what is known already waits to be shown.</summary>
    public Func<int, float?>? StrollLeft { get; init; }
    public Func<int, bool>? MayGoOn { get; init; }

    /// <summary>He is on a walk by hand, which goes on or is just coming to its end.</summary>
    public bool Strolling { get; private set; }

    /// <summary>What this walk has cost him so far and what he has left, while he goes.</summary>
    public (int Spent, int Left)? Tally => Strolling && _stage.OwnOf(_stage.Active) is { } own ? (Math.Max(0, _from - own.Ap), own.Ap) : null;

    /// <summary>A long run was refused once: the same key again means it. What it takes from his next turn.</summary>
    public int? LongRun { get; private set; }

    /// <summary>From the way he looks to the way the keys say, degrees, or null with none down or two that are against each other.</summary>
    private float? Keys
    {
        get
        {
            var x = (_down.Contains(StepWay.Right) ? 1 : 0) - (_down.Contains(StepWay.Left) ? 1 : 0);
            var y = (_down.Contains(StepWay.Ahead) ? 1 : 0) - (_down.Contains(StepWay.Back) ? 1 : 0);
            return x == 0 && y == 0 ? null : Mathf.RadToDeg(Mathf.Atan2(x, y));
        }
    }

    /// <summary>Whichever way he goes, he looks where the mouse does, and turns with it on the way.</summary>
    private StrideOrder Piecewise(Soldier me, float off, float metres = Piece)
    {
        // Nobody runs backwards or aside.
        var gait = _survey.Gait == Gait.Run && Math.Abs(off) > 50f ? Gait.Walk : _survey.Gait;
        return new StrideOrder(Mathf.PosMod(Way(me) + off, 360f), metres, gait, Facing: Way(me));
    }

    /// <summary>A key was pressed that is a way to go. True when he goes, or it was seen to that he cannot.</summary>
    private void SetOff(StepWay way)
    {
        var me = Me!;
        _against = false;
        // With a wall or a door before him the first press has asked already.
        if (_armed is { } armed && armed.Way == way)
        {
            Take(way);
            return;
        }
        _armed = null;
        _far = LongRun is not null && Time.GetTicksMsec() - _longRunAt > SecondPress;
        if (!Goes(me, Keys ?? Aside(way), true)) Blocked(way, _survey.Plan(Piecewise(me, Keys ?? Aside(way))));
    }

    /// <summary>What lies before him while he stands: a metre of walking and its price, or what would be asked of him there.</summary>
    private NextStep Before(Soldier me)
    {
        var plan = _survey.Plan(Piecewise(me, 0, 1f));
        if (plan is { Allowed: false, Refusal: "The door is shut" or "There is something to climb over" } or { Move.Stops: "The door is shut" or "There is something to climb over" } && Of(StepWay.Ahead) is { Asks: not null } step) return step;
        return new NextStep(plan.Move?.Steps[^1].Hex ?? me.Hex, StepWay.Ahead, plan, LongRun is { } less ? $"W again: long run, {less} AP fewer next turn" : null, LongRun is not null) { Free = true };
    }

    /// <summary>The first piece of a walk, if there is one.</summary>
    private bool Goes(Soldier me, float off, bool pressed)
    {
        var order = Piecewise(me, off);
        if (_survey.Plan(order) is not { Allowed: true }) return false;
        if (pressed) Sound.Instance?.Play(Cue.Tick);
        (_from, _against, StoppedBy, Strolling, Stepping) = (me.Ap, false, "", true, true);
        _walking = Keys is not null;
        LongRun = null;
        _survey.Underway = true;
        Shut();
        _referee.Stride(order, _far);
        Given?.Invoke(order);
        return true;
    }

    /// <summary>Why not: what can be opened or climbed is asked for, against the rest he only stands, and goes on as soon as he is turned past it.</summary>
    private void Blocked(StepWay way, OrderPlan plan)
    {
        if (plan.Short > 0 || plan.Refusal?.Contains("point") == true)
        {
            Refuse(plan.Refusal!);
            return;
        }
        if (plan.Refusal is "The door is shut" or "There is something to climb over" && Of(way) is { Asks: not null })
        {
            Take(way);
            return;
        }
        _against = Keys is not null;
        if (!_against) Refuse(plan.Refusal ?? "no way through there");
    }

    /// <summary>Once a frame while he is on his way.</summary>
    private void Stroll()
    {
        if (!Strolling)
        {
            if (_asksNext is { } way && Open && !_referee.Busy)
            {
                _asksNext = null;
                if (Of(way) is { Asks: not null } step) Arm(step);
            }
            if (_against && Keys is { } still && Open && !_referee.Busy && Mode == Mode.Move && Me is { } him && Time.GetTicksMsec() - _triedAt > Again)
            {
                _triedAt = Time.GetTicksMsec();
                Goes(him, still, false);
            }
            if (Keys is null) _against = false;
            return;
        }

        if (_stage.Active is not { } id || Offer is not null)
        {
            (Strolling, _walking) = (false, false);
            return;
        }
        if (!_referee.Drained) return;
        if (_referee.Battle.Phase != Phase.Order || _referee.Battle.Active?.Id != id)
        {
            (Strolling, _walking) = (false, false);
            return;
        }

        var last = _referee.Strode;
        if (_walking && last is { Allowed: false }) Ended(last);
        if (_walking && Keys is { } off && MayGoOn?.Invoke(id) != false)
        {
            var left = StrollLeft?.Invoke(id) ?? 0;
            if (left > (_survey.Gait == Gait.Run ? RunsLead : Lead) - Piece + 1e-3f) return;
            if (Open) Shut();
            _referee.Stride(Piecewise(_referee.Battle.Active, off), _far);
            return;
        }
        // Something waits to be seen: whether it stops him is said when it is.
        if (_walking && Keys is not null) return;
        _walking = false;
        Strolling = false;
        _survey.Underway = false;
        if (Open) Shut();
        _referee.Submit(new HaltOrder());
    }

    /// <summary>The rules would not have him go on.</summary>
    private void Ended(OrderPlan plan)
    {
        if (plan.Refusal == Referee.LongRun)
        {
            (LongRun, _longRunAt) = (plan.TiresBy, Time.GetTicksMsec());
            Stop("long run");
        }
        else if (plan.Refusal is "The door is shut" or "There is something to climb over")
        {
            _asksNext = _down.Contains(StepWay.Ahead) ? StepWay.Ahead : _down.FirstOrDefault();
            Stop(plan.Refusal);
        }
        else if (plan.Refusal?.Contains("point") == true) Stop(plan.Refusal);
        else
        {
            // Along the wall he slides by himself; here he can only stand, until he looks another way.
            _against = true;
            StoppedBy = plan.Refusal ?? "";
            _walking = false;
        }
    }
}

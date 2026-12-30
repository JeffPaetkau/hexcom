using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Hexcom.Game.Interface;
using Hexcom.Rules;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Soldier = Hexcom.Rules.Battles.Soldier;

namespace Hexcom.Game.Play;

// Q and E held: his head goes out to the left or the right, past the corner beside him or to the gap of the door before him, and comes back when the key is let go.
public sealed partial class Intent
{
    /// <summary>At a gap the hand looks aside and his head goes the other way for it, but not for every twitch of it.</summary>
    private const double HeadRests = 0.12;

    /// <summary>As far aside of the gap as his head goes, and as far before it, metres. See Field.BesideTheGap.</summary>
    private const float BesideGap = 0.22f, BeforeGap = 0.2f;

    private Hand? _out, _asked;
    private int _askedFor, _further;
    private double _rests, _hints;
    private double _refusedAt = double.NaN;

    /// <summary>He has put his head to a gap, and is to look straight in: the bearing for that, until the look has it.</summary>
    public float? LooksIn { get; set; }

    /// <summary>What Q and E would do here, or, with his head at a gap, all that can be done with the door: a line each for the card.</summary>
    public IReadOnlyList<string> Looks { get; private set; } = Array.Empty<string>();

    /// <summary>While his head is out: how to get it back. Null while it is where it belongs.</summary>
    public string? Back => Me is { Lean: not null } me && _out is { } side ? $"Let go of {(side == Hand.Left ? "Q" : "E")}: back{(me.PeeksAt is null ? ". Wheel: how far" : "")}" : null;

    /// <summary>For the tests: turned as the mouse turns him when his head goes no further. No key does that any more.</summary>
    internal void ComesRound(int by)
    {
        _turning = by;
        if (by != 0 && Me is { } me) (_pressed, _pressedFor) = (by < 0 ? StepWay.TurnLeft : StepWay.TurnRight, me.Id);
    }

    /// <summary>By the wheel, a quarter of the way for each notch.</summary>
    internal void LeansFurther(int by) => _further += by;

    private void PeekKey(Hand side, InputEventKey key)
    {
        if (!key.Pressed)
        {
            if (_asked == side) _asked = null;
            if (_out == side) _out = null;
            return;
        }
        if (!Keyed || _hud.PageOpen || Offer is not null || key.CtrlPressed || key.AltPressed || _stage.Active is not { } him) return;
        // With his eye at the gap the first key goes on holding him there, and the other one shuts the door.
        if (!(Me is { PeeksAt: not null } && _out is not null)) _out = side;
        (_asked, _askedFor) = (side, him);
        // Whoever is on his way comes to a stand for it.
        if (_walking) (_walking, StoppedBy) = (false, "to look round");
    }

    /// <summary>Once a frame, and an order only while he can be told.</summary>
    private void Peeks()
    {
        if (_hud.PageOpen || Offer is not null) (_out, _asked) = (null, null);
        if (!Open || _referee.Busy || Offer is not null || Strolling || Me is not { } me) return;
        if (_asked is { } side)
        {
            _asked = null;
            if (_askedFor != me.Id) return;
            if (me.PeeksAt is { } door && _out != side) { Submits(new DoorOrder(door, DoorState.Shut)); return; }
            var plan = Peek(me, side);
            if (plan.Peek is { Round: false }) Refuse("Nothing to look round here");
            else if (!plan.Allowed || plan.Peek is not { } peek) Refuse(Lacking(plan));
            else
            {
                if (peek.DoorId is { } to) LooksIn = Into(to);
                (_further, _refusedAt) = (0, double.NaN);
                Submits(plan.Order);
            }
            return;
        }
        if (me.Lean is null) { Hints(me); return; }
        // Seen from above there is no key for it either.
        if (_out is null || !Keyed) { Submits(new LeanOrder(me.Leans.Side, 0)); return; }
        if (me.PeeksAt is { } gap) Beside(me, gap);
        else if (_further != 0)
        {
            var far = Math.Clamp(me.Leans.Far + _further * 0.25, 0.25, 1);
            _further = 0;
            if (far != me.Leans.Far) Submits(new LeanOrder(me.Leans.Side, far));
        }
        Hints(me);
    }

    /// <summary>The rules go by where his body faces, and the player by where he looks: the corner on that side of his look is meant.</summary>
    private OrderPlan Peek(Soldier me, Hand side)
    {
        var plan = _survey.Peek(side);
        if (plan.Order is DoorOrder through)
        {
            if (Math.Abs(Bearings.Difference(Way(me), Into(through.DoorId))) <= 60) return plan;
            plan = _survey.Plan(new LeanOrder(side));
        }
        if (me.Lean is not null || Math.Abs(Bearings.Difference(Way(me), (float)me.Facing)) < 15 || OnSide(plan)) return plan;
        var other = _survey.Plan(new LeanOrder(side == Hand.Left ? Hand.Right : Hand.Left));
        return OnSide(other) ? other : plan with { Peek = plan.Peek is { } peek ? peek with { Round = false } : null };

        bool OnSide(OrderPlan of)
        {
            if (of.Peek is not { Round: true } peek) return false;
            var by = peek.Eyes.ToVector() - _field.Stand(me.Where).ToVector();
            return by.Dot(Bearings.Ahead(Way(me) + 90)) * (side == Hand.Right ? 1 : -1) > 0.08f;
        }
    }

    /// <summary>Straight in at a door from where he stands.</summary>
    private float Into(string id)
    {
        var door = _field.Site.Doors.First(d => d.Id == id);
        Vector2 a = door.A.ToVector(), b = door.B.ToVector(), way = new(a.Y - b.Y, b.X - a.X);
        var feet = _field.Stand(Me!.Where).ToVector();
        if (way.Dot((a + b) / 2 - new Vector2(feet.X, feet.Z)) < 0) way = -way;
        return Bearings.From(default, new Vector3(way.X, 0, way.Y));
    }

    /// <summary>Whoever wants to see what is on the left behind a gap puts his head to the right of it. It is free, and goes by quarters.</summary>
    private void Beside(Soldier me, string door)
    {
        if (LooksIn is not null || (_rests -= GetProcessDeltaTime()) > 0) return;
        var aside = Mathf.Clamp(Bearings.Difference(Into(door), Way(me)), -70f, 70f);
        var wants = Math.Clamp(-Math.Tan(Mathf.DegToRad(aside)) * BeforeGap / BesideGap, -1, 1) * 4;
        var now = (me.Leans.Side == Hand.Right ? 1 : -1) * me.Leans.Far * 4;
        // Half a quarter more than half, or it would go to and fro between two of them.
        if (Math.Abs(wants - now) < 0.7) return;
        var to = Math.Round(wants) / 4;
        if (to == _refusedAt || to * 4 == now) return;
        _rests = HeadRests;
        Order order = to == 0 ? new DoorOrder(door, DoorState.Crack) : new LeanOrder(to > 0 ? Hand.Right : Hand.Left, Math.Abs(to));
        _refusedAt = Submits(order) ? double.NaN : to;
    }

    /// <summary>What it costs to throw something in, wherever it goes in there: the best place is only looked for when he has it in his hand.</summary>
    private OrderPlan Inside(string door, GrenadeKind kind)
    {
        var (a, b) = _field.Site.Doors.First(d => d.Id == door) is var d ? (d.A.ToVector(), d.B.ToVector()) : default;
        var way = Bearings.Ahead(Into(door)) * 2;
        return _survey.Plan(new ThrowInOrder(door, Hex.At((a.X + b.X) / 2 + way.X, (a.Y + b.Y) / 2 + way.Z), kind));
    }

    private bool Submits(Order order)
    {
        if (!_survey.Plan(order).Allowed) return false;
        Shut();
        _referee.Submit(order);
        Given?.Invoke(order);
        return true;
    }

    private void Hints(Soldier me)
    {
        if (!Keyed || Mode != Mode.Move || (_hints -= GetProcessDeltaTime()) > 0) return;
        _hints = 0.15;
        var says = new List<string>();
        if (me.PeeksAt is { } door)
        {
            Says(ActionBar.KeyOf(ActionKind.Door) + ": open", _survey.Plan(new DoorOrder(door)));
            Says(_out == Hand.Left ? "E: shut" : "Q: shut", _survey.Plan(new DoorOrder(door, DoorState.Shut)));
            var throws = new[] { (me.Grenades, ActionKind.Grenade, GrenadeKind.Frag), (me.Smokes, ActionKind.Smoke, GrenadeKind.Smoke), (me.Gases, ActionKind.Gas, GrenadeKind.Gas) }.Where(t => t.Item1 > 0)
                .Select(t => (Key: ActionBar.KeyOf(t.Item2), Plan: Inside(door, t.Item3))).Where(t => t.Plan.Cost > 0).ToList();
            if (throws.Count > 0) says.Add("Throw in, " + string.Join("; ", throws.Select(t => $"{t.Key}: {t.Plan.Cost} AP{(t.Plan.Allowed ? "" : ", too few")}")));
        }
        else if (me.Lean is null)
        {
            var (left, right) = (Peek(me, Hand.Left), Peek(me, Hand.Right));
            if (left.Order is DoorOrder && left.Peek is not null) Says("Q or E: look in", left);
            else
            {
                if (left.Peek is { Round: true }) Says("Q: look round", left);
                if (right.Peek is { Round: true }) Says("E: look round", right);
            }
        }
        if (says.SequenceEqual(Looks)) return;
        Looks = says;
        Version++;

        void Says(string what, OrderPlan plan)
        {
            if (plan.Allowed || plan.Refusal!.Contains("point")) says.Add($"{what}, {plan.Cost} AP{(plan.Heard > 0 ? $", heard {plan.Heard:0} m" : "")}{(plan.Allowed ? "" : ": too few")}");
        }
    }
}

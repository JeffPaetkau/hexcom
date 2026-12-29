using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Hexcom.Game.Fx;
using Hexcom.Game.Interface;
using Hexcom.Rules;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
using Soldier = Hexcom.Rules.Battles.Soldier;

namespace Hexcom.Game.Play;

/// <summary>Which way a key takes him: a step by where he faces, or a turn on the spot.</summary>
public enum StepWay { Ahead, Left, Right, Back, TurnLeft, TurnRight }

/// <summary>The step a key would take now, priced by the rules.</summary>
/// <param name="Asks">What it does besides walking, which wants a second press, or null: "W again: climb over".</param>
/// <param name="Armed">The first of the two presses has been made.</param>
public sealed record NextStep(Hex To, StepWay Way, OrderPlan Plan, string? Asks, bool Armed);

// Moving by keys, with the camera behind his head. Each press is one order of one hex; the first key held walks on until there is something to look at.
public sealed partial class Intent
{
    /// <summary>Somebody who presses twice means it; a key that bounces does not.</summary>
    private const ulong SecondPress = 120;

    /// <summary>The next step is ordered so many seconds before the last one ends, or he would stand for a moment on every hex while the rules work it out.</summary>
    private const double Ahead = 0.2;

    /// <summary>How long the picture of his walk has still to go, seconds.</summary>
    public Func<int, double>? WalkLeft { get; init; }

    private StepWay? _pressed;
    private int _pressedFor;
    private bool _holding, _walking;
    private (Hex To, StepWay Way, ulong At)? _armed;
    private int _wheel;
    private readonly HashSet<(int Subject, bool Noticed)> _stoppedFor = new();
    private readonly Dictionary<int, Rung> _knew = new();

    /// <summary>He is moved by keys and not by clicks: the camera is behind his head.</summary>
    public bool Keyed => _camera.Holder is { Holding: true };

    /// <summary>He is walking on by a key held down.</summary>
    public bool Walking => _walking;

    /// <summary>The step the next press takes: ahead, or the one that wants a second press. Null from above, and where nothing can be ordered.</summary>
    public NextStep? Next { get; private set; }

    /// <summary>Why he last stopped by himself, for the tests.</summary>
    public string StoppedBy { get; private set; } = "";

    // ---- the pace ----

    public Gait Pace => _survey.Gait;

    /// <summary>All there are, from the slowest.</summary>
    public IReadOnlyList<Gait> Paces { get; } = new[] { Gait.Crouched, Gait.Walk, Gait.Run };

    /// <summary>He goes at this pace from his next step on. It costs nothing until then.</summary>
    public void SetPace(Gait pace)
    {
        if (!Open || _referee.Busy || pace == Pace) return;
        _survey.SetPace(pace);
        _armed = null;
        Version++;
    }

    private void Wheel(int by)
    {
        // Turned while he is on his way, it counts from his next step.
        _wheel += by;
    }

    // ---- the keys ----

    private static StepWay? WayOf(InputEvent e)
        => e.IsAction(Bindings.Forward) ? StepWay.Ahead : e.IsAction(Bindings.Left) ? StepWay.Left : e.IsAction(Bindings.Right) ? StepWay.Right : e.IsAction(Bindings.Back) ? StepWay.Back
            : e.IsAction(Bindings.TurnLeft) ? StepWay.TurnLeft : e.IsAction(Bindings.TurnRight) ? StepWay.TurnRight : null;

    private void StepKey(InputEventKey key)
    {
        if (key.Echo || WayOf(key) is not { } way) return;
        if (!key.Pressed)
        {
            if (way == StepWay.Ahead) _holding = _walking = false;
            return;
        }
        if (!Keyed || _hud.PageOpen || Offer is not null || key.CtrlPressed || key.AltPressed || _stage.Active is not { } him) return;
        (_pressed, _pressedFor) = (way, him);
        if (way == StepWay.Ahead) _holding = true;
    }

    /// <summary>Once a frame: what was pressed is ordered as soon as he can be told.</summary>
    private void Walk()
    {
        if (!Keyed || _hud.PageOpen || Offer is not null) (_pressed, _walking, _holding, _wheel) = (null, false, _holding && !_hud.PageOpen, 0);
        if (Open && !_referee.Busy && Me is { } me && (WalkLeft?.Invoke(me.Id) ?? 0) < Ahead)
        {
            if (_wheel != 0)
            {
                var at = Paces.ToList().IndexOf(Pace);
                SetPace(Paces[Mathf.Clamp(at + _wheel, 0, Paces.Count - 1)]);
                _wheel = 0;
            }
            if (_pressed is { } way)
            {
                _pressed = null;
                // With something else in hand the first press only puts that away.
                if (_pressedFor != me.Id) { }
                else if (Mode != Mode.Move) Cancel();
                else Take(way);
            }
            else if (_walking && Mode == Mode.Move) GoOn();
        }
        var next = Keyed && Open && !_referee.Busy && Mode == Mode.Move && Me is not null ? _armed is { } a && Of(a.Way) is { } wanted && wanted.To == a.To ? wanted : Of(StepWay.Ahead) : null;
        if (next == Next) return;
        Next = next;
        Version++;
    }

    private void Take(StepWay way)
    {
        var me = Me!;
        if (way is StepWay.TurnLeft or StepWay.TurnRight)
        {
            _armed = null;
            Give(new TurnOrder(Along(me, way == StepWay.TurnLeft ? -60 : 60)));
            return;
        }
        if (Of(way) is not { } step)
        {
            _armed = null;
            Refuse("no way through there");
            return;
        }
        if (!step.Plan.Allowed)
        {
            _armed = null;
            Refuse(Lacking(step.Plan));
            return;
        }
        if (step.Asks is not null && !(step.Armed && Time.GetTicksMsec() - _armed!.Value.At > SecondPress))
        {
            if (!step.Armed) Arm(step);
            return;
        }
        _armed = null;
        StoppedBy = "";
        if (Give(step.Plan.Order)) _walking = way == StepWay.Ahead && _holding;
    }

    private static string Lacking(OrderPlan plan) => plan.Far is { Short: var few } ? Survey.Short(few) : plan.Refusal!;

    private void Arm(NextStep step)
    {
        _armed = (step.To, step.Way, Time.GetTicksMsec());
        Sound.Instance?.Play(Cue.Tick);
        Version++;
    }

    /// <summary>The key is still down and he has arrived: one more, unless it wants asking or cannot be paid for.</summary>
    private void GoOn()
    {
        if (Of(StepWay.Ahead) is not { } step) Stop("no way through there");
        else if (!step.Plan.Allowed) Stop(Lacking(step.Plan));
        else if (step.Asks is not null)
        {
            Stop(step.Asks);
            Arm(step);
        }
        else Give(step.Plan.Order);
    }

    private void Stop(string why)
    {
        if (_walking) StoppedBy = why;
        _walking = false;
        _pressed = null;
    }

    /// <summary>Something was shown to happen: is it a reason to stand still? Each man only once in a turn, or he who comes and goes behind a row of crates would stop every step.</summary>
    public void Heed(BattleEvent e)
    {
        switch (e)
        {
            case TurnBegan or TurnEnded:
                _stoppedFor.Clear();
                (_pressed, _walking, _armed) = (null, false, null);
                break;
            case ContactChanged c when _stage.IsOurs(c.Observer):
                if (Cast.Drawn(c.Contact) && !(c.WasInView && c.Before >= Rung.Alerted) && _stoppedFor.Add((c.Subject, false))) Stop("somebody in sight");
                var noticed = c.Contact.Mind.Noticed ?? Rung.Unaware;
                if (noticed > _knew.GetValueOrDefault(c.Subject, Rung.Unaware) && _stoppedFor.Add((c.Subject, true))) Stop("somebody noticed");
                _knew[c.Subject] = noticed;
                break;
            case ShotFired s when !_stage.IsOurs(s.Shooter):
            case ShotGlimpsed:
            case GrenadeThrown g when !_stage.IsOurs(g.Soldier):
            case GrenadeBurst:
            case Hurt h when _stage.IsOurs(h.Soldier):
            case AlarmRaised:
                Stop("shots");
                break;
        }
    }

    // ---- which hex that is ----

    /// <summary>The bearing of the hexes' own six directions nearest to where he faces, and so many degrees round from it.</summary>
    private static double Along(Soldier me, int off) => Mathf.PosMod(Math.Round(me.Facing / 60) * 60 + off, 360);

    private NextStep? Of(StepWay way)
    {
        var me = Me!;
        var off = way switch { StepWay.Left => -60, StepWay.Right => 60, StepWay.Back => 180, _ => 0 };
        var to = Beside(me.Hex, Along(me, off));
        var plan = _survey.Plan(StepTo(to, way));
        // One step and not a way round to the same place.
        var round = plan is { Allowed: true, Move.Steps.Count: > 2 };
        // Over a wall or through a door it is often two hexes, between the six directions: that is meant when it is what he looks at, or when there is nothing else.
        if (way != StepWay.Back && (round || !plan.Allowed || Math.Abs(Astray(me, me.Hex, to, off)) > 15) && Across(me, way, off, round || !plan.Allowed ? 45 : 15) is var (over, by)) (to, plan, round) = (over, by, false);
        if (round) return null;
        string? asks = null;
        if (plan.Move is { Steps: [_, var last] }) asks = last.Kind switch { StepKind.Doorway => "open the door", StepKind.Vault => "climb over", StepKind.Ladder => "climb", _ => null };
        else if (!plan.Allowed)
        {
            // A lock is in the way: with the second press he kicks it in, and then he can go.
            if (Barred(me.Hex, to) is { } door && _survey.Plan(new DoorOrder(door)) is var kick) (plan, asks) = (kick, "kick the door in");
            else if (plan.Refusal is { } why && !why.Contains("point") && !why.StartsWith("Somebody")) return null;
        }
        if (asks is not null) asks = $"{KeyOf(way)} again: {asks}";
        return new NextStep(to, way, plan, asks, _armed is { } a && a.To == to && a.Way == way);
    }

    /// <summary>How many degrees a hex lies beside the way he looks, or the side of it he is to go to.</summary>
    private static float Astray(Soldier me, Hex from, Hex to, int off) => Bearings.Difference((float)me.Facing + off, Bearings.From(Flat(from), Flat(to)));

    /// <summary>The one step over, through or up something that ends two hexes on, about that way.</summary>
    private (Hex To, OrderPlan Plan)? Across(Soldier me, StepWay way, int off, float within)
    {
        foreach (var to in from q in Enumerable.Range(-2, 5) from r in Enumerable.Range(-2, 5) let h = new Hex(me.Hex.Q + q, me.Hex.R + r)
                           where me.Hex.DistanceTo(h) == 2 let astray = Math.Abs(Astray(me, me.Hex, h, off)) where astray <= within orderby astray select h)
            if (_survey.Plan(StepTo(to, way)) is { Move.Steps: [_, { Kind: not StepKind.Walk }] } plan) return (to, plan);
        return null;
    }

    /// <summary>Back he goes with his eyes where they were; nobody runs that way.</summary>
    private MoveOrder StepTo(Hex to, StepWay way)
        => way == StepWay.Back ? new(to, _survey.Gait == Gait.Run ? Gait.Walk : _survey.Gait, KeepFacing: true) : new(to, _survey.Gait);

    private static string KeyOf(StepWay way) => way switch { StepWay.Left => "A", StepWay.Right => "D", StepWay.Back => "S", _ => "W" };

    private static Hex Beside(Hex from, double bearing)
        => Enumerable.Range(0, 6).Select(from.Neighbour).MinBy(h => Math.Abs(Bearings.Difference((float)bearing, Bearings.From(Flat(from), Flat(h)))));

    private static Vector3 Flat(Hex hex) => hex.Centre is var (x, z) ? new Vector3((float)x, 0, (float)z) : default;

    /// <summary>The locked door between two hexes.</summary>
    private string? Barred(Hex from, Hex to)
    {
        Vector2 a = new((float)from.Centre.X, (float)from.Centre.Z), b = new((float)to.Centre.X, (float)to.Centre.Z);
        return _site.Site.Doors.FirstOrDefault(d => _field.IsLocked(d.Id) && Geometry2D.SegmentIntersectsSegment(a, b, d.A.ToVector(), d.B.ToVector()).VariantType == Variant.Type.Vector2)?.Id;
    }
}

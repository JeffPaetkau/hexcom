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
public sealed record NextStep(Hex To, StepWay Way, OrderPlan Plan, string? Asks, bool Armed)
{
    /// <summary>No step to a hex but the next metre the way he looks.</summary>
    public bool Free { get; init; }
}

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
    private int _pressedFor, _turning;
    private bool _byKey;
    private float _roundTo;
    private ulong _sentAt;
    private readonly Course _course = new(), _beside = new();
    private bool _walking;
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

    // ---- where he looks ----

    /// <summary>The way the player's hand looks, degrees: he walks along that. Null while it is his body that says it.</summary>
    public float? Heading { get; set; }

    /// <summary>His head has gone as far round as it goes and the hand goes on: his body is to come along, to this side.</summary>
    public int Urge { get; set; }

    /// <summary>The lens is held on the one he aims at, and the hand has not taken it away.</summary>
    public bool OnMark { get; set; }

    /// <summary>The one who is up and is ours, also while what he was told is shown.</summary>
    public int? Active => _stage.OwnOf(_stage.Active)?.Id;

    /// <summary>Where he faces when all is done that was ordered.</summary>
    public float? Faces => _referee.Busy || Me is not { } me ? null : (float)me.Facing;

    /// <summary>He goes hex by hex by the keys, and not a whole way he was sent.</summary>
    public bool Stepping { get; private set; }

    public bool TurnsByKey => _byKey && Me is { } me && _cast.Of(me.Id) is { Even: not null };

    /// <summary>His body may come along: he has a point for it, does nothing else, and watches over nothing that a turn would end.</summary>
    public bool MayTurn { get; private set; }

    /// <summary>With the mouse looking, what is meant is in the middle.</summary>
    private Vector2 Middled => _hud.Caught ? _hud.Cursor : _mouse;

    private float Way(Soldier me) => Heading ?? (float)me.Facing;

    /// <summary>What it costs to come round by the next slice, while he is turning; for the card at his feet.</summary>
    public int? Turns => !_referee.Busy && Me is { } me && (_turning != 0 || Urge != 0) && _survey.Plan(new TurnOrder(Slice(me, _turning != 0 ? _turning : Urge))) is { Allowed: true } plan ? plan.Cost : null;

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
        // With his head round a corner it is how far.
        if (Me is { Lean: not null, PeeksAt: null }) { LeansFurther(by); return; }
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
        if (way is StepWay.TurnLeft or StepWay.TurnRight) { PeekKey(way == StepWay.TurnLeft ? Hand.Left : Hand.Right, key); return; }
        var goes = way is not (StepWay.TurnLeft or StepWay.TurnRight);
        if (!key.Pressed)
        {
            if (goes && _down.Remove(way) && _down.Count == 0) _walking = false;
            if (way == (_turning < 0 ? StepWay.TurnLeft : StepWay.TurnRight)) _turning = 0;
            return;
        }
        if (!Keyed || _hud.PageOpen || Offer is not null || key.CtrlPressed || key.AltPressed || _stage.Active is not { } him) return;
        if (goes) _down.Add(way);
        // A second key on the way only bends it; pressed while he comes to a stand it is the next walk.
        if (!goes || !_walking) (_pressed, _pressedFor) = (way, him);
        _turning = way switch { StepWay.TurnLeft => -1, StepWay.TurnRight => 1, _ => 0 };
    }

    /// <summary>Once a frame: what was pressed is ordered as soon as he can be told.</summary>
    private void Walk()
    {
        if (!Keyed || _hud.PageOpen || Offer is not null) (_pressed, _walking, _against, _wheel, _turning) = (null, false, false, 0, 0);
        if (!Keyed || _hud.PageOpen) _down.Clear();
        Stroll();
        Peeks();
        Round();
        _survey.Underway = _walking || Strolling && !_referee.Drained;
        if (Open && !Strolling && !_referee.Busy && Me is { } me && (WalkLeft?.Invoke(me.Id) ?? 0) < Ahead)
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
                else if (way is StepWay.TurnLeft or StepWay.TurnRight) Take(way);
                else SetOff(way);
            }
            // The next slice is ordered before he has come to the end of the last, for he is to go round without a halt.
            else if ((_turning != 0 || Urge != 0) && Mode == Mode.Move && _cast.Of(me.Id) is { } turner && Math.Abs(Bearings.Difference(turner.Bearing, (float)me.Facing)) < 9f)
            {
                if (_turning != 0) Turn(me, _turning, true);
                else if (MayTurn) Turn(me, Urge, false);
            }
        }
        var next = Keyed && Open && !_referee.Busy && Mode == Mode.Move && Me is not null ? _armed is { } a && Meant(a.Way) is { } wanted && wanted.To == a.To ? wanted : Before(Me!) : null;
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
            Turn(me, way == StepWay.TurnLeft ? -1 : 1, true);
            return;
        }
        if (Meant(way) is not { } step)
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
        if (!Going(step)) return;
    }

    private static string Lacking(OrderPlan plan) => plan.Far is { Short: var few } ? Survey.Short(few) : plan.Refusal!;

    private void Arm(NextStep step)
    {
        _armed = (step.To, step.Way, Time.GetTicksMsec());
        Sound.Instance?.Play(Cue.Tick);
        Version++;
    }

    /// <summary>One slice further round. What he cannot pay for ends it.</summary>
    private void Turn(Soldier me, int by, bool key)
    {
        var to = Slice(me, by);
        (_byKey, _roundTo, _sentAt) = (key, (float)to, Time.GetTicksMsec());
        // Turned a little out of the slices by somebody he looked at, he goes to the next of them and pays for no more than that.
        if (!Give(new TurnOrder(to))) { _turning = 0; return; }
        _course.Forget();
        if (_cast.Of(me.Id) is { } him) him.Even ??= new EvenTurn();
    }

    private static double Slice(Soldier me, int by) => Mathf.PosMod(Math.Round(me.Facing / EvenTurn.Slice) * EvenTurn.Slice + by * EvenTurn.Slice, 360);

    /// <summary>Whether he is on his way round still; when he has come to rest he turns as everybody does.</summary>
    private void Round()
    {
        if (Open && !_referee.Busy) MayTurn = Me is { Ap: > 0, Watches: null } who && Mode == Mode.Move && !_walking && _pressed is null && who.PeeksAt is null;
        else if (_walking || Active is null) MayTurn = false;
        if (Me is not { } me || _cast.Of(me.Id) is not { Even: not null } him) return;
        him.TurnsOn = (_turning != 0 || Urge != 0) && me.Ap > 0;
        // Until the rules have answered he still faces where he did, and would seem to have arrived: so it goes by where he was sent. Something may have kept him from it.
        if (_turning == 0 && Urge == 0 && _pressed is null && (Math.Abs(Bearings.Difference(him.Bearing, _roundTo)) < 0.05f || Time.GetTicksMsec() - _sentAt > 1500)) him.Even = null;
    }

    private bool Going(NextStep step)
    {
        var from = Me!;
        if (OpensTo(step) is { } door) return Enters(from, door);
        var (heading, at) = (Way(from) + Aside(step.Way), Level(from.Hex));
        if (!Give(step.Plan.Order)) return false;
        Stepping = true;
        // Whoever goes aside sets out ahead on a new line, and the other way about.
        LineOf(step.Way == StepWay.Ahead ? StepWay.Left : StepWay.Ahead).Forget();
        LineOf(step.Way).Went(heading, Level(step.To) - at);
        return true;
    }

    private Course LineOf(StepWay way) => way == StepWay.Ahead ? _course : _beside;

    private void Pause(string why)
    {
        if (_walking || _onward) _paused = true;
        Stop(why);
    }

    private void Stop(string why)
    {
        if (_walking || _onward || _enters is not null) StoppedBy = why;
        _walking = _against = _onward = false;
        _enters = null;
        _turning = 0;
        _pressed = null;
    }

    /// <summary>Whether <see cref="Heed"/> will let him stand still for it when it is shown. Until then nothing more is to be ordered.</summary>
    public bool WouldStop(ContactChanged c)
        => InSight(c) && !_stoppedFor.Contains((c.Subject, false))
            || c.Contact.Mind.Noticed > _knew.GetValueOrDefault(c.Subject, Rung.Unaware) && !_stoppedFor.Contains((c.Subject, true));

    private static bool InSight(ContactChanged c) => Cast.Drawn(c.Contact) && !(c.WasInView && c.Before >= Rung.Alerted);

    /// <summary>Something was shown to happen: is it a reason to stand still? Each man only once in a turn, or he who comes and goes behind a row of crates would stop every step.</summary>
    public void Heed(BattleEvent e)
    {
        switch (e)
        {
            case TurnBegan or TurnEnded:
                _stoppedFor.Clear();
                (_pressed, _walking, _armed, _turning, _against, LongRun, _asksNext, _enters) = (null, false, null, 0, false, null, null, null);
                _course.Forget();
                foreach (var own in _stage.Own) if (_cast.Of(own.Id) is { } man) (man.Even, man.TurnsOn) = (null, false);
                break;
            case ContactChanged c when _stage.IsOurs(c.Observer):
                if (InSight(c) && _stoppedFor.Add((c.Subject, false))) Pause("somebody in sight");
                var noticed = c.Contact.Mind.Noticed ?? Rung.Unaware;
                if (noticed > _knew.GetValueOrDefault(c.Subject, Rung.Unaware) && _stoppedFor.Add((c.Subject, true))) Pause("somebody noticed");
                _knew[c.Subject] = noticed;
                break;
            case ShotFired s when !_stage.IsOurs(s.Shooter):
            case ShotGlimpsed:
            case GrenadeThrown g when !_stage.IsOurs(g.Soldier):
            case GrenadeBurst:
            case Hurt h when _stage.IsOurs(h.Soldier):
            case AlarmRaised:
                Pause("shots");
                break;
        }
    }

    // ---- which hex that is ----

    /// <summary>He goes on facing his way as long as the hex lies no further beside it than this, degrees: else he would turn his body to and fro on every step.</summary>
    private const float Keeps = 50f;

    private static int Aside(StepWay way) => way switch { StepWay.Left => -90, StepWay.Right => 90, StepWay.Back => 180, _ => 0 };

    private static Vector2 Level(Hex hex) => new((float)hex.Centre.X, (float)hex.Centre.Z);

    private bool Free(Soldier me, Hex to, StepWay way) => _survey.Plan(StepTo(me, to, way)) is { Allowed: true, Move.Steps: [_, { Kind: StepKind.Walk }] };

    private NextStep? Of(StepWay way)
    {
        var me = Me!;
        var off = Aside(way);
        var to = Beside(me.Hex, Way(me) + off);
        var plan = _survey.Plan(StepTo(me, to, way));
        // The free one that keeps him to the line he goes along; whatever is to be climbed or opened on it is what he means before a way beside it.
        if (plan is { Allowed: true, Move.Steps: [_, { Kind: StepKind.Walk }] })
        {
            var free = Enumerable.Range(0, 6).Select(me.Hex.Neighbour).Where(h => Math.Abs(Astray(me, me.Hex, h, off)) <= Keeps && Free(me, h, way)).Select(h => (h, Level(h)));
            if (LineOf(way).Next(Way(me) + off, Level(me.Hex), free) is { } best && best != to) (to, plan) = (best, _survey.Plan(StepTo(me, best, way)));
        }
        // One step and not a way round to the same place.
        var round = plan is { Allowed: true, Move.Steps.Count: > 2 };
        // Over a wall or through a door it is often two hexes, between the six directions: that is meant when it is what he looks at, or when there is nothing else.
        if (way != StepWay.Back && (round || !plan.Allowed || Math.Abs(Astray(me, me.Hex, to, off)) > 15) && Across(me, way, off, round || !plan.Allowed ? 45 : 15) is var (over, by)) (to, plan, round) = (over, by, false);
        if (round) return null;
        string? asks = null;
        if (plan.Move is { Steps: [_, var last] }) asks = last.Kind switch { StepKind.Doorway => StandsOpen(me.Hex, to) ? null : "open the door", StepKind.Vault => "climb over", StepKind.Ladder => "climb", _ => null };
        else if (!plan.Allowed)
        {
            // A lock is in the way: with the second press he kicks it in, and then he can go.
            if (Barred(me.Hex, to) is { } door && _survey.Plan(new DoorOrder(door)) is var kick) (plan, asks) = (kick, "kick the door in");
            else if (plan.Refusal is { } why && !why.Contains("point") && !why.StartsWith("Somebody")) return null;
        }
        // With the key held he would be over it before anybody had read it: he stops there once, and then it is meant.
        if (plan is { Allowed: true, TiresBy: > 0 and var less }) asks = $"{(asks is null ? "" : asks + ", ")}long run, {less} AP fewer next turn";
        if (asks is not null) asks = $"{KeyOf(way)} again: {asks}";
        return new NextStep(to, way, plan, asks, _armed is { } a && a.To == to && a.Way == way);
    }

    /// <summary>How many degrees a hex lies beside the way he looks, or the side of it he is to go to.</summary>
    private float Astray(Soldier me, Hex from, Hex to, int off) => Bearings.Difference(Way(me) + off, Bearings.From(Flat(from), Flat(to)));

    /// <summary>The one step over, through or up something that ends two hexes on, about that way.</summary>
    private (Hex To, OrderPlan Plan)? Across(Soldier me, StepWay way, int off, float within)
    {
        foreach (var to in from q in Enumerable.Range(-2, 5) from r in Enumerable.Range(-2, 5) let h = new Hex(me.Hex.Q + q, me.Hex.R + r)
                           where me.Hex.DistanceTo(h) == 2 let astray = Math.Abs(Astray(me, me.Hex, h, off)) where astray <= within orderby astray select h)
            if (_survey.Plan(StepTo(me, to, way)) is { Move.Steps: [_, { Kind: not StepKind.Walk }] } plan) return (to, plan);
        return null;
    }

    /// <summary>Back and aside he goes with his eyes where they were, and nobody runs that way; ahead too, unless the hex lies so far beside it that he has to turn.</summary>
    private MoveOrder StepTo(Soldier me, Hex to, StepWay way)
    {
        if (way == StepWay.Ahead) return new(to, _survey.Gait, KeepFacing: me.Hex.DistanceTo(to) == 1 && Math.Abs(Astray(me, me.Hex, to, 0)) <= Keeps && Math.Abs(Bearings.Difference(Way(me), (float)me.Facing)) <= 30f);
        return new(to, _survey.Gait == Gait.Run ? Gait.Walk : _survey.Gait, KeepFacing: true);
    }

    private static string KeyOf(StepWay way) => way switch { StepWay.Left => "A", StepWay.Right => "D", StepWay.Back => "S", _ => "W" };

    private static Hex Beside(Hex from, double bearing)
        => Enumerable.Range(0, 6).Select(from.Neighbour).MinBy(h => Math.Abs(Bearings.Difference((float)bearing, Bearings.From(Flat(from), Flat(h)))));

    private static Vector3 Flat(Hex hex) => hex.Centre is var (x, z) ? new Vector3((float)x, 0, (float)z) : default;

    /// <summary>The locked door between two hexes.</summary>
    private string? Barred(Hex from, Hex to) => DoorsBetween(from, to).FirstOrDefault(d => _field.IsLocked(d.Id))?.Id;

    private IEnumerable<Rules.Sites.Door> DoorsBetween(Hex from, Hex to)
    {
        Vector2 a = new((float)from.Centre.X, (float)from.Centre.Z), b = new((float)to.Centre.X, (float)to.Centre.Z);
        return _site.Site.Doors.Where(d => Geometry2D.SegmentIntersectsSegment(a, b, d.A.ToVector(), d.B.ToVector()).VariantType == Variant.Type.Vector2);
    }
}

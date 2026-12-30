using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Hexcom.Game.Fx;
using Hexcom.Rules;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;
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
    private const float Piece = 0.125f, Lead = 0.225f, RunsLead = 0.6f;

    /// <summary>Less than this is not worth an order. The longest frame he comes through without faltering is what is left of the lead then: 70 ms at a walk.</summary>
    private const float Least = 0.08f;

    /// <summary>Up against something with the key down: tried again so often, milliseconds, for he may be turned past it meanwhile.</summary>
    private const ulong Again = 120;

    private readonly HashSet<StepWay> _down = new();
    private bool _against, _far;
    private int _from;
    private ulong _triedAt;
    private OrderPlan? _judged;
    private int? _owes;
    private bool _onward;

    /// <summary>
    /// It was the game that stopped him, for something the player has to know, and not the player. It stops him just as a guard notices him and brings his weapon
    /// up: told that he had halted, the rules let every such shot land at him standing in the open. So they are told nothing, no time goes by, and with the key
    /// pressed again it is the same walk still. Any other order ends it by itself.
    /// </summary>
    private bool _paused;
    private StepWay? _asksNext;
    private ulong _longRunAt;

    /// <summary>Metres the picture has still to show of his walk, and whether nothing but that and what is known already waits to be shown.</summary>
    public Func<int, float>? StrollLeft { get; init; }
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

    /// <summary>The door he has just opened with the key, to go in at as long as it is held.</summary>
    private (int Who, string Door, int From)? _enters;

    /// <summary>The shut door a step would take him through, if he can open it from where he is.</summary>
    private string? OpensTo(NextStep step)
        => step.Plan is { Door.DoorId: var door, Move.Steps: [.., { Kind: StepKind.Doorway }] } && !_field.IsOpen(door) && _survey.Plan(new DoorOrder(door)).Allowed ? door : null;

    /// <summary>
    /// The same door for the same key, and then on by hand: sent to the hex behind it he was walked to its middle, wherever he had looked, and stood there with
    /// the key still down.
    /// </summary>
    private bool Enters(Soldier me, string door)
    {
        var had = me.Ap;
        if (!Give(new DoorOrder(door))) return false;
        _enters = (me.Id, door, had);
        return true;
    }

    /// <summary>The door is open and nothing has come of it that he should stand still for: on, if the key is still down.</summary>
    private void GoesIn()
    {
        if (_enters is not { } to) return;
        if (Keys is not { } off) { _enters = null; return; }
        if (!Open || _referee.Busy || Offer is not null) return;
        _enters = null;
        if (Me is not { } me || me.Id != to.Who || Mode != Mode.Move || !_field.IsOpen(to.Door)) return;
        _edges.Forget();
        _from = to.From;
        Goes(me, off, false, true);
    }

    private readonly Edges _edges = new();

    /// <summary>How far the nearest wall is from his feet when he stands at a place; what he could climb over is none, nor a door.</summary>
    public Func<Vector3, float>? ToWall { get; init; }

    /// <summary>The same piece, led past an edge he would touch. The price is that of the metres he walks, wherever they take him.</summary>
    private StrideOrder Past(Soldier me, StrideOrder piece)
    {
        if (ToWall is not { } wall) return piece;
        var at = _field.Stand(me.Where);
        return piece with { Bearing = _edges.Lead(at.X, at.Z, piece.Bearing, piece.Metres, (x, z) => wall(new Vector3((float)x, (float)at.Y, (float)z))) };
    }

    /// <summary>The window has lost the keys. Let go of in another one, a key is never told to have come up, and he would walk until his points were gone.</summary>
    public void LetGo()
    {
        _down.Clear();
        (_pressed, _walking, _against, _turning) = (null, false, false, 0);
        (_out, _asked) = (null, null);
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
        if (way == StepWay.Ahead && Next is { Asks: not null, Free: false })
        {
            Take(way);
            return;
        }
        _far = LongRun is not null && Time.GetTicksMsec() - _longRunAt > SecondPress;
        if (!Goes(me, Keys ?? Aside(way), true)) Blocked(way, _survey.Plan(Piecewise(me, Keys ?? Aside(way))));
    }

    /// <summary>What lies before him while he stands: a metre of walking and its price, or what would be asked of him there.</summary>
    private NextStep Before(Soldier me)
    {
        // The hand is never quite still, and not every tenth of a degree is worth another plan and another card.
        var order = Piecewise(me, 0, 1f);
        var about = Math.Round(order.Bearing / 3) * 3 % 360;
        var plan = _survey.Plan(order with { Bearing = about, Facing = about });
        if (HeadOn(plan, about) && Meant(StepWay.Ahead) is { Asks: not null } step) return step;
        var less = Pace == Gait.Run ? LongRun : null;
        return new NextStep(plan.Move?.Steps[^1].Hex ?? me.Hex, StepWay.Ahead, plan, less is not null ? $"W again: long run, {less} AP fewer next turn" : null, less is not null) { Free = true };
    }

    /// <summary>
    /// He comes up against something rather than along it. Past a wall at his side he slides; but whoever goes at a low wall or a door means that, though he
    /// does not meet it quite square.
    /// </summary>
    private static bool HeadOn(OrderPlan plan, double bearing)
    {
        if (!plan.Allowed) return plan.Refusal is "The door is shut" or "There is something to climb over" or "Something is in the way";
        if (plan.Move is not { Steps: [.., var last, var end] } move) return false;
        if (move.Stops is "The door is shut" or "There is something to climb over" or "Something is in the way") return true;
        var by = end.Spot.ToVector() - last.Spot.ToVector();
        return Flat(by) > 0.005f && Math.Abs(Bearings.Difference((float)bearing, Bearings.From(last.Spot.ToVector(), end.Spot.ToVector()))) > 40;
    }

    private static float Flat(Vector3 v) => new Vector2(v.X, v.Z).Length();

    /// <summary>How far off the way he looks a door or a low wall may lie and still be what he means, degrees; and how far he goes up to it first, metres.</summary>
    private const float Aims = 45f, Nears = 1.1f;

    /// <summary>
    /// What he would open, climb or go over that way. Walked by hand he stands anywhere in his hex, and so it goes by where it lies from his own feet; the hexes
    /// beside his may lie quite another way.
    /// </summary>
    private NextStep? Meant(StepWay way)
    {
        var me = Me!;
        var (feet, to) = (_footing.At(me), Way(me) + Aside(way));
        float Off(Hex h) => Math.Abs(Bearings.Difference(to, Bearings.From(feet, PlaceOf(h))));
        var gait = way != StepWay.Ahead && _survey.Gait == Gait.Run ? Gait.Walk : _survey.Gait;
        foreach (var h in from q in Enumerable.Range(-2, 5) from r in Enumerable.Range(-2, 5) let h = new Hex(me.Hex.Q + q, me.Hex.R + r)
                          where h != me.Hex && me.Hex.DistanceTo(h) <= 2 && Off(h) <= Aims orderby Off(h) select h)
        {
            if (_survey.Plan(new MoveOrder(h, gait)) is not { Allowed: true, Move.Steps: [.., var before, var last] } plan || last.Kind == StepKind.Walk) continue;
            if (plan.Move.Steps.Count > 4 || Flat(before.Spot.ToVector() - feet) > Nears || plan.Move.Steps.Take(plan.Move.Steps.Count - 1).Any(s => s.Kind != StepKind.Walk)) continue;
            // The rules call it a doorway also when it stands open: then he only has to go in, and touching its frame he was stopped and asked to open it.
            if (last.Kind == StepKind.Doorway && StandsOpen(before.Hex, last.Hex)) continue;
            var asks = last.Kind switch { StepKind.Doorway => "open the door", StepKind.Vault => "climb over", _ => "climb" };
            if (plan.TiresBy > 0) asks += $", long run, {plan.TiresBy} AP fewer next turn";
            return new NextStep(h, way, plan, $"{KeyOf(way)} again: {asks}", _armed is { } a && a.To == h && a.Way == way);
        }
        // A lock, or too few points for it: that is known hex by hex.
        return Of(way) is { } step && (step.Asks is not null || !step.Plan.Allowed) ? step : null;
    }

    /// <summary>The door between two hexes is there, and open.</summary>
    private bool StandsOpen(Hex from, Hex to) => DoorsBetween(from, to).Any(d => _field.IsOpen(d.Id)) && DoorsBetween(from, to).All(d => _field.IsOpen(d.Id));

    private StepWay Pushed => _down.Contains(StepWay.Ahead) || _down.Count == 0 ? StepWay.Ahead : _down.First();

    /// <summary>The first piece of a walk, if there is one.</summary>
    /// <param name="on">It is the walk he was on already.</param>
    private bool Goes(Soldier me, float off, bool pressed, bool on = false)
    {
        if (!on)
        {
            _edges.Forget();
            _squeezes = false;
        }
        var order = Past(me, Piecewise(me, off));
        if (_survey.Plan(order) is not { Allowed: true }) return false;
        if (pressed) Sound.Instance?.Play(Cue.Tick);
        (_from, _against, StoppedBy, Strolling, Stepping) = (on ? _from : me.Ap, false, "", true, true);
        _walking = Keys is not null;
        _paused = false;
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
        if (HeadOn(plan, 0) && Meant(way) is { Asks: not null })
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
            GoesIn();
            if (Strolling) return;
            // A question to the player came in between, and in the rules no time has gone by. With the key still down he goes on, and what a guard has begun meanwhile
            // lands where he is by then; halted he would have to take it standing. Else they are told it is over, or they take the next walk for the same one.
            if (_owes is { } whose && Open && !_referee.Busy && Offer is null)
            {
                _owes = null;
                if (Me?.Id == whose && !_paused)
                {
                    if (_onward && Mode == Mode.Move && Keys is { } onto && Goes(Me!, onto, false, true)) return;
                    Shut();
                    _referee.Submit(new HaltOrder());
                    return;
                }
            }
            if (_asksNext is { } way && Open && !_referee.Busy)
            {
                _asksNext = null;
                if (Meant(way) is { Asks: not null } step) Arm(step);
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
            Waits(_stage.Active);
            return;
        }
        if (!_referee.Drained) return;
        if (_referee.Battle.Phase != Phase.Order || _referee.Battle.Active?.Id != id)
        {
            Waits(id);
            return;
        }

        var last = _referee.Strode;
        if (_walking && last is { Allowed: false }) Ended(last);
        else if (_walking && last?.Order is StrideOrder went && last != _judged)
        {
            _judged = last;
            if (HeadOn(last, went.Bearing) && Time.GetTicksMsec() - _triedAt > Again)
            {
                _triedAt = Time.GetTicksMsec();
                if (Meant(Pushed) is { Asks: not null }) (_asksNext, StoppedBy, _walking) = (Pushed, last.Move?.Stops ?? "Something is in the way", false);
            }
        }
        if (_walking && Keys is { } off && MayGoOn?.Invoke(id) != false)
        {
            var left = StrollLeft?.Invoke(id) ?? 0;
            // By the pace of this piece: told to run he still walks aside.
            var next = Piecewise(_referee.Battle.Active, off);
            // How he gets by a friend takes the rules longer to find than any other piece: ordered as late as those he stood there until it came.
            var wants = (next.Gait == Gait.Run || _squeezes ? RunsLead : Lead) - left;
            if (wants < Least) return;
            // All that is wanting at once: a piece of one length for each time round was too slow as soon as the frames took long.
            next = Past(_referee.Battle.Active, next with { Metres = Math.Min(wants, 0.25f) });
            Foresees(_referee.Battle.Active, next);
            if (Open) Shut();
            _referee.Stride(next, _far);
            return;
        }
        // Something waits to be seen: whether it stops him is said when it is.
        if (_walking && Keys is not null) return;
        _walking = false;
        Strolling = false;
        _survey.Underway = false;
        if (Open) Shut();
        if (_paused) _referee.Rest();
        else _referee.Submit(new HaltOrder());
    }

    /// <summary>Somebody is asked something: the walk is left as it is until that is answered.</summary>
    private void Waits(int? whose) => (_onward, Strolling, _walking, _owes) = (Keys is not null && !_paused, false, false, whose);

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
            _asksNext = Pushed;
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

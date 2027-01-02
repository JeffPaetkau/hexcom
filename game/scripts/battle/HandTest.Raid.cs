using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Hexcom.Game.Interface;
using Hexcom.Rules;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Minds;
using Side = Hexcom.Rules.Side;
using Soldier = Hexcom.Rules.Battles.Soldier;

namespace Hexcom.Game.Play;

// Our turn with a hand on the mouse, and then a whole raid with it: what to do is decided by the bot that plays the squad elsewhere, and how it is done is what a player does.
public sealed partial class HandTest
{
    private Soldier Me => _referee.View.Active!;

    private static Key PortraitOf(int place) => Key.F1 + place;

    private bool Drawn => DisplayServer.GetName() != "headless";

    /// <summary>Choosing, the price of a move, a move, one door, overwatch and the end of the turn.</summary>
    private async Task OurTurn()
    {
        var (me, log) = (Me, _referee.View.LogLength);
        // From whoever has the orders: a moment that was jumped to begins with any of them.
        var ours = _stage.Own.Where(o => o.InPlay).OrderBy(o => o.Id < me.Id).ThenBy(o => o.Id).ToList();

        // Nobody is taken out of turn and nothing is spent by it.
        foreach (var o in ours.Skip(1))
        {
            await Press(Key.Tab);
            await Told();
            Check("Tab goes to the next of ours and costs nothing", Me.Id == o.Id && _intent.Chosen == o.Id && _referee.View.LogLength == log && Me.Ap == o.Ap, $"{Me.Name}, wanted {o.Name}, {_referee.View.LogLength - log} events");
        }
        await Press(Key.Tab);
        await Told();
        Check("and from the last to the first", Me.Id == ours[0].Id, Me.Name);
        for (var i = ours.Count - 1; i >= 0; i--)
        {
            await Press(PortraitOf(_stage.Own.OrderBy(o => o.Id).ToList().FindIndex(o => o.Id == ours[i].Id)));
            await Told();
            Check($"F{i + 1} takes him", Me.Id == ours[i].Id, $"{Me.Name}, wanted {ours[i].Name}");
        }
        if (ours.Skip(1).FirstOrDefault(o => OnTheScreen(_cast.Of(o.Id)!.Chest)) is { } other)
        {
            await Click(_camera.Lens.UnprojectPosition(_cast.Of(other.Id)!.Chest));
            await Told();
            Check("a click on one of ours takes him", Me.Id == other.Id, $"{Me.Name}, wanted {other.Name}, {_hud.UnderCursor}");
            await Picture();
        }
        Check("the screen has our turn, all of ours and who is chosen", _hud.State is { Turn: HudSide.Ours } s && s.Team.Count == ours.Count && s.Chosen == $"{Me.Id}", $"{_hud.State.Turn} {_hud.State.Team.Count} {_hud.State.Chosen}");

        // A move for two of them, one after the other and back.
        foreach (var go in new[] { 0, 1, 0 })
        {
            await Press(PortraitOf(go));
            await Told();
            me = Me;
            if (Somewhere(me) is not { } there) continue;
            await Point(there);
            var plan = _referee.View.Plan(new MoveOrder(there, _intent.Pace));
            Check("where he points it says what it costs and what is left", _hud.State.Hover is { } card && card.Cost == plan.Cost && card.Left == plan.ApAfter, $"{_hud.State.Hover?.Cost} {_hud.State.Hover?.Left}, wanted {plan.Cost} {plan.ApAfter}");
            await Picture();
            var (ap, others) = (me.Ap, _referee.View.Own.Where(o => o != me).Sum(o => o.Ap));
            await Right(_at);
            await Told();
            Check("a right click sends him there", me.Hex == there, $"{me.Hex}, wanted {there}");
            Check("and only he pays for it", me.Ap == ap - plan.Cost && others == _referee.View.Own.Where(o => o != me).Sum(o => o.Ap), $"{me.Ap} of {ap} for {plan.Cost}");
        }

        await EndTurn();
        await Meanwhile();
    }

    /// <summary>Orders are wanted already though somebody is still walking.</summary>
    private bool _early;

    /// <summary>While one walks another is chosen and sent off, and both come to where they were sent.</summary>
    private async Task Meanwhile()
    {
        var two = _stage.Own.Where(o => o is { InPlay: true, Ap: >= 60 }).OrderBy(o => o.Id).Take(2).ToList();
        if (two.Count < 2) return;
        // Without a screen nobody walks: this once he does.
        var instant = _playback.Instant;
        _playback.Instant = false;
        try
        {
            async Task<Hex?> Send(OwnState who)
            {
                if (Me.Id != who.Id) await Press(PortraitOf(_stage.Own.OrderBy(o => o.Id).ToList().FindIndex(o => o.Id == who.Id)));
                for (var i = 0; i < 60 && !(_intent.Open && Me.Id == who.Id); i++) await Frames(1);
                // The camera goes to him first, and a hand points when it stands.
                await Still();
                if (!_intent.Open || Me.Id != who.Id || Somewhere(Me) is not { } there) return null;
                await Point(there);
                await Right(_at);
                for (var i = 0; i < 60 && !_intent.Open; i++) await Frames(1);
                return there;
            }
            bool On(OwnState who, Hex? at) => at is { } hex && Flat(_cast.Of(who.Id)!.Feet - _intent.PlaceOf(hex)) < 0.8f;
            var sent = await Send(two[0]);
            if (sent is not { } first) return;
            if (!_intent.Open && _playback.WaitsFor is { } news) { GD.Print($"hand: while he walks there is something to be seen first: {news}"); return; }
            _early = true;
            Check("while he walks the next order is asked for, and what he has left is said", _intent.Open && !On(two[0], first) && _hud.State.Team.First(t => t.Id == $"{two[0].Id}").Ap == Me.Ap, $"open {_intent.Open}, there {On(two[0], first)}, {_hud.State.Team.First(t => t.Id == $"{two[0].Id}").Ap} {Me.Ap}");
            var second = await Send(two[1]);
            Check("another is chosen and sent off meanwhile", second is not null && Me.Id == two[1].Id && !On(two[1], second), $"{second}, {Me.Name}");
            await Picture();
            _early = false;
            await Told();
            Check("and both come to where they were sent", On(two[0], first) && On(two[1], second), $"{first} {second}: he is at {_cast.Of(two[0].Id)!.Feet} for {_intent.PlaceOf(first)}, the other at {_cast.Of(two[1].Id)!.Feet} for {(second is { } b ? _intent.PlaceOf(b) : default)}; idle {_playback.Idle}");
        }
        finally { (_early, _playback.Instant) = (false, instant); }
    }

    private bool OnTheScreen(Vector3 at) => !_camera.Lens.IsPositionBehind(at) && new Rect2(_hud.Screen * 0.1f, _hud.Screen * 0.75f).HasPoint(_camera.Lens.UnprojectPosition(at)) && !_hud.Covers(_camera.Lens.UnprojectPosition(at));

    private Hex? Somewhere(Soldier me) => _referee.View.Reach(me, _intent.Pace).All.Where(r => r.Cost is > 15 and < 45 && Clear(r.Hex) && OnTheScreen(_intent.PlaceOf(r.Hex))).OrderBy(r => r.Hex.Q).Select(r => (Hex?)r.Hex).FirstOrDefault();

    /// <summary>End turn by its key, once more if it is asked; and their turn until ours comes again, with the time it took.</summary>
    private async Task EndTurn()
    {
        if (_intent.Mode != Mode.Move) await Press(Key.Escape);
        await Really(Drawn ? 350ul : 320);
        var (round, log) = (_referee.Battle.Round, _referee.Battle.Log.Count);
        bool Ended() => _referee.Battle.Log.Skip(log).OfType<SideTurnEnded>().Any(t => t.Side == Side.Player) || _referee.Busy || !_intent.Open;
        await Press(Key.Backspace);
        await Frames(4);
        var twice = !Ended();
        if (twice) { await Picture(); await Press(Key.Backspace); await Frames(4); }
        Check(twice ? "End turn asks once more while somebody can still act, and then ends it" : "End turn ends it", Ended(), $"{_hud.State.Phase} {_hud.State.CanAct}");
        if (Drawn) { await Really(300); Check("the screen says it is their turn", _hud.State.Turn == HudSide.Theirs || _referee.Battle.Phase == Phase.Over || _stage.Turn == Side.Player, $"{_hud.State.Turn}"); await Picture(); }
        _mayEnd = true;
        await Ours();
        if (_referee.Battle.Phase == Phase.Over) return;
        Check("then it is the next round and all of ours have their points", _referee.Battle.Round == round + 1 && _referee.View.Own.Where(o => o.InPlay).All(o => o.Ap >= 70 || o.Coughs) && _hud.State.Turn == HudSide.Ours, $"round {_referee.Battle.Round} after {round}, {_hud.State.Turn}, {string.Join(" ", _referee.View.Own.Where(o => o.InPlay).Select(o => $"{o.Name} {o.Ap}{(o.Coughs ? " coughs" : "")}"))}");
        // What the squad was told of their turn: if that is nothing at all, it has to be over at once.
        var told = _referee.View.EventsFrom(log).Count(e => e is not (SideTurnBegan or SideTurnEnded or RoundBegan or TurnEnded or ArcDropped or ArcHeld) && !(e is ContactChanged));
        var took = _playback.TheirsTook;
        if (Drawn) GD.Print($"hand: their turn in round {round}: {took:0.00} s, {told} things told");
        if (told == 0) { _idle.Add(took); if (Drawn && took > 2) Check("a turn of theirs in which nobody sees or hears anything is soon over", false, $"{took:0.0} s"); }
        else _busy.Add(took);
    }

    private readonly List<double> _idle = new(), _busy = new();

    /// <summary>The camera to a place and the pointer on it.</summary>
    private async Task Point(Hex hex)
    {
        var at = _intent.PlaceOf(hex);
        if (!OnTheScreen(at) || !Clear(hex))
        {
            _camera.GlideTo(new Vector2(at.X, at.Z));
            await Still();
        }
        await Move(_camera.Lens.UnprojectPosition(at));
        await Frames(4);
    }

    private async Task Still() { await Frames(2); if (!Drawn) _camera.Settle(); for (var began = Time.GetTicksMsec(); (_camera.Gliding || _camera.Bowing) && Time.GetTicksMsec() - began < 3000;) await Frames(1); }

    private int _byHand;
    private readonly Dictionary<string, int> _straight = new();

    /// <summary>To the end of the raid, whatever that is. An order the hand cannot give, or not there, is given straight, and it is told how many that were.</summary>
    private async Task WholeRaid()
    {
        var bot = new SquadBot(_referee.Battle.Seed, Approach.Outpost.FirstOrDefault(a => a.Name == Way?.Invoke()));
        // Nobody watches, and the frames may go by as fast as they come.
        if (!Drawn) Engine.MaxFps = 0;
        var (through, round, given) = (new HashSet<int>(), 0, 0);
        _mayEnd = true;
        while (_referee.Battle.Phase != Phase.Over && _referee.Battle.Round < 45)
        {
            await Ours();
            if (_referee.Battle.Phase == Phase.Over) break;
            if (round != _referee.Battle.Round) { (round, given) = (_referee.Battle.Round, 0); through.Clear(); if (round % 4 == 0) await Picture(); }
            if (_referee.View.Own.Where(o => o.InPlay && !through.Contains(o.Id)).OrderBy(o => o.Id).FirstOrDefault() is not { } next) { await EndTurn(); continue; }
            if (Me.Id != next.Id)
            {
                await Press(PortraitOf(_stage.Own.OrderBy(o => o.Id).ToList().FindIndex(o => o.Id == next.Id)));
                await Told();
                for (var i = 0; i < 4 && Me.Id != next.Id; i++) { await Press(Key.Tab); await Told(); }
                if (Me.Id != next.Id) { Check($"{next.Name} takes the orders", false, $"{Me.Name}"); through.Add(next.Id); continue; }
            }
            var me = Me;
            var order = ++given > 60 ? new EndTurnOrder() : bot.Decide(_referee.View, me);
            if (order is EndTurnOrder or PassOrder || !_referee.View.Plan(order).Allowed) { through.Add(me.Id); continue; }
            var log = _referee.Battle.Log.Count;
            var done = await ByHand(me, order);
            if (done) await Told();
            else
            {
                var kind = order.GetType().Name;
                _straight[kind] = _straight.GetValueOrDefault(kind) + 1;
                if (_intent.Mode != Mode.Move) await Press(Key.Escape);
                if (!_intent.Open || !_intent.Give(order)) through.Add(me.Id);
                await Told();
            }
            if (done) _byHand++;
            if (order is OverwatchOrder or ArmAmbushOrder)
            {
                through.Add(me.Id);
                await Frames(90);
                if (_stage.OwnOf(me.Id) is { InPlay: true, Held: { } arc } && _cast.Of(me.Id) is { Down: false, Figure.Turned: { } turned })
                    _faced.Add((me.Name, Math.Abs(Bearings.Difference(turned, (float)arc.Bearing)), _referee.Battle.Round));
            }
            if (_referee.Battle.Log.Count == log) through.Add(me.Id);
        }
        var straight = _straight.Where(s => s.Key != nameof(TurnOrder)).Sum(s => s.Value);
        Check("the raid was played to its end", _referee.Battle.Phase == Phase.Over, $"round {_referee.Battle.Round}");
        Check("and nearly all of it by the hand", _byHand > 4 * straight, $"{_byHand} by hand, {straight} straight");
        Check("without a fault", _referee.Faults == 0, _referee.Report());
        var away = _faced.Where(w => w.Off > 40).ToList();
        Check($"all {_faced.Count} who were told to watch a way faced it", away.Count == 0, string.Join(", ", away.Select(w => $"{w.Name} {w.Off:0} degrees off in round {w.Round}")));
        await Frames(120);
        await Picture();
        GD.Print($"hand: {_referee.Battle.Mission.Verdict} in round {_referee.Battle.Round}; {_byHand} orders by hand, straight {string.Join(", ", _straight.Select(s => $"{s.Value} {s.Key}"))}");
        string Of(List<double> t) => t.Count == 0 ? "none" : $"{t.Count}, {t.Average():0.0} s, the longest {t.Max():0.0}";
        GD.Print($"hand: their turns with nothing to see: {Of(_idle)}; with something: {Of(_busy)}");
    }

    private readonly List<(string Name, float Off, int Round)> _faced = new();

    /// <summary>Give an order as a player would. False when it did not come to that order, and then none was given.</summary>
    private async Task<bool> ByHand(Soldier me, Order order)
    {
        var heard = (Order?)null;
        void Heard(Order o) => heard = o;
        _intent.Given += Heard;
        try
        {
            switch (order)
            {
                case MoveOrder go:
                    // A mind gets down and goes in one; by hand that is two orders.
                    if (me.Stance == Stance.Crouching != (go.Gait == Gait.Crouched))
                    {
                        await Press(Key.Key9);
                        for (var i = 0; i < 600 && !(_intent.Open && !_referee.Busy); i++) await Frames(1);
                        if (!_intent.Open || _referee.View.Active?.Id != me.Id) return false;
                        heard = null;
                    }
                    if (_intent.Pace != go.Gait) await Press(Key.H);
                    await Point(go.To);
                    if (_intent.Hover != go.To || _intent.HoverUnit is not null || _intent.Direct is not null || _intent.Pace != go.Gait)
                    {
                        GD.Print($"hand: cannot send {me.Name} from {me.Hex} to {go.To} {go.Gait}: points at {_intent.Hover} {_intent.HoverUnit} {_intent.Direct?.Name}, {_intent.Pace}, under it {_hud.UnderCursor}, {_at}");
                        return false;
                    }
                    await Right(_at);
                    if (_intent.Offered is { Count: 2 }) await Click(_at + new Vector2(40, 30));
                    break;
                case FireOrder fire:
                    await Press(fire.Sidearm == true ? Key.P : fire.Mode switch { "Snap" => Key.Key1, "Standard" => Key.Key2, _ => Key.Key3 });
                    for (var i = 0; i < 3 && fire.Sidearm == true && _intent.FireMode?.Name != fire.Mode; i++) await Press(Key.P);
                    for (var i = 0; i < 12 && _intent.Target != fire.Target; i++) await Press(Key.Tab);
                    if (_intent.Mode != Mode.Aim || _intent.Target != fire.Target || _intent.FireMode?.Name != fire.Mode) return false;
                    await Still();
                    await Picture();
                    await Press(Key.Space);
                    break;
                case OverwatchOrder or ArmAmbushOrder:
                    var (bearing, degrees) = order is OverwatchOrder w ? (w.Bearing, w.Degrees) : order is ArmAmbushOrder a ? (a.Bearing, a.Degrees) : default;
                    await Press(order is OverwatchOrder ? Key.Key4 : Key.Key5);
                    for (var i = 0; i < 4 && Math.Abs(_intent.Arc - degrees) > 1; i++) await Press(order is OverwatchOrder ? Key.Key4 : Key.Key5);
                    var feet = _cast.Of(me.Id)!.Feet;
                    _camera.GlideTo(new Vector2(feet.X, feet.Z));
                    await Still();
                    await Move(_camera.Lens.UnprojectPosition(feet + Bearings.Ahead((float)bearing) * 4f));
                    if (_intent.Mode is not (Mode.Overwatch or Mode.Ambush)) return false;
                    await Click(_at);
                    break;
                case ThrowOrder toss:
                    await Press(toss.Kind switch { GrenadeKind.Smoke => Key.Key7, GrenadeKind.Gas => Key.N, _ => Key.Key6 });
                    if (_intent.Mode != Mode.Grenade) return false;
                    await Point(toss.At);
                    if (_intent.Cursor is not { } at || Hex.At(at.X, at.Z) != toss.At || _intent.ThrowsIn is not null) return false;
                    await Picture();
                    await Click(_at);
                    break;
                case KnifeOrder stab:
                    await Press(Key.K);
                    for (var i = 0; i < 6 && _intent.Target != stab.Target; i++) await Press(Key.Tab);
                    if (_intent.Mode != Mode.Knife || _intent.Target != stab.Target) return false;
                    await Press(Key.Space);
                    break;
                default:
                    var (key, id) = order switch
                    {
                        StanceOrder => (Key.Key9, "stance"), ReadyWeaponOrder => (Key.Key8, "ready"), CallOrder => (Key.Key0, "call"), DoorOrder d => (Key.X, $"door:{d.DoorId}"),
                        UseOrder => (Key.X, "use"), LeaveOrder => (Key.X, "leave"), _ => (Key.None, ""),
                    };
                    if (key == Key.None || _intent.Actions.FirstOrDefault(x => x.Id == id) is not { Refusal: null }) return false;
                    await Press(key);
                    break;
            }
            await Frames(2);
            return heard is not null;
        }
        finally { _intent.Given -= Heard; }
    }
}

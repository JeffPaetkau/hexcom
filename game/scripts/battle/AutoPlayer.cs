using System;
using System.Threading.Tasks;
using Godot;
using Hexcom.Rules.Battles;
using Hexcom.Rules.Grounds;

namespace Hexcom.Game.Play;

/// <summary>
/// Plays the squad for a test, by the same way as the mouse: it points at the hex or lines up on the man, waits long enough for a picture
/// of it, and clicks. An order the mouse could not give is given straight.
/// </summary>
public sealed class AutoPlayer
{
    private readonly IMind _mind;
    private readonly Referee _referee;
    private readonly Intent _intent;
    private readonly Field _field;
    private Task<Order>? _thinking;
    private Order? _order;
    private double _wait;
    private int _orders, _turnClock = -1;

    public AutoPlayer(IMind mind, Referee referee, Intent intent)
    {
        _mind = mind;
        _referee = referee;
        _intent = intent;
        _field = referee.View.Field;
        intent.Hands = false;
    }

    /// <summary>Seconds to show an order before it is given.</summary>
    public double Patience { get; set; } = 0.5;

    public int Orders { get; private set; }

    public void Drive(double delta)
    {
        if (_intent.Offer is { } offer)
        {
            if (_order is null)
            {
                _order = new EndTurnOrder();     // a stand-in: something is being waited for
                _wait = Patience;
            }
            if ((_wait -= delta) > 0) return;
            _order = null;
            ReactionOption answer;
            try { answer = _mind.React(_referee.View, offer); }
            catch (Exception e)
            {
                GD.Print($"FAULT the bot's reaction: {e}");
                answer = offer.Suggested;
            }
            _intent.AnswerWith(answer);
            return;
        }

        if (!_intent.Open || _referee.View.Active is not { } me) return;

        if (_order is null)
        {
            if (_thinking is null)
            {
                var view = _referee.View;
                _thinking = Task.Run(() => _mind.Decide(view, me));
                return;
            }
            if (!_thinking.IsCompleted) return;
            var turn = _referee.Battle.Round * 100 + me.Id;
            _orders = turn == _turnClock ? _orders + 1 : 0;
            _turnClock = turn;
            if (_thinking.IsFaulted) GD.Print($"FAULT the bot's mind: {_thinking.Exception}");
            _order = _thinking.IsFaulted || _orders > 30 ? new EndTurnOrder() : _thinking.Result;
            _thinking = null;
            _wait = Show(_order) ? Patience : 0;
        }

        if ((_wait -= delta) > 0) return;

        var order = _order;
        _order = null;
        _intent.CursorAt = null;
        Orders++;
        if (_intent.Give(order)) return;
        GD.Print($"bot refused: {order}: {_referee.View.Plan(order).Refusal}");
        _intent.Give(new EndTurnOrder());
    }

    private bool Show(Order order)
    {
        switch (order)
        {
            case MoveOrder move:
                _intent.CursorAt = _field.Stand(move.To).ToVector();
                return true;
            case FireOrder fire:
                _intent.Choose($"fire:{fire.Mode}");
                _intent.Aim(fire.Target);
                return true;
            case OverwatchOrder watch:
                if (_referee.View.Active is { } me) _intent.CursorAt = _field.Stand(me.Hex).ToVector() + Bearings.Ahead((float)watch.Bearing) * 8f;
                _intent.Choose("overwatch");
                return true;
            case ThrowOrder lob:
                _intent.CursorAt = _field.Stand(lob.At).ToVector();
                _intent.Choose("grenade");
                return true;
            default:
                return false;
        }
    }
}

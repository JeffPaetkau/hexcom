using System;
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
    private readonly Footing _footing;
    private Order? _order;
    private double _wait;
    private int _orders, _turnClock = -1;

    public AutoPlayer(IMind mind, Referee referee, Intent intent, Footing footing)
    {
        _mind = mind;
        _referee = referee;
        _intent = intent;
        _footing = footing;
        intent.Hands = false;
    }

    /// <summary>Seconds to show an order before it is given.</summary>
    public double Patience { get; set; } = 0.5;

    public int Orders { get; private set; }

    /// <summary>How long the last frame waited for the bot to think, milliseconds: no player costs that.</summary>
    public double Thought { get; private set; }

    public void Drive(double delta)
    {
        var began = Time.GetTicksUsec();
        Play(delta);
        Thought = (Time.GetTicksUsec() - began) / 1000.0;
    }

    private void Play(double delta)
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
            try { using (Stalls.Of("bot")) answer = _mind.React(_referee.View, offer); }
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
            var turn = _referee.Battle.Round * 100 + me.Id;
            _orders = turn == _turnClock ? _orders + 1 : 0;
            _turnClock = turn;
            try { using (Stalls.Of("bot")) _order = _orders > 30 ? MatchRunner.Through(_referee.Battle) : MatchRunner.Next(_referee.Battle, _mind); }
            catch (Exception e)
            {
                GD.Print($"FAULT the bot's mind: {e}");
                _order = MatchRunner.Through(_referee.Battle);
            }
            _wait = Show(_order) ? Patience : 0;
        }

        if ((_wait -= delta) > 0) return;

        var order = _order;
        _order = null;
        _intent.CursorAt = null;
        Orders++;
        if (_intent.Give(order)) return;
        GD.Print($"bot refused: {order}: {_referee.View.Plan(order).Refusal}");
        _intent.Give(MatchRunner.Through(_referee.Battle));
    }

    private bool Show(Order order)
    {
        switch (order)
        {
            case MoveOrder move:
                _intent.CursorAt = _footing.At(move.To);
                return true;
            case FireOrder fire:
                _intent.Choose($"fire:{fire.Mode}");
                _intent.Aim(fire.Target);
                return true;
            case OverwatchOrder watch:
                if (_referee.View.Active is { } me) _intent.CursorAt = _footing.At(me) + Bearings.Ahead((float)watch.Bearing) * 8f;
                _intent.Choose("overwatch");
                return true;
            case ThrowOrder lob:
                _intent.CursorAt = _footing.At(lob.At);
                _intent.Choose(lob.Kind == GrenadeKind.Smoke ? "smoke" : "grenade");
                return true;
            default:
                return false;
        }
    }
}

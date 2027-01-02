using System.Linq;
using Hexcom.Game.Interface;
using Hexcom.Rules;
using Hexcom.Rules.Battles;

namespace Hexcom.Game.Play;

// Our turn: who of ours has the orders, and how the player hands them from one to another.
public partial class RaidScene
{
    /// <summary>Whom the player has asked for while something was still being played.</summary>
    private int? _next;

    /// <summary>Another is being handed the orders, which takes a frame or two: the screen stays as it is meanwhile.</summary>
    private bool _handing;

    /// <summary>With fewer points than this nothing can be done at all: getting up or down costs as much.</summary>
    private const int Nothing = 8;

    /// <summary>An order has been given since the last one was asked for.</summary>
    private bool _ordered;

    private (int Round, int Soldier) _greeted;

    /// <summary>The player wants another of ours: at once if orders are open, and otherwise as soon as they are.</summary>
    private bool Takes(int id)
    {
        if (_over || _stage.Turn != Side.Player || _stage.OwnOf(id) is not { InPlay: true }) return false;
        _next = id;
        if (_asked.Pitch is null) _camera.LookDown();
        if (_intent.Open && !_referee.Busy) Hand();
        return true;
    }

    /// <summary>Hand the orders on to whom the player wants, or from one who can do nothing more to the next who can. False when they stay where they are.</summary>
    private bool Hand()
    {
        var now = _battle.Active!;
        var wanted = _next is { } asked && _stage.OwnOf(asked) is { InPlay: true } ? asked : (int?)null;
        // He stays chosen until he can do nothing more: with what one step costs he still can.
        if (wanted is null && _ordered && _bot is null && _stage.OwnOf(now.Id) is { } done && (done is not { InPlay: true, Acted: false } || done.Ap < Nothing))
        {
            var others = _stage.Own.Where(o => o.Id != now.Id && HudFeed.CanAct(o)).OrderBy(o => o.Id <= now.Id).ThenBy(o => o.Id).ToList();
            wanted = others.Count > 0 ? others[0].Id : null;
        }
        _next = null;
        _ordered = false;
        if (wanted is not { } id || id == now.Id) return false;
        _handing = _playback.Idle || _playback.OnlyWalking();
        _intent.Shut();
        _referee.Choose(id);
        return true;
    }

    private HudPhase PhaseNow()
        => _intent.Offer is not null ? HudPhase.Reaction : _intent.Open ? HudPhase.Orders : _stage.Turn == Side.Player ? HudPhase.Busy : HudPhase.Others;
}

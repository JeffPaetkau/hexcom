using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Hexcom.Rules.Battles;

namespace Hexcom.Game.Play;

// Who is chosen, and the two buttons of the mouse: the left one chooses and confirms, the right one sends him there or backs out.
public sealed partial class Intent
{
    /// <summary>Whom the orders are for. It stays his between orders, for the camera and for whoever asks.</summary>
    public int? Chosen { get; private set; }

    /// <summary>Asked when another of ours is chosen: whether he can be given orders now. Whoever keeps the turns answers that, and hands him over.</summary>
    public Func<int, bool>? Takes { get; set; }

    /// <summary>One of ours was asked for, by a click, a key or his portrait.</summary>
    public event Action<int>? Asked;

    /// <summary>One of ours under the cursor by his body, though the ground that is meant for walking lies behind him.</summary>
    private int? _oursUnder;

    public void ChooseSoldier(int id)
    {
        if (!_stage.IsOurs(id) || _stage.OwnOf(id) is not { InPlay: true }) return;
        if (id != Chosen)
        {
            if (Takes?.Invoke(id) == true) Chosen = id;
            else if (Open) Refuse($"it is {(Me is { } me ? _stage.NameOf(me.Id) : "somebody else")}'s turn");
        }
        if (_cast.Of(id) is { } friend) _camera.GlideTo(new Vector2(friend.Feet.X, friend.Feet.Z));
        Asked?.Invoke(id);
        Version++;
    }

    /// <summary>The next of ours who can be given orders, or the one before.</summary>
    public void StepSoldier(int by)
    {
        var all = _stage.Own.Where(o => o.InPlay).Select(o => o.Id).ToList();
        if (all.Count == 0) return;
        var at = Chosen is { } now ? all.IndexOf(now) : -1;
        ChooseSoldier(all[((at < 0 ? 0 : at + by) + all.Count) % all.Count]);
    }

    private void RightClick()
    {
        if (!Open || Me is not { } me || _hud.CursorOnInterface || _hud.PageOpen) return;
        if (Mode != Mode.Move) Cancel();
        else if (Direct is { } direct) Give(direct.Order);
        else if (Hover is { } hex && hex != me.Hex) Give(new MoveOrder(hex, _survey.Gait));
    }
}

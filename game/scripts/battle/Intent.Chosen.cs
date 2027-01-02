using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Hexcom.Game.Interface;
using Hexcom.Rules;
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

    /// <summary>What a right click on a hex of a way out could mean, while it is asked: he may leave at once, or only go there and wait for the others.</summary>
    public IReadOnlyList<ChoiceRow>? Offered { get; private set; }
    private Hex _offering;

    private const string GoOut = "go-leave", GoOnly = "go-only";

    /// <summary>Asked only once the core is ours. Before that nobody means to leave who walks there, and the button is at hand all the same.</summary>
    private IReadOnlyList<ChoiceRow>? OutFrom(Hex hex)
    {
        if (hex == Me?.Hex || _survey.WayOut(hex) is null || _stage.Mission is not { Core: CoreState.Carried or CoreState.Out }) return null;
        return _survey.GoesTo(new LeaveOrder(), hex) is { } out_ && _survey.Plan(new MoveOrder(hex, _survey.Gait)) is { Allowed: true } only
            ? [new(GoOut, "Go and leave", out_.Cost), new(GoOnly, "Only go there", only.Cost)] : null;
    }

    private bool MeantBy(string id)
    {
        if (Offered is null) return false;
        Offered = null;
        Version++;
        if (id == GoOut) Give(new GoToOrder(new LeaveOrder(), _survey.Going, _offering));
        else if (id == GoOnly) Give(new MoveOrder(_offering, _survey.Gait));
        return id is GoOut or GoOnly;
    }

    private void RightClick()
    {
        if (!Open || Me is not { } me || _hud.CursorOnInterface || _hud.PageOpen) return;
        if (Mode != Mode.Move || Offered is not null) Cancel();
        else if (Direct is { } direct) Give(direct.Order);
        else if (Hover is { } out_ && OutFrom(out_) is { } rows) { (_offering, Offered) = (out_, rows); Version++; }
        else if (Hover is { } hex && hex != me.Hex) Give(new MoveOrder(hex, _survey.Gait));
    }
}

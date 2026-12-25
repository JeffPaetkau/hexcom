using System;
using Godot;

namespace Hexcom.Game.Interface;

/// <summary>The battle interface. Give it states, listen to its events; it knows no rules.</summary>
public partial class BattleHud : CanvasLayer
{
    // ---- What the player asked for. All of them are raised by mouse and keyboard alike.

    /// <summary>An action was picked from the bar, by <see cref="ActionView.Id"/>. Answer by showing a state with it selected, or do it at once.</summary>
    public event Action<string>? ActionChosen;

    /// <summary>Space or Enter outside a reaction: do the thing selected, at the target or hex last shown.</summary>
    public event Action? Confirmed;

    /// <summary>Esc or a right-click that was not a drag, with something selected: go back to moving.</summary>
    public event Action? Cancelled;

    public event Action? EndTurnPressed;

    /// <summary>Tab (+1) or Shift+Tab (-1), also the arrows on the target panel.</summary>
    public event Action<int>? NextTarget;

    /// <summary>A tag or a portrait was clicked, by unit id; ours or theirs.</summary>
    public event Action<string>? UnitClicked;

    /// <summary>The cursor came on to a tag or a portrait, or left it (null), so the figure can be lit.</summary>
    public event Action<string?>? UnitHovered;

    /// <summary>The answer to a reaction by <see cref="ReactionOption.Id"/>; null is "hold fire".</summary>
    public event Action<string?>? ReactionAnswered;

    /// <summary>The cursor is on an option (null: on none), so the battle can show the mover there.</summary>
    public event Action<string?>? ReactionPointedAt;

    public event Action? BriefingAccepted;
    public event Action? RetryPressed;
    public event Action? QuitPressed;

    /// <summary>The pause menu opened (true) or closed; hold the battle's own clock while it is.</summary>
    public event Action<bool>? Paused;

    // ---- What the battle says.

    /// <summary>Where the top of a unit's head is now, by id, asked every frame so tags follow figures as they walk. Null falls back on the record.</summary>
    public Func<string, Vector3?>? Locate { get; set; }

    /// <summary>True when the cursor is on the interface, so the battle should ignore it.</summary>
    public bool CursorOnInterface => false;

    /// <summary>Show this now. Cheap to call whenever something changed, and once per frame does no harm.</summary>
    public void Show(HudState state) { }

    public void Announce(Banner banner) { }

    /// <summary>Words that rise from a place and fade: "-34", "Miss".</summary>
    public void Pop(Vector3 at, string text, PopKind kind) { }

    public void AddLog(LogLine line) { }

    public void OpenBriefing(BriefingView view) { }

    public void OpenDebrief(DebriefView view) { }

    public void OpenPause() { }
}
